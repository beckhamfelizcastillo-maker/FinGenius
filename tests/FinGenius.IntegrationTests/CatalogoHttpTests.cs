using System.Net;
using System.Net.Http.Json;
using FinGenius.Application;
using FinGenius.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FinGenius.IntegrationTests;

[Trait("Categoria", "Docker")]
public sealed class CatalogoHttpTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Categorias = "/api/categorias";
    private const string Etiquetas = "/api/etiquetas";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly FabricaApi _raiz = new();
    private WebApplicationFactory<Program> _api = null!;

    public ValueTask InitializeAsync()
    {
        _api = _raiz.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:FinGenius", postgres.ConexionApp)
            .UseSetting("ConnectionStrings:Trabajos", postgres.ConexionTrabajos));
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await _api.DisposeAsync();
        await _raiz.DisposeAsync();
    }

    private async Task<HttpClient> Cliente()
    {
        await using var db = postgres.App();
        var usuario = new Usuario($"{Guid.NewGuid():N}@example.test", "Ana", null, Guid.NewGuid().ToString(),
            "es", Tema.Claro, PlanUsuario.Gratuito, EstadoUsuario.Activo, "v1", TimeProvider.System);
        var token = Guid.NewGuid().ToString();
        db.Add(usuario);
        db.Add(new Sesion(usuario.Id, Secretos.Resumir(token), "Prueba", TimeProvider.System));
        await db.SaveChangesAsync(Ct);
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Add("Origin", "http://localhost");
        cliente.DefaultRequestHeaders.Add("Cookie", $"__Host-fg_sesion={token}");
        return cliente;
    }

    private static async Task<VistaCategoria> Crear(HttpClient cliente, string nombre, Guid? padre = null)
    {
        using var alta = await cliente.PostAsJsonAsync(Categorias, new SolicitudCategoria(nombre, "gasto", padre), Ct);
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        return (await alta.Content.ReadFromJsonAsync<VistaCategoria>(Ct))!;
    }

    [Theory]
    [InlineData(Categorias)]
    [InlineData(Etiquetas)]
    public async Task Exige_sesion_y_origen(string ruta)
    {
        using var anonimo = _api.CreateClient();
        using var sinSesion = await anonimo.GetAsync(ruta, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, sinSesion.StatusCode);
        Assert.True(sinSesion.Headers.CacheControl?.NoStore);
        using var cliente = await Cliente();
        cliente.DefaultRequestHeaders.Remove("Origin");
        using var sinOrigen = await cliente.PostAsJsonAsync(ruta, new { nombre = "Trabajo", tipo = "ingreso" }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, sinOrigen.StatusCode);
    }

    [Fact]
    public async Task Globales_son_visibles_pero_no_modificables_y_admiten_hijas_propias()
    {
        using var cliente = await Cliente();
        var listado = (await cliente.GetFromJsonAsync<VistaCategoria[]>(Categorias, Ct))!;
        var global = Assert.Single(listado, c => c.Nombre == "Alimentación" && c.EsSistema);
        Assert.Contains(listado, c => c.Nombre == "Supermercado" && c.CategoriaPadreId == global.Id);
        var ruta = $"{Categorias}/{global.Id}";
        using var editar = await cliente.PutAsJsonAsync(ruta, new SolicitudCategoria("Privada", "gasto"), Ct);
        using var baja = await cliente.PostAsJsonAsync(ruta + "/desactivar", new { }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, editar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, baja.StatusCode);
        await using var db = postgres.App();
        Assert.Equal(0, await db.Database.ExecuteSqlAsync($"UPDATE categoria SET activa = false WHERE id = {global.Id}", Ct));
        var hija = await Crear(cliente, "Cafeterías", global.Id);
        Assert.False(hija.EsSistema);
        Assert.Equal(global.Id, hija.CategoriaPadreId);
    }

    [Fact]
    public async Task Categoria_conserva_historial_y_destino_sin_ciclos_ni_huerfanas()
    {
        using var cliente = await Cliente();
        var padre = await Crear(cliente, "Salidas");
        var hija = await Crear(cliente, "Cine", padre.Id);
        var ruta = $"{Categorias}/{padre.Id}";
        using var ciclo = await cliente.PutAsJsonAsync(ruta, new SolicitudCategoria("Otro", "gasto", hija.Id), Ct);
        using var bajaPadre = await cliente.PostAsJsonAsync(ruta + "/desactivar", new { }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, ciclo.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, bajaPadre.StatusCode);
        var rutaHija = $"{Categorias}/{hija.Id}";
        using var editar = await cliente.PutAsJsonAsync(rutaHija, new SolicitudCategoria("Teatro", "gasto", padre.Id), Ct);
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal("Teatro", (await cliente.GetFromJsonAsync<VistaCategoria>(rutaHija, Ct))!.Nombre);
        for (var i = 0; i < 2; i++)
        {
            using var baja = await cliente.PostAsJsonAsync(rutaHija + "/desactivar", new { reasignarAId = padre.Id }, Ct);
            Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        }
        using var oculta = await cliente.GetAsync(rutaHija, Ct);
        Assert.Equal(HttpStatusCode.NotFound, oculta.StatusCode);
        var todas = await cliente.GetFromJsonAsync<VistaCategoria[]>(Categorias + "?incluirInactivas=true", Ct);
        Assert.Contains(todas!, c => c.Id == hija.Id && !c.Activa && c.ReasignarAId == padre.Id);
        await using var db = postgres.Migrador();
        var acciones = await db.Set<RegistroHistorial>().Where(h => h.CategoriaId == hija.Id).Select(h => h.Accion).ToArrayAsync(Ct);
        Assert.Equal(["crear", "desactivar", "editar"], acciones.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task No_expone_categorias_ajenas_ni_permite_usarlas_como_padre_o_destino()
    {
        using var titular = await Cliente();
        using var otro = await Cliente();
        var privada = await Crear(titular, "Viaje");
        var propia = await Crear(otro, "Vacaciones");
        var ruta = $"{Categorias}/{privada.Id}";
        using var ver = await otro.GetAsync(ruta, Ct);
        using var editar = await otro.PutAsJsonAsync(ruta, new SolicitudCategoria("X", "gasto"), Ct);
        using var baja = await otro.PostAsJsonAsync(ruta + "/desactivar", new { }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, ver.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, editar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, baja.StatusCode);
        using var hija = await otro.PostAsJsonAsync(Categorias, new SolicitudCategoria("X", "gasto", privada.Id), Ct);
        using var destino = await otro.PostAsJsonAsync($"{Categorias}/{propia.Id}/desactivar", new { reasignarAId = privada.Id }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, hija.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, destino.StatusCode);
        var todas = await otro.GetFromJsonAsync<VistaCategoria[]>(Categorias + "?incluirInactivas=true", Ct);
        Assert.DoesNotContain(todas!, c => c.Id == privada.Id);
    }

    [Fact]
    public async Task Rechaza_nombres_invalidos_y_tipos_incompatibles()
    {
        using var cliente = await Cliente();
        using var vacia = await cliente.PostAsJsonAsync(Etiquetas, new { nombre = " " }, Ct);
        using var tipo = await cliente.PostAsJsonAsync(Categorias, new SolicitudCategoria("Prueba", "otro"), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, vacia.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tipo.StatusCode);
        var padre = await Crear(cliente, "Salidas");
        using var incorrecta = await cliente.PostAsJsonAsync(Categorias, new SolicitudCategoria("X", "ingreso", padre.Id), Ct);
        Assert.Equal(HttpStatusCode.Conflict, incorrecta.StatusCode);
    }

    [Fact]
    public async Task Una_baja_no_admite_otro_destino_ni_cambios_de_tipo_incompatibles()
    {
        using var cliente = await Cliente();
        var origen = await Crear(cliente, "Comidas fuera");
        var destino = await Crear(cliente, "Restaurantes locales");
        var alternativa = await Crear(cliente, "Ocio");
        var ruta = $"{Categorias}/{origen.Id}/desactivar";
        using var baja = await cliente.PostAsJsonAsync(ruta, new { reasignarAId = destino.Id }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);

        using var redirigir = await cliente.PostAsJsonAsync(ruta, new { reasignarAId = alternativa.Id }, Ct);
        using var cambiarTipo = await cliente.PutAsJsonAsync($"{Categorias}/{destino.Id}",
            new SolicitudCategoria(destino.Nombre, "ingreso"), Ct);
        Assert.Equal(HttpStatusCode.Conflict, redirigir.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, cambiarTipo.StatusCode);

        var todas = await cliente.GetFromJsonAsync<VistaCategoria[]>(Categorias + "?incluirInactivas=true", Ct);
        Assert.Contains(todas!, c => c.Id == origen.Id && !c.Activa && c.ReasignarAId == destino.Id);
        Assert.Contains(todas!, c => c.Id == destino.Id && c.Tipo == "gasto");
        await using var db = postgres.Migrador();
        Assert.Equal(2, await db.Set<RegistroHistorial>().CountAsync(h => h.CategoriaId == origen.Id, Ct));
        Assert.Equal(1, await db.Set<RegistroHistorial>().CountAsync(h => h.CategoriaId == destino.Id, Ct));
    }

    [Fact]
    public async Task Renombrar_con_un_nombre_ocupado_no_modifica_la_etiqueta_ni_su_historial()
    {
        using var cliente = await Cliente();
        using var primera = await cliente.PostAsJsonAsync(Etiquetas, new { nombre = "Viajes" }, Ct);
        using var segunda = await cliente.PostAsJsonAsync(Etiquetas, new { nombre = "Trabajo" }, Ct);
        Assert.Equal(HttpStatusCode.Created, primera.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        var original = await segunda.Content.ReadFromJsonAsync<VistaEtiqueta>(Ct);
        Assert.NotNull(original);
        var ruta = segunda.Headers.Location!;
        using var intento = await cliente.PutAsJsonAsync(ruta, new { nombre = " Viajes " }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, intento.StatusCode);
        Assert.Equal(original, await cliente.GetFromJsonAsync<VistaEtiqueta>(ruta, Ct));
        await using var db = postgres.Migrador();
        var historial = await db.Set<RegistroHistorial>().SingleAsync(h => h.EtiquetaId == original.Id, Ct);
        Assert.Equal("crear", historial.Accion);
    }

    [Fact]
    public async Task Etiquetas_son_privadas_unicas_por_usuario_y_archivables()
    {
        using var cliente = await Cliente();
        using var otro = await Cliente();
        var datos = new { nombre = " trabajo " };
        var altas = await Task.WhenAll(cliente.PostAsJsonAsync(Etiquetas, datos, Ct), cliente.PostAsJsonAsync(Etiquetas, datos, Ct));
        using var alta = Assert.Single(altas, a => a.StatusCode == HttpStatusCode.Created);
        using var duplicada = Assert.Single(altas, a => a.StatusCode == HttpStatusCode.Conflict);
        var etiqueta = (await alta.Content.ReadFromJsonAsync<VistaEtiqueta>(Ct))!;
        Assert.Equal("trabajo", etiqueta.Nombre);
        var ruta = alta.Headers.Location!.ToString();
        using var ajena = await otro.GetAsync(ruta, Ct);
        using var editarAjena = await otro.PutAsJsonAsync(ruta, datos, Ct);
        using var bajaAjena = await otro.PostAsJsonAsync(ruta + "/archivar", new { }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, ajena.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, editarAjena.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, bajaAjena.StatusCode);
        using var segunda = await otro.PostAsJsonAsync(Etiquetas, datos, Ct);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        var nuevo = new { nombre = "oficina" };
        using var editar = await cliente.PutAsJsonAsync(ruta, nuevo, Ct);
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal("oficina", (await cliente.GetFromJsonAsync<VistaEtiqueta>(ruta, Ct))!.Nombre);
        for (var i = 0; i < 2; i++)
        {
            using var baja = await cliente.PostAsJsonAsync(ruta + "/archivar", new { }, Ct);
            Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        }
        using var reutilizar = await cliente.PostAsJsonAsync(Etiquetas, nuevo, Ct);
        Assert.Equal(HttpStatusCode.Conflict, reutilizar.StatusCode);
        Assert.Empty((await cliente.GetFromJsonAsync<VistaEtiqueta[]>(Etiquetas, Ct))!);
        var todas = await cliente.GetFromJsonAsync<VistaEtiqueta[]>(Etiquetas + "?incluirArchivadas=true", Ct);
        Assert.False(Assert.Single(todas!).Activa);
        await using var db = postgres.Migrador();
        Assert.Equal(3, await db.Set<RegistroHistorial>().CountAsync(h => h.EtiquetaId == etiqueta.Id, Ct));
    }
}
