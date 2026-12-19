using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FinGenius.Application;
using FinGenius.Domain;
using FinGenius.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using OtpNet;
using Xunit;

namespace FinGenius.IntegrationTests;

[Collection<ColeccionPostgres>]
[Trait("Categoria", "Docker")]
public sealed class RecuperacionHttpTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly string Anterior = $"A!9{Guid.NewGuid():N}";
    private static readonly string Nueva = $"B!8{Guid.NewGuid():N}";
    private static readonly string Hash = new HashContrasena().Crear(Anterior);
    private readonly FakeTimeProvider _reloj = new(new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
    private readonly string _correo = $"{Guid.NewGuid():N}@example.test";
    private readonly Doble _doble = new();
    private readonly FabricaApi _raiz = new();
    private WebApplicationFactory<Program> _api = null!;
    private HttpClient _http = null!;
    private Guid _usuario;
    private byte[] _secreto = [];
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = _raiz.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:FinGenius", postgres.ConexionApp)
            .UseSetting("ConnectionStrings:Trabajos", postgres.ConexionTrabajos)
            .ConfigureServices(s =>
            {
                s.AddSingleton<TimeProvider>(_reloj);
                s.AddSingleton<IColaAcceso>(_doble);
                s.AddSingleton<IColaRecuperacion>(_doble);
                s.AddSingleton<IProveedorCorreo>(_doble);
                s.AddSingleton(new EnlacesWeb("https://web.example.test"));
                s.AddScoped<EnviarRecuperacion>();
                s.AddScoped<EnviarAvisosAcceso>();
            }));
        _http = Navegador();
        var usuario = new Usuario(_correo, "<Ana>", Hash, null, "es", Tema.Claro, PlanUsuario.Gratuito, EstadoUsuario.Activo, "v1", _reloj);
        _usuario = usuario.Id;
        var mfa = _api.Services.GetRequiredService<IServicioMfa>();
        var secreto = mfa.CrearSecreto(_usuario, _correo);
        _secreto = Base32Encoding.ToBytes(secreto.Base32);
        var configuracion = new ConfiguracionSeguridad(_usuario, MetodoMfa.Totp, 0, secreto.Cifrado);
        configuracion.Verificar(mfa.CrearRespaldo(_usuario).Cifrado, _reloj);
        await using var db = postgres.App();
        db.AddRange(usuario, configuracion);
        await db.SaveChangesAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _api.DisposeAsync();
        await _raiz.DisposeAsync();
    }

    private HttpClient Navegador()
    {
        var cliente = _api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });
        cliente.DefaultRequestHeaders.Add("Origin", "https://localhost");
        return cliente;
    }

    private static async Task<(HttpStatusCode Estado, string Cuerpo)> Enviar(HttpClient cliente, string ruta, object cuerpo)
    {
        using var respuesta = await cliente.PostAsJsonAsync($"/api/identidad/{ruta}", cuerpo, Ct);
        return (respuesta.StatusCode, await respuesta.Content.ReadAsStringAsync(Ct));
    }

    private Task<(HttpStatusCode Estado, string Cuerpo)> Pedir(string? correo = null) =>
        Enviar(_http, "recuperacion", new { correo = correo ?? _correo });

    private async Task<HttpStatusCode> Confirmar(string token, string? contrasena = null) =>
        (await Enviar(_http, "recuperacion/confirmar", new { token, contrasena = contrasena ?? Nueva, confirmacion = contrasena ?? Nueva })).Estado;

    private async Task<string?> Paso(HttpClient cliente, string contrasena)
    {
        var (estado, cuerpo) = await Enviar(cliente, "login", new { correo = _correo, contrasena });
        return estado == HttpStatusCode.OK ? JsonDocument.Parse(cuerpo).RootElement.GetProperty("siguientePaso").GetString() : null;
    }

    private async Task Abrir(HttpClient cliente)
    {
        Assert.Equal("resolver_mfa", await Paso(cliente, Anterior));
        var codigo = new Totp(_secreto).ComputeTotp(_reloj.GetUtcNow().UtcDateTime);
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(cliente, "mfa/verificar", new { codigo, confiarDispositivo = true })).Estado);
    }

    private async Task<string> Procesar((Guid Usuario, Guid Token) trabajo)
    {
        var antes = _doble.Mensajes.Count;
        using var ambito = _api.Services.CreateScope();
        await ambito.ServiceProvider.GetRequiredService<EnviarRecuperacion>().Ejecutar(trabajo.Usuario, trabajo.Token, Ct);
        if (_doble.Mensajes.Count == antes)
        {
            return "";
        }

        var mensaje = _doble.Mensajes.Last();
        Assert.Equal(_correo, mensaje.Destinatario);
        var enlace = Regex.Match(mensaje.Texto, "https://web\\.example\\.test/recuperar#token=([A-Za-z0-9_-]{43}) ");
        return enlace.Success ? enlace.Groups[1].Value : "sin enlace";
    }

    private async Task<string> Token()
    {
        Assert.Equal(HttpStatusCode.Accepted, (await Pedir()).Estado);
        return await Procesar(_doble.Enlaces.Last());
    }

    [Fact]
    public async Task Cambio_cierra_sesiones_olvida_dispositivos_avisa_y_consume_el_enlace()
    {
        using var abierta = Navegador();
        await Abrir(abierta);
        using (var antes = await abierta.GetAsync("/api/identidad/sesion", Ct))
        {
            Assert.Equal(HttpStatusCode.OK, antes.StatusCode);
        }

        Assert.Equal("sesion_abierta", await Paso(abierta, Anterior));
        var token = await Token();
        Assert.Contains("&lt;Ana&gt;", _doble.Mensajes.Last().Html, StringComparison.Ordinal);
        var resultados = await Task.WhenAll(Confirmar(token), Confirmar(token));
        Assert.Single(resultados, r => r == HttpStatusCode.NoContent);
        Assert.Single(resultados, r => r == HttpStatusCode.BadRequest);
        Assert.Equal(_doble.Enlaces.Last(), Assert.Single(_doble.Cambios));

        using var despues = await abierta.GetAsync("/api/identidad/sesion", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, despues.StatusCode);
        Assert.Null(await Paso(abierta, Anterior));
        Assert.Equal("resolver_mfa", await Paso(abierta, Nueva));
        await using var db = postgres.Migrador();
        Assert.False(await db.Sesiones.AnyAsync(s => s.UsuarioId == _usuario && (s.RevocadaEn == null || s.ConfiableHasta != null), Ct));
        Assert.Single(await db.Auditorias.Where(a => a.UsuarioAfectadoId == _usuario && a.Accion == "cambiar_contrasena").ToListAsync(Ct));
        Assert.False(await db.TokensAcceso.AnyAsync(t => t.UsuarioId == _usuario && t.TokenHash.Contains(token), Ct));
    }

    [Fact]
    public async Task Respuesta_es_identica_exista_o_no_la_cuenta()
    {
        var conocida = await Pedir();
        var desconocida = await Pedir($"{Guid.NewGuid():N}@example.test");
        Assert.Equal(conocida, desconocida);
        Assert.Equal(HttpStatusCode.Accepted, conocida.Estado);
        Assert.Equal(2, _doble.Enlaces.Count);
        Assert.Equal("", await Procesar(_doble.Enlaces.Last()));
    }

    [Fact]
    public async Task Enlace_vence_a_los_treinta_minutos()
    {
        var token = await Token();
        _reloj.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(HttpStatusCode.BadRequest, await Confirmar(token));
        Assert.Equal("", await Procesar(_doble.Enlaces.Last()));
        Assert.Equal("resolver_mfa", await Paso(_http, Anterior));
    }

    [Fact]
    public async Task Solo_sirve_el_ultimo_enlace_y_hay_un_maximo_por_hora()
    {
        var primero = await Token();
        var segundo = await Token();
        var reintento = await Procesar(_doble.Enlaces.Last());
        Assert.Equal(HttpStatusCode.BadRequest, await Confirmar(primero));
        Assert.Equal(HttpStatusCode.BadRequest, await Confirmar(segundo));
        Assert.NotEqual("", await Token());
        Assert.Equal("", await Token());
        Assert.Equal(HttpStatusCode.BadRequest, await Confirmar(reintento));
        _reloj.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.NoContent, await Confirmar(await Token()));
    }

    [Fact]
    public async Task Aviso_de_cambio_solo_se_envia_si_el_cambio_quedo_guardado()
    {
        var token = await Token();
        var (usuario, id) = _doble.Enlaces.Last();
        async Task<int> Avisar()
        {
            using var ambito = _api.Services.CreateScope();
            await ambito.ServiceProvider.GetRequiredService<EnviarAvisosAcceso>().ContrasenaCambiada(usuario, id, Ct);
            return _doble.Mensajes.Count(m => m.Asunto == "Cambiaste tu contraseña de FinGenius");
        }

        // Equivale a encolar el aviso y que la transacción no llegue a confirmarse.
        Assert.Equal(0, await Avisar());
        Assert.Equal(HttpStatusCode.NoContent, await Confirmar(token));
        Assert.Equal(1, await Avisar());
    }

    [Fact]
    public async Task Cambio_invalida_un_segundo_factor_a_medias()
    {
        using var enCurso = Navegador();
        Assert.Equal("resolver_mfa", await Paso(enCurso, Anterior));
        Assert.Equal(HttpStatusCode.NoContent, await Confirmar(await Token()));
        var codigo = new Totp(_secreto).ComputeTotp(_reloj.GetUtcNow().UtcDateTime);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(enCurso, "mfa/verificar", new { codigo })).Estado);
    }

    [Fact]
    public async Task Contrasena_debil_no_consume_el_enlace()
    {
        var token = await Token();
        Assert.Equal(HttpStatusCode.BadRequest, await Confirmar(token, "corta"));
        Assert.Equal(HttpStatusCode.NoContent, await Confirmar(token));
    }

    [Fact]
    public async Task Recuperar_no_desbloquea_la_cuenta()
    {
        for (var i = 0; i < 3; i++)
        {
            Assert.Null(await Paso(_http, "incorrecta"));
        }

        Assert.Equal(HttpStatusCode.NoContent, await Confirmar(await Token()));
        Assert.Equal(HttpStatusCode.Locked, (await Enviar(_http, "login", new { correo = _correo, contrasena = Nueva })).Estado);
    }

    [Fact]
    public async Task Cuenta_solo_de_google_recibe_una_explicacion_sin_enlace()
    {
        await using (var db = postgres.App())
        {
            await db.Usuarios.Where(u => u.Id == _usuario).ExecuteUpdateAsync(s => s
                .SetProperty(u => u.SujetoGoogle, $"google-{_usuario:N}").SetProperty(u => u.HashContrasena, (string?)null), Ct);
        }

        Assert.Equal("sin enlace", await Token());
        Assert.Contains("Google", _doble.Mensajes.Last().Texto, StringComparison.Ordinal);
    }

    private sealed class Doble : IColaAcceso, IColaRecuperacion, IProveedorCorreo
    {
        public ConcurrentQueue<(Guid, Guid)> Enlaces { get; } = new();
        public ConcurrentQueue<(Guid, Guid)> Cambios { get; } = new();
        public ConcurrentQueue<MensajeCorreo> Mensajes { get; } = new();
        public void Enlace(Guid usuario, Guid token) => Enlaces.Enqueue((usuario, token));
        public void ContrasenaCambiada(Guid usuario, Guid token) => Cambios.Enqueue((usuario, token));
        public void Bloqueo(Guid usuario) { }
        public void Desbloqueo(Guid usuario) { }
        public void DispositivoNuevo(Guid usuario, Guid sesion) { }
        public Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken)
        {
            Mensajes.Enqueue(mensaje);
            return Task.CompletedTask;
        }
    }
}
