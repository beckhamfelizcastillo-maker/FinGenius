using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinGenius.Application;
using FinGenius.Domain;
using FinGenius.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace FinGenius.IntegrationTests;

[Trait("Categoria", "Docker")]
public sealed class TransaccionesHttpTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Ruta = "/api/transacciones";
    private static readonly DateOnly Fecha = new(2026, 1, 15);
    private static readonly DatosCuenta Inicial = new("Nómina", "corriente", "DOP", 1000m, new(2025, 1, 1));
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

    private static async Task<T> Crear<T>(HttpClient cliente, string ruta, object datos)
    {
        using var respuesta = await cliente.PostAsJsonAsync(ruta, datos, Ct);
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync(Ct));
        return (await respuesta.Content.ReadFromJsonAsync<T>(Ct))!;
    }

    private static async Task<decimal> Saldo(HttpClient cliente, Guid cuenta) =>
        (await cliente.GetFromJsonAsync<VistaCuenta>($"/api/cuentas/{cuenta}", Ct))!.SaldoActual;

    [Fact]
    public async Task Ingreso_gasto_edicion_y_anulacion_actualizan_saldo_e_historial()
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial);
        var datos = new DatosTransaccion(cuenta.Id, "gasto", 20.1234m, Fecha, "Taxi");
        await Crear<VistaTransaccion>(cliente, Ruta, datos with { Tipo = "ingreso", Monto = 100 });
        var gasto = await Crear<VistaTransaccion>(cliente, Ruta, datos);
        Assert.Equal("confirmada", gasto.Estado);
        Assert.Equal("DOP", gasto.Moneda);
        Assert.Equal(1079.8766m, await Saldo(cliente, cuenta.Id));
        var ruta = $"{Ruta}/{gasto.Id}";
        for (var i = 0; i < 2; i++)
        {
            using var editar = await cliente.PutAsJsonAsync(ruta, datos with { Monto = 75 }, Ct);
            Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        }
        var lista = await cliente.GetFromJsonAsync<VistaCuenta[]>("/api/cuentas", Ct);
        Assert.Equal(1025, Assert.Single(lista!).SaldoActual);
        using var sinMotivo = await cliente.PostAsJsonAsync(ruta + "/anular", new { motivo = " " }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        for (var i = 0; i < 2; i++)
        {
            using var anular = await cliente.PostAsJsonAsync(ruta + "/anular", new { motivo = "Error de captura" }, Ct);
            Assert.Equal(HttpStatusCode.NoContent, anular.StatusCode);
        }
        Assert.Equal(1100, await Saldo(cliente, cuenta.Id));
        using var intento = await cliente.PutAsJsonAsync(ruta, datos, Ct);
        Assert.Equal(HttpStatusCode.Conflict, intento.StatusCode);
        Assert.Equal(1, (await cliente.GetFromJsonAsync<PaginaTransacciones>(Ruta, Ct))!.Total);
        var anuladas = await cliente.GetFromJsonAsync<PaginaTransacciones>(Ruta + "?estado=anulada", Ct);
        Assert.Equal("Error de captura", Assert.Single(anuladas!.Elementos).MotivoAnulacion);
        var cambios = await cliente.GetFromJsonAsync<CambioTransaccion[]>(ruta + "/historial", Ct);
        Assert.Equal(["crear", "editar", "anular"], cambios!.Select(c => c.Accion));
        Assert.Equal(75, cambios![1].Cambio.GetProperty("actual").GetProperty("monto").GetDecimal());
        Assert.Equal(20.1234m, cambios[1].Cambio.GetProperty("anterior").GetProperty("monto").GetDecimal());
        Assert.NotEqual(Guid.Empty, cambios[0].AutorId);
        Assert.All(cambios, c => Assert.Equal(TimeSpan.Zero, c.Fecha.Offset));
    }

    [Fact]
    public async Task Postgres_rechaza_el_desbalance_al_confirmar_la_operacion()
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial);
        var categoria = await Crear<VistaCategoria>(cliente, Categorias, new SolicitudCategoria("Taxi", "gasto"));
        var alta = await Crear<VistaTransaccion>(cliente, Ruta, new DatosTransaccion(cuenta.Id, "gasto", 25, Fecha,
            Partes: [new(categoria.Id, 25)]));
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await db.Database.ExecuteSqlAsync($"UPDATE parte_transaccion SET monto = 24 WHERE transaccion_id = {alta.Id}", Ct);
        var error = await Assert.ThrowsAsync<PostgresException>(() => tx.CommitAsync(Ct));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        var guardada = await cliente.GetFromJsonAsync<VistaTransaccion>($"{Ruta}/{alta.Id}", Ct);
        Assert.Equal(25, Assert.Single(guardada!.Partes).Monto);
    }

    [Fact]
    public async Task Cambiar_de_cuenta_y_tipo_recalcula_ambos_saldos()
    {
        using var cliente = await Cliente();
        var origen = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial);
        var destino = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial with { Nombre = "Segunda" });
        var datos = new DatosTransaccion(origen.Id, "gasto", 50, Fecha);
        var alta = await Crear<VistaTransaccion>(cliente, Ruta, datos);
        Assert.Equal(950, await Saldo(cliente, origen.Id));
        using var editar = await cliente.PutAsJsonAsync($"{Ruta}/{alta.Id}", datos with
        {
            CuentaId = destino.Id,
            Tipo = "ingreso"
        }, Ct);
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal(1000, await Saldo(cliente, origen.Id));
        Assert.Equal(1050, await Saldo(cliente, destino.Id));
    }

    [Fact]
    public async Task Duplicados_simultaneos_se_confirman_y_ambos_cuentan()
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial with { Moneda = "USD" });
        var datos = new DatosTransaccion(cuenta.Id, "ingreso", 10, Fecha);
        var altas = await Task.WhenAll(Crear<VistaTransaccion>(cliente, Ruta, datos),
            Crear<VistaTransaccion>(cliente, Ruta, datos with { Fecha = Fecha.AddDays(2) }));
        Assert.All(altas, t =>
        {
            Assert.Equal("confirmada", t.Estado);
            Assert.NotNull(t.ConfirmadaEn);
        });
        var repetida = Assert.Single(altas, t => t.DuplicadoDeId.HasValue);
        Assert.Equal(Assert.Single(altas, t => t.DuplicadoDeId == null).Id, repetida.DuplicadoDeId);
        Assert.Equal(1020, await Saldo(cliente, cuenta.Id));
        var otra = await Crear<VistaTransaccion>(cliente, Ruta, datos with { Fecha = Fecha.AddDays(5) });
        Assert.Equal("confirmada", otra.Estado);
        var pagina = await cliente.GetFromJsonAsync<PaginaTransacciones>(Ruta + "?pagina=2&tamano=1&tipo=ingreso", Ct);
        Assert.Equal(3, pagina!.Total);
        Assert.Equal(Fecha.AddDays(2), Assert.Single(pagina.Elementos).Fecha);
    }

    [Fact]
    public async Task Divide_reasigna_filtra_y_conserva_vinculos_inactivos()
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial);
        var a = await Crear<VistaCategoria>(cliente, Categorias, new SolicitudCategoria("Café", "gasto"));
        var b = await Crear<VistaCategoria>(cliente, Categorias, new SolicitudCategoria("Pan", "gasto"));
        var etiqueta = await Crear<VistaEtiqueta>(cliente, Etiquetas, new { nombre = "oficina" });
        var datos = new DatosTransaccion(cuenta.Id, "gasto", 100, Fecha, Comercio: "Panadería",
            EtiquetaIds: [etiqueta.Id], Partes: [new(a.Id, 40), new(b.Id, 60)]);
        var alta = await Crear<VistaTransaccion>(cliente, Ruta, datos);
        var ruta = $"{Ruta}/{alta.Id}";
        var filtro = $"?categoriaId={a.Id}&etiquetaId={etiqueta.Id}&cuentaId={cuenta.Id}&desde=2026-01-15&hasta=2026-01-15&buscar=PAN";
        var pagina = await cliente.GetFromJsonAsync<PaginaTransacciones>(Ruta + filtro, Ct);
        Assert.Equal(2, Assert.Single(pagina!.Elementos).Partes.Length);
        Assert.Equal(900, await Saldo(cliente, cuenta.Id));
        using var baja = await cliente.PostAsJsonAsync($"{Categorias}/{a.Id}/desactivar", new { reasignarAId = b.Id }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        Assert.Empty((await cliente.GetFromJsonAsync<PaginaTransacciones>(Ruta + filtro, Ct))!.Elementos);
        var actual = await cliente.GetFromJsonAsync<VistaTransaccion>(ruta, Ct);
        Assert.Equal(2, actual!.Partes.Length);
        Assert.All(actual.Partes, p => Assert.Equal(b.Id, p.CategoriaId));
        var simple = datos with { Partes = [], CategoriaId = b.Id, EtiquetaIds = [] };
        using var editar = await cliente.PutAsJsonAsync(ruta, simple, Ct);
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        await using var db = postgres.App();
        Assert.Equal(2, await db.Set<ParteTransaccion>().CountAsync(p => p.TransaccionId == alta.Id && !p.Activa, Ct));
        Assert.False((await db.Set<TransaccionEtiqueta>().SingleAsync(e => e.TransaccionId == alta.Id, Ct)).Activa);
        using var volver = await cliente.PutAsJsonAsync(ruta, simple with { EtiquetaIds = [etiqueta.Id], Partes = [new(b.Id, 100)] }, Ct);
        Assert.Equal(HttpStatusCode.OK, volver.StatusCode);
        var final = await cliente.GetFromJsonAsync<VistaTransaccion>(ruta, Ct);
        Assert.Equal(etiqueta.Id, Assert.Single(final!.EtiquetaIds));
        Assert.Equal(100, Assert.Single(final.Partes).Monto);
        Assert.Equal(900, await Saldo(cliente, cuenta.Id));
    }

    [Fact]
    public async Task No_admite_referencias_ajenas_o_inactivas_ni_expone_historial()
    {
        using var cliente = await Cliente();
        using var otro = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial);
        var otra = await Crear<VistaCuenta>(otro, "/api/cuentas", Inicial);
        var etiqueta = await Crear<VistaEtiqueta>(otro, Etiquetas, new { nombre = "privada" });
        var categoria = await Crear<VistaCategoria>(otro, Categorias, new SolicitudCategoria("Privada", "gasto"));
        var datos = new DatosTransaccion(cuenta.Id, "gasto", 10, Fecha);
        var alta = await Crear<VistaTransaccion>(cliente, Ruta, datos);
        var ruta = $"{Ruta}/{alta.Id}";
        using var ajena = await otro.PostAsJsonAsync(Ruta, datos, Ct);
        using var leer = await otro.GetAsync(ruta, Ct);
        using var historial = await otro.GetAsync(ruta + "/historial", Ct);
        using var editar = await otro.PutAsJsonAsync(ruta, datos with { CuentaId = otra.Id }, Ct);
        using var baja = await otro.PostAsJsonAsync(ruta + "/anular", new { motivo = "X" }, Ct);
        foreach (var respuesta in new[] { ajena, leer, historial, editar, baja })
            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Empty((await otro.GetFromJsonAsync<PaginaTransacciones>(Ruta + "?estado=todos", Ct))!.Elementos);
        using var tag = await cliente.PostAsJsonAsync(Ruta, datos with { EtiquetaIds = [etiqueta.Id] }, Ct);
        using var parte = await cliente.PostAsJsonAsync(Ruta, datos with { Partes = [new(categoria.Id, 10)] }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, tag.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, parte.StatusCode);
        using var moneda = await cliente.PutAsJsonAsync($"/api/cuentas/{cuenta.Id}", Inicial with { Moneda = "USD" }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, moneda.StatusCode);
        using var archivo = await cliente.PostAsJsonAsync($"/api/cuentas/{cuenta.Id}/archivar", new { }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, archivo.StatusCode);
        using var intento = await cliente.PostAsJsonAsync(Ruta, datos, Ct);
        Assert.Equal(HttpStatusCode.NotFound, intento.StatusCode);
        using var anular = await cliente.PostAsJsonAsync(ruta + "/anular", new { motivo = "Corrección" }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, anular.StatusCode);
        Assert.Equal("confirmada", (await cliente.GetFromJsonAsync<VistaTransaccion>(ruta, Ct))!.Estado);
    }

    [Fact]
    public async Task El_listado_conserva_la_misma_version_si_se_anula_despues_del_conteo()
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial);
        var alta = await Crear<VistaTransaccion>(cliente, Ruta, new DatosTransaccion(cuenta.Id, "gasto", 15, Fecha));
        var interceptor = new DespuesDelConteo(async () =>
        {
            using var baja = await cliente.PostAsJsonAsync($"{Ruta}/{alta.Id}/anular", new { motivo = "Corrección" }, Ct);
            Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        });
        await using var apiLectura = _api.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.ConfigureDbContext<FinGeniusDbContext>(o => o.AddInterceptors(interceptor))));
        using var lector = apiLectura.CreateClient();
        lector.DefaultRequestHeaders.Add("Cookie", cliente.DefaultRequestHeaders.GetValues("Cookie"));

        var durante = await lector.GetFromJsonAsync<PaginaTransacciones>(Ruta, Ct);
        Assert.Equal(1, durante!.Total);
        Assert.Equal(alta.Id, Assert.Single(durante.Elementos).Id);
        var despues = await cliente.GetFromJsonAsync<PaginaTransacciones>(Ruta, Ct);
        Assert.Equal(0, despues!.Total);
        Assert.Empty(despues.Elementos);
    }

    private sealed class DespuesDelConteo(Func<Task> accion) : DbCommandInterceptor
    {
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("count(", StringComparison.OrdinalIgnoreCase) &&
                command.CommandText.Contains("FROM transaccion ", StringComparison.OrdinalIgnoreCase))
                await accion();
            return result;
        }
    }

    [Fact]
    public async Task Una_etiqueta_archivada_se_conserva_pero_no_puede_volver_a_asignarse()
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial);
        var etiqueta = await Crear<VistaEtiqueta>(cliente, Etiquetas, new { nombre = "viaje" });
        var datos = new DatosTransaccion(cuenta.Id, "gasto", 30, Fecha, EtiquetaIds: [etiqueta.Id]);
        var alta = await Crear<VistaTransaccion>(cliente, Ruta, datos);
        var ruta = $"{Ruta}/{alta.Id}";
        using var baja = await cliente.PostAsJsonAsync($"{Etiquetas}/{etiqueta.Id}/archivar", new { }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        using var conservar = await cliente.PutAsJsonAsync(ruta, datos with { Descripcion = "Taxi" }, Ct);
        Assert.Equal(HttpStatusCode.OK, conservar.StatusCode);
        Assert.Equal(etiqueta.Id, Assert.Single((await cliente.GetFromJsonAsync<VistaTransaccion>(ruta, Ct))!.EtiquetaIds));
        using var quitar = await cliente.PutAsJsonAsync(ruta, datos with { EtiquetaIds = [] }, Ct);
        Assert.Equal(HttpStatusCode.OK, quitar.StatusCode);
        using var intento = await cliente.PutAsJsonAsync(ruta, datos, Ct);
        Assert.Equal(HttpStatusCode.Conflict, intento.StatusCode);
        Assert.Empty((await cliente.GetFromJsonAsync<VistaTransaccion>(ruta, Ct))!.EtiquetaIds);
        Assert.Equal(970, await Saldo(cliente, cuenta.Id));
    }

    [Fact]
    public async Task Editar_el_monto_avisa_del_duplicado_y_conserva_la_confirmacion()
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial);
        var datos = new DatosTransaccion(cuenta.Id, "gasto", 40, Fecha);
        var original = await Crear<VistaTransaccion>(cliente, Ruta, datos);
        var otra = await Crear<VistaTransaccion>(cliente, Ruta, datos with { Monto = 25 });
        Assert.Equal(935, await Saldo(cliente, cuenta.Id));
        var ruta = $"{Ruta}/{otra.Id}";
        using var editar = await cliente.PutAsJsonAsync(ruta, datos, Ct);
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        var editada = await editar.Content.ReadFromJsonAsync<VistaTransaccion>(Ct);
        Assert.Equal("confirmada", editada!.Estado);
        Assert.Equal(original.Id, editada.DuplicadoDeId);
        Assert.Equal(otra.ConfirmadaEn!.Value, editada.ConfirmadaEn!.Value, TimeSpan.FromMicroseconds(1)); // PostgreSQL guarda microsegundos.
        Assert.Equal(920, await Saldo(cliente, cuenta.Id));
        for (var i = 0; i < 2; i++)
        {
            using var confirmar = await cliente.PostAsJsonAsync(ruta + "/confirmar", new { }, Ct);
            Assert.Equal(HttpStatusCode.OK, confirmar.StatusCode);
        }
        Assert.Equal(920, await Saldo(cliente, cuenta.Id));
        var historial = await cliente.GetFromJsonAsync<CambioTransaccion[]>(ruta + "/historial", Ct);
        Assert.Equal(["crear", "editar"], historial!.Select(c => c.Accion));
    }

    [Theory]
    [InlineData("tarjeta_credito")]
    [InlineData("prestamo")]
    public async Task El_saldo_de_deuda_sube_con_gastos_y_baja_con_ingresos(string tipo)
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial with { Tipo = tipo });
        Assert.Equal(1000, cuenta.SaldoActual);
        Assert.Equal(1000, await Saldo(cliente, cuenta.Id));
        var datos = new DatosTransaccion(cuenta.Id, "gasto", 20.1234m, Fecha);
        var gasto = await Crear<VistaTransaccion>(cliente, Ruta, datos);
        var deuda = await Saldo(cliente, cuenta.Id);
        Assert.Equal(1020.1234m, deuda);
        Assert.True(deuda.Scale <= 4, "La API debe devolver hasta cuatro decimales.");
        await Crear<VistaTransaccion>(cliente, Ruta, datos with { Tipo = "ingreso", Monto = 100 });
        Assert.Equal(920.1234m, await Saldo(cliente, cuenta.Id));
        using var baja = await cliente.PostAsJsonAsync($"{Ruta}/{gasto.Id}/anular", new { motivo = "Corrección" }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        Assert.Equal(900, await Saldo(cliente, cuenta.Id));
    }

    [Fact]
    public async Task La_fecha_del_movimiento_respeta_la_apertura_al_crear_y_cambiar_fecha_o_cuenta()
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial with { FechaApertura = Fecha });
        var otra = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial with { FechaApertura = Fecha.AddDays(1) });
        var datos = new DatosTransaccion(cuenta.Id, "gasto", 10, Fecha);
        var anterior = datos with { Fecha = Fecha.AddDays(-1) };
        using var crearAntes = await cliente.PostAsJsonAsync(Ruta, anterior, Ct);
        var alta = await Crear<VistaTransaccion>(cliente, Ruta, datos);
        var ruta = $"{Ruta}/{alta.Id}";
        using var cambiarFecha = await cliente.PutAsJsonAsync(ruta, anterior, Ct);
        using var cambiarCuenta = await cliente.PutAsJsonAsync(ruta, datos with { CuentaId = otra.Id }, Ct);
        foreach (var respuesta in new[] { crearAntes, cambiarFecha, cambiarCuenta })
        {
            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(1, problema.GetProperty("errors").GetProperty("fecha").GetArrayLength());
        }

        await using var db = postgres.App();
        await db.Database.ExecuteSqlAsync($"UPDATE transaccion SET fecha = {anterior.Fecha} WHERE id = {alta.Id}", Ct);
        using var editarImporte = await cliente.PutAsJsonAsync(ruta, anterior with { Monto = 25 }, Ct);
        Assert.Equal(HttpStatusCode.OK, editarImporte.StatusCode);
        Assert.Equal(975, await Saldo(cliente, cuenta.Id));
    }

    [Fact]
    public async Task La_apertura_puede_coincidir_con_el_primer_movimiento_no_anulado()
    {
        using var cliente = await Cliente();
        var cuenta = await Crear<VistaCuenta>(cliente, "/api/cuentas", Inicial);
        var datos = new DatosTransaccion(cuenta.Id, "gasto", 10, Fecha);
        var primero = await Crear<VistaTransaccion>(cliente, Ruta, datos);
        await Crear<VistaTransaccion>(cliente, Ruta, datos with { Fecha = Fecha.AddDays(1) });
        var ruta = $"/api/cuentas/{cuenta.Id}";
        var nueva = Inicial with { FechaApertura = Fecha.AddDays(1) };
        using var conflicto = await cliente.PutAsJsonAsync(ruta, nueva, Ct);
        Assert.Equal(HttpStatusCode.Conflict, conflicto.StatusCode);
        using var baja = await cliente.PostAsJsonAsync($"{Ruta}/{primero.Id}/anular", new { motivo = "Corrección" }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        using var editar = await cliente.PutAsJsonAsync(ruta, nueva, Ct);
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal(nueva.FechaApertura, (await editar.Content.ReadFromJsonAsync<VistaCuenta>(Ct))!.Datos.FechaApertura);
    }

    [Fact]
    public async Task Valida_sesion_origen_filtros_y_partidas()
    {
        using var anonimo = _api.CreateClient();
        using var sinSesion = await anonimo.GetAsync(Ruta, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, sinSesion.StatusCode);
        Assert.True(sinSesion.Headers.CacheControl?.NoStore);
        using var cliente = await Cliente();
        using var filtros = await cliente.GetAsync(Ruta + "?desde=2026-02-01&hasta=2026-01-01", Ct);
        Assert.Equal(HttpStatusCode.BadRequest, filtros.StatusCode);
        var datos = new DatosTransaccion(Guid.NewGuid(), "gasto", 10, Fecha, Partes: [new(Guid.NewGuid(), 9)]);
        using var partida = await cliente.PostAsJsonAsync(Ruta, datos, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, partida.StatusCode);
        cliente.DefaultRequestHeaders.Remove("Origin");
        using var origen = await cliente.PostAsJsonAsync(Ruta, datos, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, origen.StatusCode);
    }
}
