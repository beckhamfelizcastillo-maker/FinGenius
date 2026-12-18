using FinGenius.Application;
using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;

namespace FinGenius.Infrastructure;

internal sealed class PersistenciaAcceso(FinGeniusDbContext db) : PersistenciaRegistro(db), IPersistenciaAcceso
{
    private readonly FinGeniusDbContext _db = db;

    public async Task<Usuario?> PorSujetoGoogleBloqueado(string sujeto, CancellationToken ct) =>
        await _db.Usuarios.Where(u => u.SujetoGoogle == sujeto).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(ct) is { } id
            ? await PorIdBloqueado(id, ct) : null;

    public Task<Usuario?> PorId(Guid id, CancellationToken ct) =>
        _db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);

    public Task<string?> HashContrasena(string correo, CancellationToken ct) =>
        _db.Usuarios.Where(u => u.Correo == correo).Select(u => u.HashContrasena).SingleOrDefaultAsync(ct);

    public Task<ConfiguracionSeguridad?> Configuracion(Guid usuario, CancellationToken ct) =>
        _db.ConfiguracionesSeguridad.SingleOrDefaultAsync(c => c.UsuarioId == usuario, ct);

    public Task<Guid?> Propietario(string hash, TipoToken tipo, CancellationToken ct) =>
        _db.TokensAcceso.Where(t => t.TokenHash == hash && t.Tipo == tipo).Select(t => (Guid?)t.UsuarioId).SingleOrDefaultAsync(ct);

    public Task<TokenAcceso?> Token(Guid usuario, string hash, TipoToken tipo, CancellationToken ct) =>
        _db.TokensAcceso.SingleOrDefaultAsync(t => t.UsuarioId == usuario && t.TokenHash == hash && t.Tipo == tipo, ct);

    public Task<TokenAcceso?> TokenPorId(Guid usuario, Guid token, TipoToken tipo, CancellationToken ct) =>
        _db.TokensAcceso.SingleOrDefaultAsync(t => t.UsuarioId == usuario && t.Id == token && t.Tipo == tipo, ct);

    public Task<int> ContarTokens(Guid usuario, TipoToken tipo, DateTimeOffset desde, CancellationToken ct) =>
        _db.TokensAcceso.CountAsync(t => t.UsuarioId == usuario && t.Tipo == tipo && t.CreadoEn > desde, ct);

    // También retira la confianza de las sesiones ya cerradas: de ellas depende omitir el segundo factor.
    public Task RevocarSesiones(Guid usuario, DateTimeOffset ahora, CancellationToken ct) =>
        _db.Sesiones.Where(s => s.UsuarioId == usuario && (s.RevocadaEn == null || s.ConfiableHasta != null))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevocadaEn, x => x.RevocadaEn ?? ahora)
                .SetProperty(x => x.ConfiableHasta, (DateTimeOffset?)null), ct);

    public Task<bool> ExisteToken(string hash, CancellationToken ct) => _db.TokensAcceso.AnyAsync(t => t.TokenHash == hash, ct);

    public Task InvalidarTokens(Guid usuario, TipoToken[] tipos, DateTimeOffset ahora, CancellationToken ct) =>
        _db.TokensAcceso.Where(t => t.UsuarioId == usuario && tipos.Contains(t.Tipo) && t.UsadoEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsadoEn, ahora), ct);

    public Task<Sesion?> SesionPorId(Guid usuario, Guid sesion, CancellationToken ct) =>
        _db.Sesiones.SingleOrDefaultAsync(s => s.Id == sesion && s.UsuarioId == usuario, ct);

    public async Task<(Sesion Sesion, Usuario Usuario)?> SesionPorHash(string hash, CancellationToken ct) =>
        await _db.Sesiones.AsNoTracking().Where(s => s.TokenHash == hash)
            .Join(_db.Usuarios, s => s.UsuarioId, u => u.Id, (s, u) => new { Sesion = s, Usuario = u })
            .SingleOrDefaultAsync(ct) is { } fila ? (fila.Sesion, fila.Usuario) : null;

    public async Task<bool> ActualizarActividad(Guid sesion, DateTimeOffset anterior, DateTimeOffset ahora, CancellationToken ct) =>
        await _db.Sesiones.Where(s => s.Id == sesion && s.RevocadaEn == null && s.UltimaActividad == anterior)
            .ExecuteUpdateAsync(c => c.SetProperty(s => s.UltimaActividad, ahora), ct) == 1;

    public Task RevocarSesion(string hash, DateTimeOffset ahora, CancellationToken ct) =>
        _db.Sesiones.Where(s => s.TokenHash == hash && s.RevocadaEn == null)
            .ExecuteUpdateAsync(c => c.SetProperty(s => s.RevocadaEn, ahora), ct);

    public void Agregar(ConfiguracionSeguridad configuracion) => _db.ConfiguracionesSeguridad.Add(configuracion);
    public void Agregar(Sesion sesion) => _db.Sesiones.Add(sesion);
}
