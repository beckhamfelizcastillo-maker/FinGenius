namespace FinGenius.Domain;

public sealed class Sesion
{
    private Sesion() { }

    public Sesion(Guid usuarioId, string tokenHash, string dispositivo, TimeProvider reloj,
        string? navegador = null, string? ubicacion = null, DateTimeOffset? confiableHasta = null)
    {
        Id = Guid.NewGuid();
        UsuarioId = Validacion.Identificador(usuarioId);
        TokenHash = Validacion.Texto(tokenHash, 128);
        Dispositivo = Validacion.Texto(dispositivo, 120);
        Navegador = Validacion.Opcional(navegador, 80);
        Ubicacion = Validacion.Opcional(ubicacion, 160);
        Inicio = reloj.GetUtcNow();
        UltimaActividad = Inicio;
        ConfiableHasta = confiableHasta?.ToUniversalTime();
    }

    public Guid Id { get; private set; }
    public Guid UsuarioId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public string Dispositivo { get; private set; } = null!;
    public string? Navegador { get; private set; }
    public string? Ubicacion { get; private set; }
    public DateTimeOffset Inicio { get; private set; }
    public DateTimeOffset UltimaActividad { get; private set; }
    public DateTimeOffset? ConfiableHasta { get; private set; }
    public DateTimeOffset? RevocadaEn { get; private set; }
}
