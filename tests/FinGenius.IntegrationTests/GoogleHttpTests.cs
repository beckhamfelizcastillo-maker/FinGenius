using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FinGenius.Application;
using FinGenius.Domain;
using FinGenius.Infrastructure;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using OtpNet;
using Xunit;

namespace FinGenius.IntegrationTests;

/// <summary>Recorre el protocolo completo contra un proveedor simulado que firma tokens con su propia clave.</summary>
[Collection<ColeccionPostgres>]
[Trait("Categoria", "Docker")]
public sealed class GoogleHttpTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;
    private readonly Proveedor _google = new();
    private readonly FabricaApi _raiz = new();
    private readonly WebApplicationFactory<Program> _api;
    private readonly string _correo = $"{Guid.NewGuid():N}@example.test";
    private readonly string _sujeto = $"sujeto-{Guid.NewGuid():N}";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public GoogleHttpTests(PostgresFixture postgres)
    {
        _postgres = postgres;
        _api = _raiz.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:FinGenius", postgres.ConexionApp)
            .UseSetting("ConnectionStrings:Trabajos", postgres.ConexionTrabajos)
            .UseSetting("Identidad:OrigenWeb", "https://web.example.test")
            .UseSetting("Google:ClientId", Proveedor.Cliente)
            .UseSetting("Google:ClientSecret", "secreto-de-prueba")
            .ConfigureServices(s =>
            {
                s.AddSingleton<IColaAcceso, SinCola>();
                s.PostConfigure<OpenIdConnectOptions>("Google", o =>
                {
                    o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(_google.Configuracion);
                    o.Backchannel = new HttpClient(_google);
                });
            }));
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await _api.DisposeAsync();
        await _raiz.DisposeAsync();
        _google.Dispose();
    }

    private HttpClient Navegador()
    {
        var cliente = _api.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new("https://localhost"),
            AllowAutoRedirect = false
        });
        cliente.DefaultRequestHeaders.Add("Origin", "https://localhost");
        cliente.DefaultRequestHeaders.Add("Sec-Fetch-Site", "same-origin");
        return cliente;
    }

    private async Task<string> Entrar(HttpClient cliente, bool terminos = true, string? sujeto = null, string? correo = null, object? verificado = null)
    {
        using var inicio = await cliente.GetAsync("/api/identidad/google/iniciar" + (terminos ? "?aceptaTerminos=true&versionTerminos=v7" : ""), Ct);
        Assert.Equal(HttpStatusCode.Redirect, inicio.StatusCode);
        var consulta = QueryHelpers.ParseQuery(inicio.Headers.Location!.Query);
        Assert.Equal("https://web.example.test/api/identidad/google/callback", consulta["redirect_uri"]);
        Assert.Equal("S256", consulta["code_challenge_method"]);
        Assert.Equal("code", consulta["response_type"]);
        _google.Preparar(consulta["nonce"]!, consulta["code_challenge"]!, sujeto ?? _sujeto, correo ?? _correo, verificado ?? true);
        return await Volver(cliente, consulta["state"]!);
    }

    private static async Task<string> Volver(HttpClient cliente, string estado, string extra = "&code=codigo")
    {
        using var vuelta = await cliente.GetAsync($"/api/identidad/google/callback?state={Uri.EscapeDataString(estado)}{extra}", Ct);
        Assert.Equal(HttpStatusCode.Redirect, vuelta.StatusCode);
        var destino = vuelta.Headers.Location!;
        Assert.Equal("https://web.example.test/acceso/google", destino.GetLeftPart(UriPartial.Path));
        return QueryHelpers.ParseQuery(destino.Query)["resultado"]!;
    }

    private static async Task<(HttpStatusCode Estado, JsonElement Cuerpo)> Enviar(HttpClient cliente, string ruta, object cuerpo)
    {
        using var respuesta = await cliente.PostAsJsonAsync($"/api/identidad/{ruta}", cuerpo, Ct);
        var texto = await respuesta.Content.ReadAsStringAsync(Ct);
        return (respuesta.StatusCode, texto.Length == 0 ? default : JsonDocument.Parse(texto).RootElement);
    }

    private async Task<Usuario?> Leer()
    {
        await using var db = _postgres.App();
        return await db.Usuarios.SingleOrDefaultAsync(u => u.Correo == _correo, Ct);
    }

    private async Task Guardar(EstadoUsuario estado)
    {
        await using var db = _postgres.App();
        db.Add(new Usuario(_correo, "Otra persona", "hash-elegido-por-otro", null, "es", Tema.Claro, PlanUsuario.Gratuito, estado, "v1", TimeProvider.System));
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Alta_exige_terminos_y_segundo_factor_y_despues_entra_por_el_sujeto()
    {
        using var cliente = Navegador();
        Assert.Equal("terminos_requeridos", await Entrar(cliente, terminos: false));
        Assert.Null(await Leer());
        Assert.Equal("configurar_mfa", await Entrar(cliente));
        var usuario = (await Leer())!;
        Assert.Equal((EstadoUsuario.PendienteMfa, "v7", _sujeto, (string?)null),
            (usuario.Estado, usuario.TerminosVersion, usuario.SujetoGoogle, usuario.HashContrasena));
        Assert.NotNull(usuario.VerificadoEn);

        var (_, totp) = await Enviar(cliente, "mfa/configurar", new { });
        var codigo = new Totp(Base32Encoding.ToBytes(totp.GetProperty("secreto").GetString()!)).ComputeTotp();
        Assert.Equal(HttpStatusCode.OK, (await Enviar(cliente, "mfa/confirmar", new { codigo })).Estado);
        using var sesion = await cliente.GetAsync("/api/identidad/sesion", Ct);
        Assert.Equal(HttpStatusCode.OK, sesion.StatusCode);

        // En otro equipo, con el correo de Google cambiado y sin volver a aceptar los términos.
        using var otro = Navegador();
        Assert.Equal("resolver_mfa", await Entrar(otro, terminos: false, correo: "cambiado@example.test"));
    }

    [Theory]
    [InlineData(EstadoUsuario.Activo)]
    [InlineData(EstadoUsuario.PendienteMfa)]
    [InlineData(EstadoUsuario.Desactivado)]
    public async Task Cuenta_local_verificada_no_se_une(EstadoUsuario estado)
    {
        await Guardar(estado);
        using var cliente = Navegador();
        Assert.Equal("cuenta_existente", await Entrar(cliente));
        var usuario = (await Leer())!;
        Assert.Null(usuario.SujetoGoogle);
        Assert.Equal("hash-elegido-por-otro", usuario.HashContrasena);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(cliente, "mfa/configurar", new { })).Estado);
    }

    [Fact]
    public async Task Registro_ajeno_sin_verificar_pasa_al_dueno_y_descarta_la_contrasena()
    {
        await Guardar(EstadoUsuario.PendienteCorreo);
        using var cliente = Navegador();
        Assert.Equal("terminos_requeridos", await Entrar(cliente, terminos: false));
        Assert.Equal("configurar_mfa", await Entrar(cliente));
        var usuario = (await Leer())!;
        Assert.Equal((_sujeto, (string?)null, "Persona de prueba"), (usuario.SujetoGoogle, usuario.HashContrasena, usuario.Nombre));
    }

    [Theory]
    [InlineData(false)]
    [InlineData("false")]
    public async Task Correo_sin_verificar_por_google_se_rechaza(object verificado)
    {
        using var cliente = Navegador();
        Assert.Equal("correo_no_verificado", await Entrar(cliente, verificado: verificado));
        Assert.Null(await Leer());
    }

    [Fact]
    public async Task Correo_de_otro_proveedor_no_crea_ni_toma_una_cuenta()
    {
        await Guardar(EstadoUsuario.PendienteCorreo);
        using var cliente = Navegador();
        _google.Organizacion = null;
        Assert.Equal("correo_no_verificado", await Entrar(cliente));
        Assert.Null((await Leer())!.SujetoGoogle);
        var gmail = $"{Guid.NewGuid():N}@gmail.com";
        Assert.Equal("configurar_mfa", await Entrar(cliente, correo: gmail));
    }

    [Theory]
    [InlineData("cross-site")]
    [InlineData("same-site")]
    [InlineData(null)]
    public async Task Enlace_de_otro_sitio_no_acepta_los_terminos(string? sitio)
    {
        using var cliente = Navegador();
        cliente.DefaultRequestHeaders.Remove("Sec-Fetch-Site");
        if (sitio is not null)
        {
            cliente.DefaultRequestHeaders.Add("Sec-Fetch-Site", sitio);
        }

        Assert.Equal("terminos_requeridos", await Entrar(cliente));
        Assert.Null(await Leer());
    }

    [Fact]
    public async Task Fallo_interno_vuelve_a_la_web_sin_abrir_nada()
    {
        using var cliente = Navegador();
        // No cabe en la columna: falla después de que Google validó a la persona.
        Assert.Equal("error", await Entrar(cliente, sujeto: new string('9', 256)));
        Assert.Null(await Leer());
    }

    [Fact]
    public async Task Altas_simultaneas_de_la_misma_persona_crean_una_sola_cuenta()
    {
        async Task<ResultadoGoogle> Alta()
        {
            await using var ambito = _api.Services.CreateAsyncScope();
            return await ambito.ServiceProvider.GetRequiredService<EntrarConGoogle>()
                .Ejecutar(new(_sujeto, _correo, true, "Persona", "example.test"), "v7", null, new("Equipo", null, null), Ct);
        }

        var resultados = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Alta()));
        Assert.All(resultados, r => Assert.Equal((EstadoGoogle.Continuar, PasoAcceso.ConfigurarMfa), (r.Estado, r.Acceso!.Paso)));
        await using var db = _postgres.App();
        Assert.Equal(1, await db.Usuarios.CountAsync(u => u.SujetoGoogle == _sujeto, Ct));
    }

    [Fact]
    public async Task Cuenta_bloqueada_no_entra_con_google()
    {
        using var cliente = Navegador();
        Assert.Equal("configurar_mfa", await Entrar(cliente));
        await using (var db = _postgres.App())
        {
            await db.Usuarios.Where(u => u.Correo == _correo).ExecuteUpdateAsync(s => s.SetProperty(u => u.BloqueadoEn, DateTimeOffset.UtcNow), Ct);
        }

        Assert.Equal("bloqueado", await Entrar(cliente));
    }

    [Fact]
    public async Task Respuesta_de_otro_navegador_repetida_o_cancelada_no_abre_nada()
    {
        using var cliente = Navegador();
        using var inicio = await cliente.GetAsync("/api/identidad/google/iniciar?aceptaTerminos=true&versionTerminos=v7", Ct);
        var consulta = QueryHelpers.ParseQuery(inicio.Headers.Location!.Query);
        _google.Preparar(consulta["nonce"]!, consulta["code_challenge"]!, _sujeto, _correo, true);
        using var victima = Navegador();
        Assert.Equal("cancelado", await Volver(victima, consulta["state"]!));
        Assert.Equal("cancelado", await Volver(cliente, "inventado"));
        Assert.Null(await Leer());
        Assert.Equal("configurar_mfa", await Volver(cliente, consulta["state"]!));
        Assert.Equal("cancelado", await Volver(cliente, consulta["state"]!));
    }

    [Fact]
    public async Task Firma_emisor_audiencia_o_nonce_ajenos_se_rechazan()
    {
        using var cliente = Navegador();
        _google.FirmaAjena = true;
        Assert.Equal("cancelado", await Entrar(cliente));
        _google.FirmaAjena = false;
        _google.Emisor = "https://otro.example.test";
        Assert.Equal("cancelado", await Entrar(cliente));
        _google.Emisor = Proveedor.EmisorReal;
        _google.Audiencia = "otro-cliente";
        Assert.Equal("cancelado", await Entrar(cliente));
        _google.Audiencia = Proveedor.Cliente;
        _google.NonceFijo = "otro";
        Assert.Equal("cancelado", await Entrar(cliente));
        Assert.Null(await Leer());
    }

    private sealed class SinCola : IColaAcceso
    {
        public void Bloqueo(Guid usuario) { }
        public void Desbloqueo(Guid usuario) { }
        public void DispositivoNuevo(Guid usuario, Guid sesion) { }
    }

    private sealed class Proveedor : HttpMessageHandler
    {
        public const string Cliente = "cliente-de-prueba";
        public const string EmisorReal = "https://accounts.google.com";
        private readonly RSA _clave = RSA.Create(2048);
        private readonly RSA _ajena = RSA.Create(2048);
        private Dictionary<string, object> _datos = [];
        private string _reto = "";

        public bool FirmaAjena { get; set; }
        public string? NonceFijo { get; set; }
        public string Emisor { get; set; } = EmisorReal;
        public string Audiencia { get; set; } = Cliente;
        public string? Organizacion { get; set; } = "example.test";

        public OpenIdConnectConfiguration Configuracion
        {
            get
            {
                var configuracion = new OpenIdConnectConfiguration
                {
                    Issuer = EmisorReal,
                    AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth",
                    TokenEndpoint = "https://oauth2.googleapis.com/token"
                };
                configuracion.SigningKeys.Add(new RsaSecurityKey(_clave.ExportParameters(false)) { KeyId = "prueba" });
                return configuracion;
            }
        }

        public void Preparar(string nonce, string reto, string sujeto, string correo, object verificado)
        {
            _reto = reto;
            _datos = new()
            {
                ["sub"] = sujeto,
                ["email"] = correo,
                ["email_verified"] = verificado,
                ["name"] = "Persona de prueba",
                ["nonce"] = NonceFijo ?? nonce
            };
            if (Organizacion is not null)
            {
                _datos["hd"] = Organizacion;
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage peticion, CancellationToken ct)
        {
            Assert.Equal("https://oauth2.googleapis.com/token", peticion.RequestUri!.ToString());
            var formulario = QueryHelpers.ParseQuery(await peticion.Content!.ReadAsStringAsync(ct));
            var verificador = System.Text.Encoding.ASCII.GetBytes(formulario["code_verifier"].ToString());
            Assert.Equal(_reto, Base64UrlEncoder.Encode(SHA256.HashData(verificador)));
            var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = Emisor,
                Audience = Audiencia,
                Claims = _datos,
                Expires = DateTime.UtcNow.AddMinutes(5),
                SigningCredentials = new(new RsaSecurityKey(FirmaAjena ? _ajena : _clave) { KeyId = "prueba" }, SecurityAlgorithms.RsaSha256)
            });
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { id_token = token, access_token = "a", token_type = "Bearer", expires_in = 300 }) };
        }

        protected override void Dispose(bool disposing)
        {
            _clave.Dispose();
            _ajena.Dispose();
            base.Dispose(disposing);
        }
    }
}
