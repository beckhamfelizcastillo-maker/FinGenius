using System.Text.Json;
using FinGenius.Application;
using FinGenius.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FinGenius.Infrastructure;

public static class RegistroCatalogo
{
    public static void AgregarCatalogo(this IServiceCollection servicios)
    {
        servicios.AddScoped<IRepositorioCatalogo, RepositorioCatalogo>();
        servicios.AddScoped<IValidator<SolicitudCategoria>, ValidadorCategoria>();
        servicios.AddScoped<IValidator<SolicitudEtiqueta>, ValidadorEtiqueta>();
        servicios.AddScoped<Categorias>();
        servicios.AddScoped<Etiquetas>();
    }
}

internal sealed class RepositorioCatalogo(FinGeniusDbContext db, TimeProvider reloj) : IRepositorioCatalogo
{
    public Task<Categoria?> CategoriaVisible(Guid titular, Guid id, CancellationToken ct) =>
        db.Set<Categoria>().AsNoTracking().SingleOrDefaultAsync(c =>
            c.Id == id && (c.UsuarioId == null || c.UsuarioId == titular), ct);

    public Task<Categoria[]> Categorias(Guid titular, bool incluirInactivas, CancellationToken ct)
    {
        var categorias = db.Set<Categoria>();
        return (incluirInactivas ? categorias.IgnoreQueryFilters() : categorias)
            .Where(c => c.UsuarioId == null || c.UsuarioId == titular)
            .OrderBy(c => c.Nombre).ThenBy(c => c.Id).ToArrayAsync(ct);
    }

    public Task<Etiqueta[]> Etiquetas(Guid titular, bool incluirArchivadas, CancellationToken ct)
    {
        var etiquetas = db.Set<Etiqueta>();
        return (incluirArchivadas ? etiquetas.IgnoreQueryFilters() : etiquetas)
            .AsNoTracking().Where(e => e.UsuarioId == titular).OrderBy(e => e.Nombre).ToArrayAsync(ct);
    }

    public Task<Etiqueta?> EtiquetaPropia(Guid titular, Guid id, CancellationToken ct) =>
        db.Set<Etiqueta>().IgnoreQueryFilters().SingleOrDefaultAsync(e => e.UsuarioId == titular && e.Id == id, ct);

    public async Task<T> Modificar<T>(Guid titular, Func<Task<T>> operacion, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        // Evita ciclos y altas bajo un padre que se desactiva en otra petición del titular.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM usuario WHERE id = {titular} FOR UPDATE", ct);
        var resultado = await operacion();
        try
        {
            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ix_etiqueta_usuario_id_nombre" })
        {
            throw new ConflictoCatalogoException("Ya tienes una etiqueta activa o archivada con ese nombre.");
        }
    }

    public Task<bool> TieneMovimientos(Guid categoriaId, CancellationToken ct) =>
        db.Set<Transaccion>().IgnoreQueryFilters().AnyAsync(t => t.CategoriaId == categoriaId ||
            t.Partes.Any(p => p.Activa && p.CategoriaId == categoriaId), ct);

    public Task Reasignar(Guid titular, Guid categoriaId, Guid destino, CancellationToken ct) =>
        new RepositorioTransacciones(db, reloj).Reasignar(titular, categoriaId, destino, ct);

    public void Registrar(Categoria categoria, VistaCategoria? anterior, string accion)
    {
        if (anterior is null)
            db.Add(categoria);
        var cambio = JsonSerializer.Serialize(new { anterior, actual = VistaCategoria.De(categoria) });
        db.Add(new RegistroHistorial(categoria, accion, cambio, reloj));
    }

    public void Registrar(Etiqueta etiqueta, VistaEtiqueta? anterior, string accion)
    {
        if (anterior is null)
            db.Add(etiqueta);
        var cambio = JsonSerializer.Serialize(new { anterior, actual = VistaEtiqueta.De(etiqueta) });
        db.Add(new RegistroHistorial(etiqueta, accion, cambio, reloj));
    }
}
