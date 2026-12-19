namespace FinGenius.Application;

/// <summary>Genera y comprueba los factores. Lo cifrado solo se puede abrir con el usuario para el que se creó.</summary>
public interface IServicioMfa
{
    SecretoTotp CrearSecreto(Guid usuarioId, string correo);

    /// <summary>Devuelve el paso de tiempo aceptado, que quien llama debe marcar como usado, o null.</summary>
    long? ComprobarTotp(Guid usuarioId, byte[] secretoCifrado, string codigo);

    CodigosRespaldo CrearRespaldo(Guid usuarioId);

    /// <summary>Devuelve la lista cifrada sin el código usado, o null si no corresponde.</summary>
    byte[]? UsarRespaldo(Guid usuarioId, byte[] respaldoCifrado, string codigo);
}

public sealed record SecretoTotp(string Base32, string Uri, byte[] Cifrado);

public sealed record CodigosRespaldo(IReadOnlyList<string> Codigos, byte[] Cifrado);
