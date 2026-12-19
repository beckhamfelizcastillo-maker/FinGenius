namespace FinGenius.Domain;

public sealed class TokenAcceso
{
    private TokenAcceso() { }

    public TokenAcceso(Guid usuarioId, TipoToken tipo, string tokenHash, DateTimeOffset venceEn,
        TimeProvider reloj, string? ipSolicitud = null, Guid? id = null)
    {
        Id = Validacion.Identificador(id ?? Guid.NewGuid());
        UsuarioId = Validacion.Identificador(usuarioId);
        Tipo = Validacion.Catalogo(tipo);
        TokenHash = Validacion.Texto(tokenHash, 128);
        IpSolicitud = Validacion.Opcional(ipSolicitud, 45);
        CreadoEn = reloj.GetUtcNow();
        VenceEn = venceEn.ToUniversalTime();
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(VenceEn, CreadoEn);
    }

    public bool Vigente(TimeProvider reloj) => UsadoEn is null && reloj.GetUtcNow() < VenceEn;

    public void Invalidar(TimeProvider reloj) => UsadoEn ??= reloj.GetUtcNow();

    public bool ActualizarCodigo(string hash, TimeProvider reloj)
    {
        var ahora = reloj.GetUtcNow();
        if (Tipo != TipoToken.VerificarCorreo || UsadoEn.HasValue || ahora >= VenceEn)
            return false;
        TokenHash = Validacion.Texto(hash, 128);
        VenceEn = ahora.AddMinutes(10);
        return true;
    }

    public void FijarSecreto(string hash, TimeProvider reloj)
    {
        if (Tipo != TipoToken.Recuperacion || !Vigente(reloj))
            throw new InvalidOperationException("Se requiere un token de recuperación vigente.");
        TokenHash = Validacion.Texto(hash, 128);
    }

    public bool ConsumirCodigo(TimeProvider reloj)
    {
        var ahora = reloj.GetUtcNow();
        if (Tipo != TipoToken.VerificarCorreo || UsadoEn.HasValue || ahora >= VenceEn)
            return false;
        UsadoEn = ahora;
        return true;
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
