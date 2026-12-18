using FinGenius.Domain;
using Xunit;

namespace FinGenius.UnitTests;

public sealed class IdentidadTests
{
    private sealed class RelojFijo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch;
    }

    private static readonly TimeProvider Reloj = new RelojFijo();
    private static readonly Guid IdUsuario = Guid.NewGuid();

    private static Usuario UsuarioDePrueba(string correo = "persona@example.test", string nombre = "Persona",
        string? hash = "hash", string? sujeto = null, Tema tema = Tema.Sistema, PlanUsuario plan = PlanUsuario.Gratuito,
        EstadoUsuario estado = EstadoUsuario.PendienteCorreo) =>
        new(correo, nombre, hash, sujeto, "es", tema, plan, estado, "v1", Reloj);

    [Theory]
    [InlineData("Persona@example.test")]
    [InlineData(" persona@example.test")]
    [InlineData("persona@example.test ")]
    [InlineData(" ")]
    public void Usuario_exige_correo_normalizado(string correo) =>
        Assert.Throws<ArgumentException>(() => UsuarioDePrueba(correo));

    [Fact]
    public void Usuario_exige_una_credencial_y_respeta_longitudes()
    {
        Assert.Throws<ArgumentException>(() => UsuarioDePrueba(hash: null));
        Assert.Throws<ArgumentException>(() => UsuarioDePrueba(hash: " "));
        Assert.Throws<ArgumentException>(() => UsuarioDePrueba(hash: null, sujeto: ""));
        var etiqueta = new string('a', 63);
        var correo = $"{new string('a', 64)}@{etiqueta}.{etiqueta}.{new string('b', 61)}";
        string nombre = new string('a', 119) + "𠮷";
        string sujeto = new('s', 255);
        var usuario = UsuarioDePrueba(correo, nombre, null, sujeto);
        Assert.Null(usuario.HashContrasena);
        Assert.Equal(sujeto, usuario.SujetoGoogle);
        Assert.Equal(Reloj.GetUtcNow(), usuario.RegistradoEn);
        Assert.Equal(usuario.RegistradoEn, usuario.AceptoTerminosEn);
        Assert.Throws<ArgumentOutOfRangeException>(() => UsuarioDePrueba(correo + "a"));
        Assert.Throws<ArgumentOutOfRangeException>(() => UsuarioDePrueba(nombre: nombre + "a"));
        Assert.Throws<ArgumentOutOfRangeException>(() => UsuarioDePrueba(sujeto: sujeto + "s"));
    }

    [Fact]
    public void Constructores_rechazan_valores_fuera_de_catalogo()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => UsuarioDePrueba(tema: (Tema)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => UsuarioDePrueba(plan: (PlanUsuario)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => UsuarioDePrueba(estado: (EstadoUsuario)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConfiguracionSeguridad(IdUsuario, (MetodoMfa)99, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TokenAcceso(IdUsuario, (TipoToken)99, "hash", Reloj.GetUtcNow().AddMinutes(1), Reloj));
    }

    [Fact]
    public void Referencias_rechazan_el_identificador_vacio()
    {
        Assert.Throws<ArgumentException>(() => new Sesion(Guid.Empty, "hash", "equipo", Reloj));
        Assert.Throws<ArgumentException>(() => new ConfiguracionSeguridad(Guid.Empty, MetodoMfa.Totp, 0));
        Assert.Throws<ArgumentException>(() =>
            new TokenAcceso(Guid.Empty, TipoToken.MfaLogin, "hash", Reloj.GetUtcNow().AddMinutes(1), Reloj));
        Assert.Throws<ArgumentException>(() => new Auditoria("alta", "usuario", Reloj, administradorId: Guid.Empty));
        Assert.Throws<ArgumentException>(() => new Auditoria("alta", "usuario", Reloj, actorUsuarioId: Guid.Empty));
        Assert.Throws<ArgumentException>(() => new Auditoria("alta", "usuario", Reloj, usuarioAfectadoId: Guid.Empty));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Token_exige_vencimiento_posterior_a_la_creacion(int segundos) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TokenAcceso(IdUsuario, TipoToken.MfaLogin, "hash", Reloj.GetUtcNow().AddSeconds(segundos), Reloj));

    [Fact]
    public void Sesion_token_y_auditoria_usan_el_reloj_y_fechas_utc()
    {
        var futuro = Reloj.GetUtcNow().AddSeconds(1).ToOffset(TimeSpan.FromHours(-4));
        var sesion = new Sesion(IdUsuario, "hash", "equipo", Reloj, confiableHasta: futuro);
        var token = new TokenAcceso(IdUsuario, TipoToken.MfaLogin, "hash", futuro, Reloj);
        var auditoria = new Auditoria("alta", "usuario", Reloj);
        Assert.Equal(Reloj.GetUtcNow(), sesion.Inicio);
        Assert.Equal(sesion.Inicio, sesion.UltimaActividad);
        Assert.True(futuro.ToUniversalTime().EqualsExact(sesion.ConfiableHasta!.Value));
        Assert.Equal(Reloj.GetUtcNow(), token.CreadoEn);
        Assert.True(futuro.ToUniversalTime().EqualsExact(token.VenceEn));
        Assert.Equal(Reloj.GetUtcNow(), auditoria.Fecha);
    }

    [Fact]
    public void Configuracion_exige_version_no_negativa_y_copia_los_datos_recibidos()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConfiguracionSeguridad(IdUsuario, MetodoMfa.Totp, -1));
        byte[] secreto = [1];
        byte[] respaldo = [2];
        var configuracion = new ConfiguracionSeguridad(IdUsuario, MetodoMfa.Totp, 0, secreto, respaldo);
        secreto[0] = 3;
        respaldo[0] = 4;
        Assert.Equal(new byte[] { 1 }, configuracion.SecretoMfaCifrado);
        Assert.Equal(new byte[] { 2 }, configuracion.RespaldoCifrado);
    }
}
