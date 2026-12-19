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

    /// <summary>Solo antes de verificar: después, cambiar el segundo factor exigiría volver a acreditarse.</summary>
    public void PrepararTotp(byte[] secretoCifrado)
    {
        if (VerificadoEn is not null)
        {
            throw new InvalidOperationException("El segundo factor ya está verificado.");
        }

        MetodoMfa = MetodoMfa.Totp;
        SecretoMfaCifrado = secretoCifrado.ToArray();
    }

    public void Verificar(byte[] respaldoCifrado, TimeProvider reloj)
    {
        if (VerificadoEn is not null || SecretoMfaCifrado is null)
        {
            throw new InvalidOperationException("No hay un segundo factor pendiente de verificar.");
        }

        RespaldoCifrado = respaldoCifrado.ToArray();
        VerificadoEn = reloj.GetUtcNow();
    }

    public void ReemplazarRespaldo(byte[] respaldoCifrado) => RespaldoCifrado = respaldoCifrado.ToArray();

    /// <summary>Deja sin valor los dispositivos de confianza emitidos hasta ahora.</summary>
    public void RenovarCredencial() => VersionCredencial++;
}
