using FinGenius.Domain;

namespace FinGenius.Application;

public interface IHashContrasena
{
    string Crear(string contrasena);
    /// <summary>Con un hash null hace el mismo cálculo y devuelve false.</summary>
    bool Verificar(string contrasena, string? hash);
}

public interface ICodigosCorreo
{
    string Generar();
    string Calcular(Guid usuario, Guid desafio, string codigo);
    bool Coincide(TokenAcceso desafio, string codigo);
}

public interface IColaRegistro
{
    void Codigo(Guid usuario, Guid desafio);
    void Aviso(Guid usuario);
}

public interface IPersistenciaRegistro
{
    Task<T> EnTransaccion<T>(Func<Task<T>> operacion, CancellationToken ct);
    Task<Usuario?> PorCorreoBloqueado(string correo, CancellationToken ct);
    Task<Usuario?> PorIdBloqueado(Guid id, CancellationToken ct);
    Task GuardarCambios(CancellationToken ct);
    Task BloquearNuevo(Guid id, CancellationToken ct);
    Task<Guid?> Propietario(Guid desafio, CancellationToken ct);
    Task<TokenAcceso?> Desafio(Guid usuario, Guid desafio, CancellationToken ct);
    Task InvalidarAnteriores(Guid usuario, TimeProvider reloj, CancellationToken ct);
    Task<int> Fallos(Guid usuario, Guid desafio, CancellationToken ct);
    void Agregar(Usuario usuario);
    void Agregar(TokenAcceso token);
    void Agregar(Auditoria auditoria);
}
