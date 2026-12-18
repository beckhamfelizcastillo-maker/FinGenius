namespace FinGenius.Domain;

public sealed class TokenAcceso
{
    private TokenAcceso() { }

    public TokenAcceso(Guid usuarioId, TipoToken tipo, string tokenHash, DateTimeOffset venceEn,
        TimeProvider reloj, string? ipSolicitud = null)
    {
        Id = Guid.NewGuid();
        UsuarioId = Validacion.Identificador(usuarioId);
        Tipo = Validacion.Catalogo(tipo);
        TokenHash = Validacion.Texto(tokenHash, 128);
        IpSolicitud = Validacion.Opcional(ipSolicitud, 45);
        CreadoEn = reloj.GetUtcNow();
        VenceEn = venceEn.ToUniversalTime();
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(VenceEn, CreadoEn);
    }

    public Guid Id { get; private set; }
    public Guid UsuarioId { get; private set; }
    public TipoToken Tipo { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTimeOffset CreadoEn { get; private set; }
    public DateTimeOffset VenceEn { get; private set; }
    public DateTimeOffset? UsadoEn { get; private set; }
    public string? IpSolicitud { get; private set; }
}
