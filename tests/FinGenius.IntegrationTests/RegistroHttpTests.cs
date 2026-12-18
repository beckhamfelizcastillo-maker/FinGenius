using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using FinGenius.Application;
using FinGenius.Domain;
using FinGenius.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Json;
using Xunit;

namespace FinGenius.IntegrationTests;

[Collection<ColeccionPostgres>]
[Trait("Categoria", "Docker")]
public sealed class RegistroHttpTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly FakeTimeProvider _reloj = new();
    private readonly Buzon _buzon = new();
    private readonly CapturaLogs _logs = new();
    private readonly string _correo = $"{Guid.NewGuid():N}@example.test";
    private readonly string _contrasena = $"A!9{Guid.NewGuid():N}";
    private readonly WebApplicationFactory<Program> _raiz = new();
    private WebApplicationFactory<Program> _api = null!;
    private HttpClient _http = null!;
    private IHost _worker = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _buzon.Destinatarios.Add(_correo);
        var clave = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        _api = _raiz.WithWebHostBuilder(b => b.UseSetting("Identidad:ClaveCodigos", clave)
            .UseSetting("ConnectionStrings:FinGenius", postgres.ConexionApp)
            .UseSetting("ConnectionStrings:Trabajos", postgres.ConexionTrabajos)
            .ConfigureServices(s =>
            {
                s.AddSingleton<TimeProvider>(_reloj);
                s.AddSingleton<ILogEventSink>(_logs);
            }));
        _http = _api.CreateClient();
        _http.DefaultRequestHeaders.Add("Origin", _http.BaseAddress!.GetLeftPart(UriPartial.Authority));

        var b = Host.CreateApplicationBuilder();
        b.Configuration["Identidad:ClaveCodigos"] = clave;
        b.Configuration["ConnectionStrings:Trabajos"] = postgres.ConexionTrabajos;
        b.Services.AddSerilog((_, log) => log.WriteTo.Sink(_logs), preserveStaticLogger: true);
        b.Services.AddDbContext<FinGeniusDbContext>(o => FinGeniusDbContext.Configurar(o, postgres.ConexionApp));
        b.Services.AgregarRegistroWorker(b.Configuration);
        b.Services.AddSingleton<TimeProvider>(_reloj);
        b.Services.AddSingleton<IProveedorCorreo>(_buzon);
        _worker = b.Build();
        await _worker.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _worker.StopAsync(CancellationToken.None);
        _worker.Dispose();
        _http.Dispose();
        await _api.DisposeAsync();
        await _raiz.DisposeAsync();
    }

    private Task<HttpResponseMessage> Registrar(string nombre = "<Ana>", string? correo = null, string? clave = null, string version = "v1") =>
        _http.PostAsJsonAsync("/api/identidad/registro", new
        {
            nombre,
            correo = correo ?? _correo,
            contrasena = clave ?? _contrasena,
            confirmacion = clave ?? _contrasena,
            aceptaTerminos = true,
            versionTerminos = version
        }, Ct);

    private Task<HttpResponseMessage> Reenviar(Guid? anterior, string? correo = null) =>
        _http.PostAsJsonAsync("/api/identidad/correo/reenviar", new { correo = correo ?? _correo, desafioId = anterior }, Ct);

    private async Task<HttpStatusCode> Verificar(Guid id, string codigo)
    {
        using var respuesta = await _http.PostAsJsonAsync("/api/identidad/correo/verificar", new { desafioId = id, codigo }, Ct);
        return respuesta.StatusCode;
    }

    private static async Task<Guid> Desafio(Task<HttpResponseMessage> peticion)
    {
        using var respuesta = await peticion;
        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var propiedad = Assert.Single(json.EnumerateObject());
        Assert.Equal("desafioId", propiedad.Name);
        var id = propiedad.Value.GetGuid();
        Assert.NotEqual(Guid.Empty, id);
        return id;
    }

    private async Task<MensajeCorreo> Recibir()
    {
        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        plazo.CancelAfter(TimeSpan.FromSeconds(60));
        while (true)
        {
            var mensaje = await _buzon.Mensajes.Reader.ReadAsync(plazo.Token);
            if (mensaje.Destinatario == _correo)
                return mensaje;
        }
    }

    private async Task<string> Codigo()
    {
        var mensaje = await Recibir();
        var coincidencia = Regex.Match(mensaje.Texto, @"\b[0-9]{6}\b");
        Assert.True(coincidencia.Success);
        Assert.Contains(coincidencia.Value, mensaje.Html);
        return coincidencia.Value;
    }

    private async Task Repetir(Guid usuario, Guid desafio)
    {
        using var scope = _worker.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<TrabajosRegistro>().EnviarCodigo(usuario, desafio);
    }

    [Fact]
    public async Task Registro_reintento_y_verificaciones_concurrentes_preservan_un_solo_exito()
    {
        var id = await Desafio(Registrar(correo: $" {_correo.ToUpperInvariant()} "));
        var primero = await Codigo();
        await using var db = postgres.Migrador();
        var usuario = await db.Usuarios.AsNoTracking().SingleAsync(u => u.Correo == _correo, Ct);
        _reloj.Advance(TimeSpan.FromMinutes(4));
        await Repetir(usuario.Id, id);
        var nuevo = await Codigo();
        _reloj.Advance(TimeSpan.FromMinutes(7));
        Assert.NotEqual(primero, nuevo);
        Assert.Equal(HttpStatusCode.BadRequest, await Verificar(id, primero));
        var resultados = await Task.WhenAll(Verificar(id, nuevo), Verificar(id, nuevo));
        Assert.Equal(1, resultados.Count(r => r == HttpStatusCode.NoContent));
        Assert.Equal(1, resultados.Count(r => r == HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.BadRequest, await Verificar(id, nuevo));
        await Repetir(usuario.Id, id);
        Assert.False(_buzon.Mensajes.Reader.TryRead(out _));
        var verificado = await db.Usuarios.SingleAsync(u => u.Id == usuario.Id, Ct);
        Assert.Equal(EstadoUsuario.PendienteMfa, verificado.Estado);
        Assert.Equal(_reloj.GetUtcNow(), verificado.VerificadoEn);
        Assert.Single(await db.Auditorias.Where(a => a.UsuarioAfectadoId == usuario.Id && a.Accion == "verificar_correo").ToListAsync(Ct));
        Assert.False(await db.Sesiones.AnyAsync(s => s.UsuarioId == usuario.Id, Ct));
        Assert.True(new HashContrasena().Verificar(_contrasena, verificado.HashContrasena!));
        var token = await db.TokensAcceso.SingleAsync(t => t.Id == id, Ct);
        var hmac = _api.Services.GetRequiredService<ICodigosCorreo>();
        Assert.Equal(hmac.Calcular(usuario.Id, id, nuevo), token.TokenHash);
        var filas = await db.Database.SqlQuery<string>($"""
            SELECT row_to_json(u)::text AS "Value" FROM usuario u WHERE id = {usuario.Id}
            UNION ALL SELECT row_to_json(t)::text FROM token_acceso t WHERE usuario_id = {usuario.Id}
            UNION ALL SELECT row_to_json(a)::text FROM auditoria a WHERE usuario_afectado_id = {usuario.Id}
            """).ToListAsync(Ct);
        foreach (var fila in filas)
        {
            Assert.DoesNotContain(_contrasena, fila);
            Assert.DoesNotMatch($@"(?<![a-fA-F0-9])({primero}|{nuevo})(?![a-fA-F0-9])", fila);
        }

        // El envío SMTP precede al registro del estado Succeeded. Leer los argumentos persistidos por id de desafío.
        await using var conexion = new Npgsql.NpgsqlConnection(postgres.ConexionTrabajos);
        await conexion.OpenAsync(Ct);
        await using var consulta = new Npgsql.NpgsqlCommand(
            "SELECT arguments::text FROM hangfire.job WHERE arguments::text LIKE @patron", conexion);
        consulta.Parameters.AddWithValue("patron", "%" + id + "%");
        var argumentos = Assert.IsType<string>(await consulta.ExecuteScalarAsync(Ct));
        var identificadores = JsonSerializer.Deserialize<string[]>(argumentos)!.Select(a => Guid.Parse(a.Trim('"'))).ToArray();
        Assert.Equal(new[] { usuario.Id, id }, identificadores);
        Assert.NotEmpty(_logs.Lineas);
        foreach (var linea in _logs.Lineas)
        {
            Assert.DoesNotContain(_contrasena, linea);
            Assert.DoesNotMatch($@"(?<![a-fA-F0-9])({primero}|{nuevo})(?![a-fA-F0-9])", linea);
        }
    }

    [Fact]
    public async Task Registro_y_reenvio_reemplazan_el_desafio_del_navegador()
    {
        var id = await Desafio(Registrar());
        var primero = await Codigo();
        var segundoId = await Desafio(Registrar("Luisa", clave: _contrasena + "x", version: "v2"));
        var segundo = await Codigo();
        Assert.Equal(HttpStatusCode.BadRequest, await Verificar(id, primero));
        var opaco = await Desafio(Reenviar(null));
        Assert.Equal(HttpStatusCode.BadRequest, await Verificar(opaco, segundo));
        var terceroId = await Desafio(Reenviar(segundoId));
        var tercero = await Codigo();
        Assert.Equal(HttpStatusCode.BadRequest, await Verificar(segundoId, segundo));
        await using var db = postgres.App();
        var usuario = await db.Usuarios.SingleAsync(u => u.Correo == _correo, Ct);
        Assert.Equal(("Luisa", "v2"), (usuario.Nombre, usuario.TerminosVersion));
        Assert.True(new HashContrasena().Verificar(_contrasena + "x", usuario.HashContrasena!));
        await Repetir(usuario.Id, id);
        Assert.False(_buzon.Mensajes.Reader.TryRead(out _));
        Assert.Equal(HttpStatusCode.NoContent, await Verificar(terceroId, tercero));
    }

    [Fact]
    public async Task Codigo_de_un_registro_no_verifica_otro_desafio_vigente()
    {
        var id = await Desafio(Registrar());
        var codigo = await Codigo();
        var otroCorreo = $"{Guid.NewGuid():N}@example.test";
        _buzon.Destinatarios.Add(otroCorreo);
        var otro = await Desafio(Registrar(correo: otroCorreo));
        var mensaje = await _buzon.Mensajes.Reader.ReadAsync(Ct).AsTask().WaitAsync(TimeSpan.FromSeconds(60), Ct);
        Assert.Equal(otroCorreo, mensaje.Destinatario);
        // Los seis dígitos pueden coincidir por azar entre dos usuarios.
        await using var db = postgres.App();
        var usuario = await db.Usuarios.SingleAsync(u => u.Correo == otroCorreo, Ct);
        while (mensaje.Texto.Contains(codigo, StringComparison.Ordinal))
        {
            await Repetir(usuario.Id, otro);
            mensaje = await _buzon.Mensajes.Reader.ReadAsync(Ct);
        }
        Assert.Equal(HttpStatusCode.BadRequest, await Verificar(otro, codigo));
        Assert.Equal(HttpStatusCode.NoContent, await Verificar(id, codigo));
    }

    [Fact]
    public async Task Sin_aceptar_terminos_no_crea_usuario()
    {
        using var respuesta = await _http.PostAsJsonAsync("/api/identidad/registro", new
        {
            nombre = "Ana",
            correo = _correo,
            contrasena = _contrasena,
            confirmacion = _contrasena,
            aceptaTerminos = false,
            versionTerminos = "v1"
        }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        await using var db = postgres.App();
        Assert.False(await db.Usuarios.AnyAsync(u => u.Correo == _correo, Ct));
    }

    [Fact]
    public async Task Dos_registros_simultaneos_devuelven_202_y_dejan_un_desafio()
    {
        var ids = await Task.WhenAll(Desafio(Registrar()), Desafio(Registrar()));
        Assert.NotEqual(ids[0], ids[1]);
        await using var db = postgres.App();
        var usuario = await db.Usuarios.SingleAsync(u => u.Correo == _correo, Ct);
        Assert.Single(await db.TokensAcceso.Where(t => t.UsuarioId == usuario.Id && t.UsadoEn == null).ToListAsync(Ct));
    }

    [Fact]
    public async Task Vencimiento_y_quinto_fallo_impiden_verificar_y_reintentar_envio()
    {
        var id = await Desafio(Registrar());
        var codigo = await Codigo();
        _reloj.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(HttpStatusCode.BadRequest, await Verificar(id, codigo));
        await using var db = postgres.App();
        var usuario = await db.Usuarios.SingleAsync(u => u.Correo == _correo, Ct);
        await Repetir(usuario.Id, id);
        Assert.False(_buzon.Mensajes.Reader.TryRead(out _));
        var siguiente = await Desafio(Reenviar(id));
        var valido = await Codigo();
        var erroneo = valido == "000000" ? "000001" : "000000";
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, await Verificar(siguiente, erroneo));
            Assert.Equal(i < 4, await db.TokensAcceso.AnyAsync(t => t.Id == siguiente && t.UsadoEn == null, Ct));
        }
        Assert.Equal(HttpStatusCode.BadRequest, await Verificar(siguiente, valido));
        Assert.Equal(5, await db.TokensAcceso.CountAsync(t => t.UsuarioId == usuario.Id && t.Tipo == TipoToken.CorreoFallo, Ct));
    }

    [Theory]
    [InlineData(EstadoUsuario.Activo)]
    [InlineData(EstadoUsuario.PendienteMfa)]
    public async Task Cuenta_verificada_recibe_aviso_con_nombre_escapado_y_conserva_sus_datos(EstadoUsuario estado)
    {
        await using var db = postgres.App();
        var usuario = new Usuario(_correo, "<Ana>", "hash-anterior", null, "es", Tema.Claro, PlanUsuario.Gratuito,
            estado, "original", _reloj);
        db.Add(usuario);
        await db.SaveChangesAsync(Ct);
        var antes = JsonSerializer.Serialize(usuario);
        db.ChangeTracker.Clear();
        await Desafio(Registrar("Otro"));
        var aviso = await Recibir();
        Assert.Contains("&lt;Ana&gt;", aviso.Html);
        Assert.Contains("<Ana>", aviso.Texto);
        Assert.Contains("Ya tienes una cuenta", aviso.Texto);
        await Desafio(Reenviar(null));
        Assert.Equal(aviso.Texto, (await Recibir()).Texto);
        Assert.Equal(antes, JsonSerializer.Serialize(await db.Usuarios.SingleAsync(u => u.Id == usuario.Id, Ct)));
        Assert.False(await db.TokensAcceso.AnyAsync(t => t.UsuarioId == usuario.Id, Ct));
    }

    private sealed class CapturaLogs : ILogEventSink
    {
        public ConcurrentQueue<string> Lineas { get; } = new();
        public void Emit(LogEvent evento)
        {
            using var texto = new StringWriter();
            new JsonFormatter(renderMessage: true).Format(evento, texto);
            Lineas.Enqueue(texto.ToString());
        }
    }

    private sealed class Buzon : IProveedorCorreo
    {
        public Channel<MensajeCorreo> Mensajes { get; } = Channel.CreateUnbounded<MensajeCorreo>();
        public ConcurrentBag<string> Destinatarios { get; } = [];
        public Task EnviarAsync(MensajeCorreo mensaje, CancellationToken ct) => Destinatarios.Contains(mensaje.Destinatario)
            ? Mensajes.Writer.WriteAsync(mensaje, ct).AsTask() : Task.CompletedTask;
    }
}
