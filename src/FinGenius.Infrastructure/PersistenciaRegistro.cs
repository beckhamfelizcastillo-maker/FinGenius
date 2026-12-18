using FinGenius.Application;
using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;

namespace FinGenius.Infrastructure;

internal sealed class PersistenciaRegistro(FinGeniusDbContext db) : IPersistenciaRegistro
{
    public async Task<T> EnTransaccion<T>(Func<Task<T>> operacion, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var resultado = await operacion();
        await GuardarCambios(ct);
        await transaccion.CommitAsync(ct);
        return resultado;
    }

    public Task GuardarCambios(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<Usuario?> PorCorreoBloqueado(string correo, CancellationToken ct)
    {
        // También serializa el primer registro, cuando todavía no existe una fila para FOR UPDATE.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(1, hashtext({correo}))", ct);
        var id = await db.Usuarios.Where(u => u.Correo == correo).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(ct);
        return id.HasValue ? await PorIdBloqueado(id.Value, ct) : null;
    }

    public Task BloquearNuevo(Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(2, hashtext({id.ToString("N")}))", ct);

    public async Task<Usuario?> PorIdBloqueado(Guid id, CancellationToken ct)
    {
        // El Worker puede recoger el trabajo antes del commit que crea al usuario.
        await BloquearNuevo(id, ct);
        return await db.Usuarios.FromSql($"SELECT * FROM usuario WHERE id = {id} FOR UPDATE").SingleOrDefaultAsync(ct);
    }

    public Task<Guid?> Propietario(Guid desafio, CancellationToken ct) =>
        db.TokensAcceso.Where(t => t.Id == desafio && t.Tipo == TipoToken.VerificarCorreo)
            .Select(t => (Guid?)t.UsuarioId).SingleOrDefaultAsync(ct);

    public Task<TokenAcceso?> Desafio(Guid usuario, Guid desafio, CancellationToken ct) =>
        db.TokensAcceso.SingleOrDefaultAsync(t => t.UsuarioId == usuario && t.Id == desafio && t.Tipo == TipoToken.VerificarCorreo, ct);

    public Task InvalidarAnteriores(Guid usuario, TimeProvider reloj, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        return db.TokensAcceso.Where(t => t.UsuarioId == usuario && t.Tipo == TipoToken.VerificarCorreo && t.UsadoEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsadoEn, ahora), ct);
    }

    public Task<int> Fallos(Guid usuario, Guid desafio, CancellationToken ct)
    {
        var prefijo = $"{desafio:N}:";
        return db.TokensAcceso.CountAsync(t => t.UsuarioId == usuario && t.Tipo == TipoToken.CorreoFallo && t.TokenHash.StartsWith(prefijo), ct);
    }

    public void Agregar(Usuario usuario) => db.Usuarios.Add(usuario);
    public void Agregar(TokenAcceso token) => db.TokensAcceso.Add(token);
    public void Agregar(Auditoria auditoria) => db.Auditorias.Add(auditoria);
}
