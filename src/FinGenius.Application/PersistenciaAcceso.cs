using FinGenius.Domain;

namespace FinGenius.Application;

public interface IPersistenciaAcceso : IPersistenciaRegistro
{
    /// <summary>Busca por el identificador estable de Google y bloquea la fila.</summary>
    Task<Usuario?> PorSujetoGoogleBloqueado(string sujeto, CancellationToken ct);
    Task<Usuario?> PorId(Guid id, CancellationToken ct);
    Task<string?> HashContrasena(string correo, CancellationToken ct);
    Task<ConfiguracionSeguridad?> Configuracion(Guid usuario, CancellationToken ct);
    Task<Guid?> Propietario(string hash, TipoToken tipo, CancellationToken ct);
    Task<TokenAcceso?> Token(Guid usuario, string hash, TipoToken tipo, CancellationToken ct);
    Task<TokenAcceso?> TokenPorId(Guid usuario, Guid token, TipoToken tipo, CancellationToken ct);
    Task<int> ContarTokens(Guid usuario, TipoToken tipo, DateTimeOffset desde, CancellationToken ct);
    Task RevocarSesiones(Guid usuario, DateTimeOffset ahora, CancellationToken ct);
    Task<bool> ExisteToken(string hash, CancellationToken ct);
    Task InvalidarTokens(Guid usuario, TipoToken[] tipos, DateTimeOffset ahora, CancellationToken ct);
    Task<Sesion?> SesionPorId(Guid usuario, Guid sesion, CancellationToken ct);
    Task<(Sesion Sesion, Usuario Usuario)?> SesionPorHash(string hash, CancellationToken ct);
    Task<bool> ActualizarActividad(Guid sesion, DateTimeOffset anterior, DateTimeOffset ahora, CancellationToken ct);
    Task RevocarSesion(string hash, DateTimeOffset ahora, CancellationToken ct);
    void Agregar(ConfiguracionSeguridad configuracion);
    void Agregar(Sesion sesion);
}

public interface IColaAcceso
{
    void Bloqueo(Guid usuario);
    void Desbloqueo(Guid usuario);
    void DispositivoNuevo(Guid usuario, Guid sesion);
}

/// <summary>Crea y lee el valor opaco que recuerda un dispositivo. Nunca contiene la sesión ni sirve para abrirla.</summary>
public interface IProteccionDispositivo
{
    string Crear(DispositivoConocido dispositivo);
    DispositivoConocido? Leer(string? valor);
}

public sealed record DispositivoConocido(Guid UsuarioId, Guid SesionId, int VersionCredencial);
