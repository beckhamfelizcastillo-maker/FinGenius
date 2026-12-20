using System.Net;
using System.Net.Http.Json;
using FinGenius.Application;
using FinGenius.Domain;
using FinGenius.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FinGenius.IntegrationTests;

[Collection<ColeccionPostgres>]
[Trait("Categoria", "Docker")]
public sealed class CuentasHttpTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Ruta = "/api/cuentas";
    private static readonly DatosCuenta Datos = new(" Nómina ", "corriente", "DOP", 500.1256m, new(2026, 1, 2));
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

    private async Task<HttpClient> Cliente(int cuentas = 0)
    {
        await using var db = postgres.App();
        var usuario = new Usuario($"{Guid.NewGuid():N}@example.test", "Ana", null, Guid.NewGuid().ToString(),
            "es", Tema.Claro, PlanUsuario.Gratuito, EstadoUsuario.Activo, "v1", TimeProvider.System);
        var token = Guid.NewGuid().ToString();
        db.Add(usuario);
        db.Add(new Sesion(usuario.Id, Secretos.Resumir(token), "Prueba", TimeProvider.System));
        for (var i = 0; i < cuentas; i++)
            db.Add(new CuentaFinanciera(usuario.Id, Datos));
        await db.SaveChangesAsync(Ct);
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Add("Origin", "http://localhost");
        cliente.DefaultRequestHeaders.Add("Cookie", $"__Host-fg_sesion={token}");
        return cliente;
    }

    [Fact]
    public async Task Crear_editar_y_archivar_conserva_la_cuenta_y_el_historial()
    {
        using var cliente = await Cliente();
        using var alta = await cliente.PostAsJsonAsync(Ruta, Datos, Ct);
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var vista = await alta.Content.ReadFromJsonAsync<VistaCuenta>(Ct);
        Assert.NotNull(vista);
        var ruta = $"{Ruta}/{vista.Id}";
        Assert.Equal(ruta, alta.Headers.Location?.ToString());
        Assert.Equal("Nómina", vista.Datos.Nombre);
        Assert.Equal(Datos.SaldoInicial, vista.SaldoActual);
        var nuevos = Datos with { Moneda = "USD", Nombre = "Viajes", SaldoInicial = -25, UltimosCuatro = "0102" };
        using var cambio = await cliente.PutAsJsonAsync(ruta, nuevos, Ct);
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);
        // Repetir el mismo PUT no debe duplicar la entrada de edición en el historial.
        using var repeticion = await cliente.PutAsJsonAsync(ruta, nuevos, Ct);
        Assert.Equal(HttpStatusCode.OK, repeticion.StatusCode);
        Assert.Equal(nuevos, (await cliente.GetFromJsonAsync<VistaCuenta>(ruta, Ct))!.Datos);
        for (var i = 0; i < 2; i++)
        {
            using var baja = await cliente.PostAsJsonAsync(ruta + "/archivar", new { }, Ct);
            Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        }

        Assert.Empty((await cliente.GetFromJsonAsync<VistaCuenta[]>(Ruta, Ct))!);
        Assert.Equal("archivada", Assert.Single((await cliente.GetFromJsonAsync<VistaCuenta[]>(Ruta + "?incluirArchivadas=true", Ct))!).Estado);
        using var intento = await cliente.PutAsJsonAsync(ruta, Datos, Ct);
        Assert.Equal(HttpStatusCode.NotFound, intento.StatusCode);

        await using var db = postgres.Migrador();
        var historial = await db.Set<RegistroHistorial>().Where(h => h.CuentaId == vista.Id).ToListAsync(Ct);
        Assert.Equal(["archivar", "crear", "editar"], historial.Select(h => h.Accion).Order(StringComparer.Ordinal));
        Assert.Contains("Viajes", historial.Single(h => h.Accion == "editar").Cambio);
        Assert.False(await db.Set<CuentaFinanciera>().AnyAsync(c => c.Id == vista.Id, Ct));
        var archivada = await db.Set<CuentaFinanciera>().IgnoreQueryFilters().SingleAsync(c => c.Id == vista.Id, Ct);
        Assert.Equal(nuevos, archivada.Datos);
        Assert.All(historial, h => Assert.Equal(archivada.UsuarioId, h.AutorId));
    }

    [Fact]
    public async Task Archivar_exige_origen_permitido_y_json_y_no_permite_cache()
    {
        using var cliente = await Cliente();
        using var alta = await cliente.PostAsJsonAsync(Ruta, Datos, Ct);
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var ruta = alta.Headers.Location + "/archivar";
        using var sinJson = await cliente.PostAsync(ruta, new StringContent("{}"), Ct);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, sinJson.StatusCode);

        cliente.DefaultRequestHeaders.Remove("Origin");
        cliente.DefaultRequestHeaders.Add("Origin", "https://otro.example.test");
        using var ajena = await cliente.PostAsJsonAsync(ruta, new { }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, ajena.StatusCode);
        using var consulta = await cliente.GetAsync(alta.Headers.Location, Ct);
        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        Assert.True(consulta.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Solo_el_titular_accede_a_la_cuenta()
    {
        using var anonimo = _api.CreateClient();
        using var sinSesion = await anonimo.GetAsync(Ruta, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, sinSesion.StatusCode);
        using var titular = await Cliente();
        using var otro = await Cliente();
        using var alta = await titular.PostAsJsonAsync(Ruta, Datos, Ct);
        var ruta = alta.Headers.Location!.ToString();
        using var consulta = await otro.GetAsync(ruta, Ct);
        using var edicion = await otro.PutAsJsonAsync(ruta, Datos, Ct);
        using var baja = await otro.PostAsJsonAsync(ruta + "/archivar", new { }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, consulta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, edicion.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, baja.StatusCode);
        Assert.Empty((await otro.GetFromJsonAsync<VistaCuenta[]>(Ruta + "?incluirArchivadas=true", Ct))!);
        Assert.Single((await titular.GetFromJsonAsync<VistaCuenta[]>(Ruta, Ct))!);
    }

    [Fact]
    public async Task Dos_altas_simultaneas_no_superan_el_limite_y_archivar_libera_un_cupo()
    {
        using var cliente = await Cliente(14);
        var respuestas = await Task.WhenAll(cliente.PostAsJsonAsync(Ruta, Datos, Ct), cliente.PostAsJsonAsync(Ruta, Datos, Ct));
        using var creada = Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created);
        using var rechazada = Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Conflict);
        using var baja = await cliente.PostAsJsonAsync(creada.Headers.Location + "/archivar", new { }, Ct);
        using var otra = await cliente.PostAsJsonAsync(Ruta, Datos, Ct);
        Assert.Equal(HttpStatusCode.Created, otra.StatusCode);
    }

    [Fact]
    public async Task Una_edicion_pendiente_no_sobrescribe_un_archivo_concurrente()
    {
        using var cliente = await Cliente();
        using var alta = await cliente.PostAsJsonAsync(Ruta, Datos, Ct);
        var vista = await alta.Content.ReadFromJsonAsync<VistaCuenta>(Ct);
        Assert.NotNull(vista);
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<FinGeniusDbContext>();
        var repositorio = alcance.ServiceProvider.GetRequiredService<IRepositorioCuentas>();
        var cuenta = await db.Set<CuentaFinanciera>().SingleAsync(c => c.Id == vista.Id, Ct);
        using var baja = await cliente.PostAsJsonAsync(alta.Headers.Location + "/archivar", new { }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        cuenta.Editar(Datos with { Nombre = "Edición pendiente" });
        await Assert.ThrowsAsync<ConflictoCuentaException>(() => repositorio.Guardar(cuenta, vista.Datos, Ct));
        await using var verificacion = postgres.Migrador();
        Assert.Equal(2, await verificacion.Set<RegistroHistorial>().CountAsync(h => h.CuentaId == vista.Id, Ct));
    }

    [Fact]
    public async Task Rechaza_moneda_invalida_o_saldo_ausente()
    {
        using var cliente = await Cliente();
        using var moneda = await cliente.PostAsJsonAsync(Ruta, Datos with { Moneda = "EUR" }, Ct);
        using var saldo = await cliente.PostAsJsonAsync(Ruta, new { Datos.Nombre, Datos.Tipo, Datos.Moneda, Datos.FechaApertura }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, moneda.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, saldo.StatusCode);
        Assert.Empty((await cliente.GetFromJsonAsync<VistaCuenta[]>(Ruta, Ct))!);
    }
}
