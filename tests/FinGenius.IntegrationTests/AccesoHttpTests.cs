using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
public sealed class AccesoHttpTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Edge = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/140.0 Safari/537.36 Edg/140.0";
    private static readonly string Contrasena = $"A!9{Guid.NewGuid():N}";
    private static readonly string Hash = new HashContrasena().Crear(Contrasena);
    private readonly FakeTimeProvider _reloj = new(new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
    private readonly string _correo = $"{Guid.NewGuid():N}@example.test";
    private readonly Cola _cola = new();
    private readonly FabricaApi _raiz = new();
    private WebApplicationFactory<Program> _api = null!;
    private Usuario _usuario = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = _raiz.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:FinGenius", postgres.ConexionApp)
            .UseSetting("ConnectionStrings:Trabajos", postgres.ConexionTrabajos)
            .UseSetting("Identidad:OrigenWeb", "https://web.example.test")
            .ConfigureServices(s =>
            {
                s.AddSingleton<TimeProvider>(_reloj);
                s.AddSingleton<IColaAcceso>(_cola);
                s.AddSingleton<IColaRegistro>(_cola);
            }));
        _usuario = await Crear(_correo, EstadoUsuario.PendienteMfa);
    }

    public async ValueTask DisposeAsync()
    {
        await _api.DisposeAsync();
        await _raiz.DisposeAsync();
    }

    private async Task<Usuario> Crear(string correo, EstadoUsuario estado)
    {
        await using var db = postgres.App();
        var usuario = new Usuario(correo, "Ana", Hash, null, "es", Tema.Claro, PlanUsuario.Gratuito, estado, "v1", _reloj);
        db.Add(usuario);
        await db.SaveChangesAsync(Ct);
        return usuario;
    }

    private HttpClient Navegador(string agente = Edge, bool gestionarCookies = true)
    {
        var cliente = _api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost"), HandleCookies = gestionarCookies });
        cliente.DefaultRequestHeaders.Add("Origin", "https://localhost");
        cliente.DefaultRequestHeaders.UserAgent.ParseAdd(agente);
        return cliente;
    }

    private static async Task<(HttpStatusCode Estado, JsonElement Cuerpo)> Enviar(HttpClient cliente, string ruta, object? cuerpo = null)
    {
        using var respuesta = await cliente.PostAsJsonAsync($"/api/identidad/{ruta}", cuerpo ?? new { }, Ct);
        var texto = await respuesta.Content.ReadAsStringAsync(Ct);
        return (respuesta.StatusCode, texto.Length == 0 ? default : JsonDocument.Parse(texto).RootElement);
    }

    private Task<(HttpStatusCode Estado, JsonElement Cuerpo)> Login(HttpClient cliente, string? contrasena = null, string? correo = null) =>
        Enviar(cliente, "login", new { correo = correo ?? _correo, contrasena = contrasena ?? Contrasena });

    private async Task<string> LoginPaso(HttpClient cliente)
    {
        var (estado, cuerpo) = await Login(cliente);
        Assert.Equal(HttpStatusCode.OK, estado);
        return cuerpo.GetProperty("siguientePaso").GetString()!;
    }

    private static async Task<HttpStatusCode> Sesion(HttpClient cliente)
    {
        using var respuesta = await cliente.GetAsync("/api/identidad/sesion", Ct);
        return respuesta.StatusCode;
    }

    private string Codigo(string secreto) => new Totp(Base32Encoding.ToBytes(secreto)).ComputeTotp(_reloj.GetUtcNow().UtcDateTime);

    private string Erroneo(string secreto) => Enumerable.Range(0, 10).Select(n => new string((char)('0' + n), 6))
        .First(c => new[] { -30, 0, 30 }.All(s => new Totp(Base32Encoding.ToBytes(secreto))
            .ComputeTotp(_reloj.GetUtcNow().AddSeconds(s).UtcDateTime) != c));

    /// <summary>Activa el segundo factor y avanza el reloj para que el código siguiente sea distinto.</summary>
    private async Task<(string Secreto, string[] Respaldos)> Activar(HttpClient cliente)
    {
        Assert.Equal("configurar_mfa", await LoginPaso(cliente));
        var (_, totp) = await Enviar(cliente, "mfa/configurar");
        var secreto = totp.GetProperty("secreto").GetString()!;
        var (estado, cuerpo) = await Enviar(cliente, "mfa/confirmar", new { codigo = Codigo(secreto) });
        Assert.Equal(HttpStatusCode.OK, estado);
        _reloj.Advance(TimeSpan.FromSeconds(90));
        return (secreto, [.. cuerpo.GetProperty("codigosRespaldo").EnumerateArray().Select(c => c.GetString()!)]);
    }

    private async Task<Usuario> Leer()
    {
        await using var db = postgres.App();
        return await db.Usuarios.SingleAsync(u => u.Id == _usuario.Id, Ct);
    }

    [Fact]
    public async Task Alta_activa_la_cuenta_y_abre_sesion_con_cookies_protegidas()
    {
        using var cliente = Navegador();
        Assert.Equal(HttpStatusCode.Unauthorized, await Sesion(cliente));
        Assert.Equal("configurar_mfa", await LoginPaso(cliente));
        Assert.Equal(HttpStatusCode.Unauthorized, await Sesion(cliente));
        var (_, primero) = await Enviar(cliente, "mfa/configurar");
        var (_, totp) = await Enviar(cliente, "mfa/configurar");
        var viejo = primero.GetProperty("secreto").GetString()!;
        var secreto = totp.GetProperty("secreto").GetString()!;
        Assert.NotEqual(viejo, secreto);
        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(cliente, "mfa/confirmar", new { codigo = Erroneo(secreto) })).Estado);

        using var respuesta = await cliente.PostAsJsonAsync("/api/identidad/mfa/confirmar", new { codigo = Codigo(secreto) }, Ct);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl!.NoStore);
        var cookies = respuesta.Headers.GetValues("Set-Cookie").ToArray();
        Assert.Equal(3, cookies.Length);
        Assert.All(cookies, c =>
        {
            Assert.StartsWith("__Host-fg_", c, StringComparison.Ordinal);
            Assert.Contains("path=/", c, StringComparison.Ordinal);
            Assert.Contains("secure", c, StringComparison.Ordinal);
            Assert.Contains("httponly", c, StringComparison.Ordinal);
            Assert.Contains("samesite=lax", c, StringComparison.Ordinal);
            Assert.DoesNotContain("domain", c, StringComparison.OrdinalIgnoreCase);
        });
        Assert.DoesNotContain("max-age", cookies.Single(c => c.StartsWith("__Host-fg_sesion", StringComparison.Ordinal)), StringComparison.Ordinal);

        var perfil = await cliente.GetFromJsonAsync<JsonElement>("/api/identidad/sesion", Ct);
        Assert.Equal(_correo, perfil.GetProperty("correo").GetString());
        Assert.Equal(EstadoUsuario.Activo, (await Leer()).Estado);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(cliente, "mfa/configurar")).Estado);
        Assert.Equal(_usuario.Id, Assert.Single(_cola.Dispositivos).Item1);

        await using var db = postgres.Migrador();
        var sesion = await db.Sesiones.SingleAsync(s => s.UsuarioId == _usuario.Id, Ct);
        Assert.Equal(("Windows", "Edge"), (sesion.Dispositivo, sesion.Navegador));
        var valor = cookies.Single(c => c.StartsWith("__Host-fg_sesion", StringComparison.Ordinal)).Split(';')[0].Split('=', 2)[1];
        Assert.Equal(Secretos.Resumir(valor), sesion.TokenHash);
        Assert.Single(await db.Auditorias.Where(a => a.UsuarioAfectadoId == _usuario.Id && a.Accion == "activar_mfa").ToListAsync(Ct));
    }

    [Fact]
    public async Task Fallos_al_configurar_no_bloquean_una_cuenta_nueva()
    {
        using var cliente = Navegador();
        Assert.Equal("configurar_mfa", await LoginPaso(cliente));
        var (_, totp) = await Enviar(cliente, "mfa/configurar");
        var codigo = Erroneo(totp.GetProperty("secreto").GetString()!);
        for (var i = 1; i <= Usuario.MaximoIntentos; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(cliente, "mfa/confirmar", new { codigo })).Estado);
        }

        Assert.Equal("configurar_mfa", await LoginPaso(cliente));
        Assert.Empty(_cola.Bloqueos);
    }

    [Fact]
    public async Task Autenticar_antes_del_login_no_oculta_un_bloqueo_concurrente()
    {
        var token = Secretos.Crear();
        var usuario = await Crear($"{Guid.NewGuid():N}@example.test", EstadoUsuario.Activo);
        await using var db = postgres.App();
        db.Add(new Sesion(usuario.Id, Secretos.Resumir(token), "Equipo", _reloj));
        await db.SaveChangesAsync(Ct);

        using var ambito = _api.Services.CreateScope();
        var servicios = ambito.ServiceProvider;
        Assert.NotNull(await servicios.GetRequiredService<ValidarSesion>().Ejecutar(token, Ct));
        var bloquear = await db.Usuarios.SingleAsync(u => u.Id == usuario.Id, Ct);
        for (var i = 0; i < Usuario.MaximoIntentos; i++)
        {
            bloquear.RegistrarFallo(_reloj);
        }
        await db.SaveChangesAsync(Ct);

        var login = await servicios.GetRequiredService<IniciarSesion>().Ejecutar(
            new() { Correo = usuario.Correo, Contrasena = Contrasena }, null, new("Equipo", null, null), Ct);
        Assert.Equal(PasoAcceso.Bloqueado, login.Paso);
    }

    [Fact]
    public async Task Una_actividad_leida_antes_del_logout_no_puede_guardarse_despues()
    {
        var hash = Secretos.Resumir(Secretos.Crear());
        await using var db = postgres.App();
        var sesion = new Sesion(_usuario.Id, hash, "Equipo", _reloj);
        db.Add(sesion);
        await db.SaveChangesAsync(Ct);
        using var ambito = _api.Services.CreateScope();
        var datos = ambito.ServiceProvider.GetRequiredService<IPersistenciaAcceso>();
        var anterior = (await datos.SesionPorHash(hash, Ct))!.Value.Sesion.UltimaActividad;
        _reloj.Advance(TimeSpan.FromMinutes(2));
        sesion.Revocar(_reloj.GetUtcNow());
        await db.SaveChangesAsync(Ct);
        Assert.False(await datos.ActualizarActividad(sesion.Id, anterior, _reloj.GetUtcNow(), Ct));
        await db.Entry(sesion).ReloadAsync(Ct);
        Assert.Equal(anterior, sesion.UltimaActividad);
        Assert.NotNull(sesion.RevocadaEn);
    }

    [Fact]
    public async Task Logout_revoca_aunque_se_haya_agotado_el_limite_de_acceso()
    {
        using var cliente = Navegador();
        await Activar(cliente);
        HttpStatusCode estado = default;
        for (var i = 0; i <= 30 && estado != HttpStatusCode.TooManyRequests; i++)
        {
            estado = (await Enviar(cliente, "mfa/configurar")).Estado;
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, estado);
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(cliente, "logout")).Estado);
        await using var db = postgres.App();
        Assert.NotNull((await db.Sesiones.SingleAsync(s => s.UsuarioId == _usuario.Id, Ct)).RevocadaEn);
    }

    [Fact]
    public async Task Rechazo_es_identico_exista_o_no_la_cuenta()
    {
        using var cliente = Navegador();
        var conocida = await Login(cliente, "otra-contrasena");
        var desconocida = await Login(cliente, correo: $"{Guid.NewGuid():N}@example.test");
        Assert.Equal(HttpStatusCode.Unauthorized, conocida.Estado);
        Assert.Equal(conocida.Estado, desconocida.Estado);
        Assert.Equal(conocida.Cuerpo.GetProperty("title").GetString(), desconocida.Cuerpo.GetProperty("title").GetString());
        Assert.Equal(conocida.Cuerpo.EnumerateObject().Select(p => p.Name), desconocida.Cuerpo.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Correo_sin_verificar_recibe_un_desafio_nuevo()
    {
        var correo = $"{Guid.NewGuid():N}@example.test";
        var usuario = await Crear(correo, EstadoUsuario.PendienteCorreo);
        using var cliente = Navegador();
        var (estado, cuerpo) = await Login(cliente, correo: correo);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal("verificar_correo", cuerpo.GetProperty("siguientePaso").GetString());
        Assert.Equal((usuario.Id, cuerpo.GetProperty("desafioId").GetGuid()), Assert.Single(_cola.Codigos));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(cliente, "mfa/configurar")).Estado);
    }

    [Fact]
    public async Task Tres_fallos_bloquean_avisan_y_solo_el_desbloqueo_devuelve_el_acceso()
    {
        using var cliente = Navegador();
        var (secreto, _) = await Activar(cliente);
        using var atacante = Navegador();
        for (var i = 0; i < 3; i++)
        {
            Assert.Empty(_cola.Bloqueos);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(atacante, "incorrecta")).Estado);
        }

        Assert.Equal(_usuario.Id, Assert.Single(_cola.Bloqueos));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(atacante, "incorrecta")).Estado);
        Assert.Single(_cola.Bloqueos);
        Assert.Equal(HttpStatusCode.Locked, (await Login(atacante)).Estado);
        Assert.Equal(HttpStatusCode.OK, await Sesion(cliente));

        using (var ambito = _api.Services.CreateScope())
        {
            var caso = ActivatorUtilities.CreateInstance<DesbloquearCuenta>(ambito.ServiceProvider);
            Assert.True(await caso.Ejecutar(_correo.ToUpperInvariant(), "Identidad verificada por soporte", Ct));
        }

        Assert.Equal("resolver_mfa", await LoginPaso(atacante));
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(atacante, "mfa/verificar", new { codigo = Codigo(secreto) })).Estado);
        await using var db = postgres.Migrador();
        var acciones = await db.Auditorias.Where(a => a.UsuarioAfectadoId == _usuario.Id).OrderBy(a => a.Fecha).ToListAsync(Ct);
        Assert.Equal(["activar_mfa", "bloquear_cuenta", "desbloquear_cuenta"], acciones.Select(a => a.Accion).Order());
        Assert.Equal("Identidad verificada por soporte", acciones.Single(a => a.Accion == "desbloquear_cuenta").Motivo);
    }

    [Fact]
    public async Task Repetir_la_contrasena_no_reinicia_los_intentos_del_segundo_factor()
    {
        using var cliente = Navegador();
        var (secreto, respaldos) = await Activar(cliente);
        using var atacante = Navegador();
        for (var restantes = 2; restantes >= 0; restantes--)
        {
            Assert.Equal("resolver_mfa", await LoginPaso(atacante));
            var (estado, cuerpo) = await Enviar(atacante, "mfa/verificar", new { codigo = Erroneo(secreto) });
            Assert.Equal(restantes > 0 ? HttpStatusCode.BadRequest : HttpStatusCode.Locked, estado);
            if (restantes > 0)
            {
                Assert.Equal(restantes, cuerpo.GetProperty("intentosRestantes").GetInt32());
            }
        }

        Assert.Single(_cola.Bloqueos);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(atacante, "mfa/verificar", new { codigoRespaldo = respaldos[0] })).Estado);
    }

    [Fact]
    public async Task Codigo_totp_no_se_puede_reutilizar_ni_en_paralelo()
    {
        using var cliente = Navegador();
        var (secreto, _) = await Activar(cliente);
        using var uno = Navegador(gestionarCookies: false);
        using var login = await uno.PostAsJsonAsync("/api/identidad/login", new { correo = _correo, contrasena = Contrasena }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var desafio = Assert.Single(login.Headers.GetValues("Set-Cookie")).Split(';')[0];
        uno.DefaultRequestHeaders.Add("Cookie", desafio);
        var codigo = Codigo(secreto);
        var resultados = await Task.WhenAll(Enviar(uno, "mfa/verificar", new { codigo }), Enviar(uno, "mfa/verificar", new { codigo }));
        Assert.Single(resultados, r => r.Estado == HttpStatusCode.NoContent);
        Assert.Single(resultados, r => r.Estado == HttpStatusCode.Unauthorized);
        using var dos = Navegador();
        Assert.Equal("resolver_mfa", await LoginPaso(dos));
        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(dos, "mfa/verificar", new { codigo })).Estado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Factor_ilegible_no_abre_sesion_ni_cuenta_un_fallo(bool respaldo)
    {
        using var titular = Navegador();
        var (secreto, codigos) = await Activar(titular);
        using var nuevo = Navegador();
        Assert.Equal("resolver_mfa", await LoginPaso(nuevo));
        await using var db = postgres.App();
        var configuracion = db.ConfiguracionesSeguridad.Where(c => c.UsuarioId == _usuario.Id);
        byte[] ilegible = [0];
        if (respaldo)
        {
            await configuracion.ExecuteUpdateAsync(c => c.SetProperty(x => x.RespaldoCifrado, ilegible), Ct);
        }
        else
        {
            await configuracion.ExecuteUpdateAsync(c => c.SetProperty(x => x.SecretoMfaCifrado, ilegible), Ct);
        }

        object entrada = respaldo ? new { codigoRespaldo = codigos[0] } : new { codigo = Codigo(secreto) };
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Enviar(nuevo, "mfa/verificar", entrada)).Estado);
        Assert.Equal(HttpStatusCode.Unauthorized, await Sesion(nuevo));
        Assert.Equal(0, (await Leer()).IntentosFallidos);
    }

    [Fact]
    public async Task Codigo_de_respaldo_sirve_una_vez()
    {
        using var cliente = Navegador();
        var (_, respaldos) = await Activar(cliente);
        using var otro = Navegador();
        Assert.Equal("resolver_mfa", await LoginPaso(otro));
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(otro, "mfa/verificar", new { codigoRespaldo = respaldos[3] })).Estado);
        Assert.Equal(0, (await Leer()).IntentosFallidos);
        using var tercero = Navegador();
        Assert.Equal("resolver_mfa", await LoginPaso(tercero));
        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(tercero, "mfa/verificar", new { codigoRespaldo = respaldos[3] })).Estado);
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(tercero, "mfa/verificar", new { codigoRespaldo = respaldos[4] })).Estado);
    }

    [Fact]
    public async Task Dispositivo_de_confianza_omite_el_segundo_factor_treinta_dias()
    {
        using var cliente = Navegador();
        var (secreto, _) = await Activar(cliente);
        using var nuevo = Navegador();
        Assert.Equal("resolver_mfa", await LoginPaso(nuevo));
        Assert.Equal(HttpStatusCode.NoContent,
            (await Enviar(nuevo, "mfa/verificar", new { codigo = Codigo(secreto), confiarDispositivo = true })).Estado);
        Assert.Equal(2, _cola.Dispositivos.Count);
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(nuevo, "logout")).Estado);
        Assert.Equal(HttpStatusCode.Unauthorized, await Sesion(nuevo));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(nuevo, "incorrecta")).Estado);
        Assert.Equal("sesion_abierta", await LoginPaso(nuevo));
        Assert.Equal(HttpStatusCode.OK, await Sesion(nuevo));

        // El primer equipo es conocido, pero no pidió confianza.
        Assert.Equal("resolver_mfa", await LoginPaso(cliente));
        _reloj.Advance(TimeSpan.FromDays(30));
        Assert.Equal("resolver_mfa", await LoginPaso(nuevo));
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(nuevo, "mfa/verificar", new { codigo = Codigo(secreto) })).Estado);
        Assert.Equal(3, _cola.Dispositivos.Count);
    }

    [Fact]
    public async Task Cookie_de_dispositivo_no_sirve_para_otra_cuenta_ni_tras_renovar_la_credencial()
    {
        using var cliente = Navegador();
        var (secreto, _) = await Activar(cliente);
        Assert.Equal("resolver_mfa", await LoginPaso(cliente));
        await Enviar(cliente, "mfa/verificar", new { codigo = Codigo(secreto), confiarDispositivo = true });
        Assert.Equal("sesion_abierta", await LoginPaso(cliente));

        var otro = $"{Guid.NewGuid():N}@example.test";
        await Crear(otro, EstadoUsuario.Activo);
        Assert.Equal("resolver_mfa", (await Login(cliente, correo: otro)).Cuerpo.GetProperty("siguientePaso").GetString());

        await using var db = postgres.App();
        (await db.ConfiguracionesSeguridad.SingleAsync(c => c.UsuarioId == _usuario.Id, Ct)).RenovarCredencial();
        await db.SaveChangesAsync(Ct);
        Assert.Equal("resolver_mfa", await LoginPaso(cliente));
    }

    [Fact]
    public async Task Sesion_vence_a_los_quince_minutos_sin_uso()
    {
        using var cliente = Navegador();
        await Activar(cliente);
        for (var i = 0; i < 3; i++)
        {
            _reloj.Advance(TimeSpan.FromMinutes(13));
            Assert.Equal(HttpStatusCode.OK, await Sesion(cliente));
        }

        _reloj.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(HttpStatusCode.Unauthorized, await Sesion(cliente));
    }

    [Fact]
    public async Task Desafio_vence_y_no_sirve_para_otro_paso()
    {
        using var cliente = Navegador();
        var (secreto, _) = await Activar(cliente);
        using var otro = Navegador();
        Assert.Equal("resolver_mfa", await LoginPaso(otro));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(otro, "mfa/confirmar", new { codigo = Codigo(secreto) })).Estado);
        Assert.Equal("resolver_mfa", await LoginPaso(otro));
        _reloj.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(otro, "mfa/verificar", new { codigo = Codigo(secreto) })).Estado);
    }

    [Theory]
    [InlineData("Origin", "https://ajeno.example.test", HttpStatusCode.Forbidden)]
    [InlineData("Origin", "null", HttpStatusCode.Forbidden)]
    [InlineData("Sec-Fetch-Site", "cross-site", HttpStatusCode.Forbidden)]
    [InlineData("Sec-Fetch-Site", "same-site", HttpStatusCode.Forbidden)]
    [InlineData("Sec-Fetch-Site", "same-origin", HttpStatusCode.Forbidden)]
    [InlineData("Origin", "https://web.example.test", HttpStatusCode.NoContent)]
    [InlineData("Origin", "https://localhost", HttpStatusCode.NoContent)]
    public async Task Peticiones_de_otro_sitio_se_rechazan(string cabecera, string valor, HttpStatusCode esperado)
    {
        using var cliente = Navegador();
        cliente.DefaultRequestHeaders.Remove("Origin");
        cliente.DefaultRequestHeaders.Add(cabecera, valor);
        Assert.Equal(esperado, (await Enviar(cliente, "logout")).Estado);
    }

    [Fact]
    public async Task Avisos_se_procesan_con_la_cola_real()
    {
        await using var real = _raiz.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:FinGenius", postgres.ConexionApp)
            .UseSetting("ConnectionStrings:Trabajos", postgres.ConexionTrabajos));
        await using var db = postgres.App();
        var sesion = new Sesion(_usuario.Id, Guid.NewGuid().ToString("N"), "Windows", _reloj, "Edge");
        db.Add(sesion);
        await db.SaveChangesAsync(Ct);

        var buzon = new Buzon(_correo, postgres, _usuario.Id);
        var b = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        b.Configuration["Identidad:ClaveCodigos"] = Convert.ToBase64String(new byte[32]);
        b.Configuration["ConnectionStrings:Trabajos"] = postgres.ConexionTrabajos;
        b.Services.AddDbContext<FinGeniusDbContext>(o => FinGeniusDbContext.Configurar(o, postgres.ConexionApp));
        b.Services.AgregarRegistroWorker(b.Configuration);
        b.Services.AgregarAccesoWorker();
        b.Services.AddSingleton<IProveedorCorreo>(buzon);
        using var worker = b.Build();
        await worker.StartAsync(Ct);
        try
        {
            using var ambito = real.Services.CreateScope();
            var cola = ambito.ServiceProvider.GetRequiredService<IColaAcceso>();
            using (var sinCambio = worker.Services.CreateScope())
            {
                // Equivale a encolar el aviso y que el bloqueo no llegue a guardarse.
                await sinCambio.ServiceProvider.GetRequiredService<EnviarAvisosAcceso>().Bloqueo(_usuario.Id, Ct);
                Assert.Empty(buzon.Mensajes);
            }

            var cuenta = db.Usuarios.Where(u => u.Id == _usuario.Id);
            await cuenta.ExecuteUpdateAsync(s => s.SetProperty(u => u.BloqueadoEn, _reloj.GetUtcNow()), Ct);
            cola.Bloqueo(_usuario.Id);
            await buzon.Primero.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            Assert.Equal("Bloqueamos tu cuenta de FinGenius", Assert.Single(buzon.Mensajes).Asunto);
            await cuenta.ExecuteUpdateAsync(s => s.SetProperty(u => u.BloqueadoEn, (DateTimeOffset?)null), Ct);
            cola.Desbloqueo(_usuario.Id);
            cola.DispositivoNuevo(_usuario.Id, sesion.Id);
            await buzon.Completo.Task.WaitAsync(TimeSpan.FromSeconds(60), Ct);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        Assert.Contains(buzon.Mensajes, m => m.Texto.Contains("Edge en Windows, 2026-12-18 12:00 UTC", StringComparison.Ordinal));
    }

    private sealed class Cola : IColaAcceso, IColaRegistro
    {
        public ConcurrentQueue<Guid> Bloqueos { get; } = new();
        public ConcurrentQueue<(Guid, Guid)> Dispositivos { get; } = new();
        public ConcurrentQueue<(Guid, Guid)> Codigos { get; } = new();
        public void Bloqueo(Guid usuario) => Bloqueos.Enqueue(usuario);
        public void Desbloqueo(Guid usuario) { }
        public void DispositivoNuevo(Guid usuario, Guid sesion) => Dispositivos.Enqueue((usuario, sesion));
        public void Codigo(Guid usuario, Guid desafio) => Codigos.Enqueue((usuario, desafio));
        public void Aviso(Guid usuario) { }
    }

    private sealed class Buzon(string destinatario, PostgresFixture postgres, Guid usuario) : IProveedorCorreo
    {
        public ConcurrentQueue<MensajeCorreo> Mensajes { get; } = new();
        public TaskCompletionSource Primero { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Completo { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken)
        {
            if (mensaje.Destinatario == destinatario)
            {
                if (mensaje.Asunto == "Nuevo inicio de sesión en FinGenius")
                {
                    // Otro contexto debe poder actualizar la cuenta incluso durante el envío.
                    await using var db = postgres.App();
                    await db.Database.ExecuteSqlAsync($"SELECT id FROM usuario WHERE id = {usuario} FOR UPDATE NOWAIT", cancellationToken);
                }
                Mensajes.Enqueue(mensaje);
                Primero.TrySetResult();
                if (Mensajes.Count == 3)
                {
                    Completo.TrySetResult();
                }
            }
        }
    }
}
