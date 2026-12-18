namespace FinGenius.Domain;

public sealed class ConfiguracionSeguridad
{
    private ConfiguracionSeguridad() { }

    public ConfiguracionSeguridad(Guid usuarioId, MetodoMfa metodoMfa, int versionCredencial,
        byte[]? secretoMfaCifrado = null, byte[]? respaldoCifrado = null)
    {
        Id = Guid.NewGuid();
        UsuarioId = Validacion.Identificador(usuarioId);
        MetodoMfa = Validacion.Catalogo(metodoMfa);
        ArgumentOutOfRangeException.ThrowIfNegative(versionCredencial);
        VersionCredencial = versionCredencial;
        SecretoMfaCifrado = secretoMfaCifrado?.ToArray();
        RespaldoCifrado = respaldoCifrado?.ToArray();
    }

    public Guid Id { get; private set; }
    public Guid UsuarioId { get; private set; }
    public MetodoMfa MetodoMfa { get; private set; }
    public byte[]? SecretoMfaCifrado { get; private set; }
    public byte[]? RespaldoCifrado { get; private set; }
    public DateTimeOffset? VerificadoEn { get; private set; }
    public int VersionCredencial { get; private set; }
}
