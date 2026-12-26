using System.Data;
using System.Text.Json;
using FinGenius.Application;
using FinGenius.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinGenius.Infrastructure;

public static class RegistroTransacciones
{
    public static void AgregarTransacciones(this IServiceCollection servicios)
    {
        servicios.AddScoped<IRepositorioTransacciones, RepositorioTransacciones>();
        servicios.AddScoped<IValidator<DatosTransaccion>, ValidadorTransaccion>();
        servicios.AddScoped<IValidator<Anulacion>, ValidadorAnulacion>();
        servicios.AddScoped<RegistrarTransaccion>();
        servicios.AddScoped<EditarTransaccion>();
        servicios.AddScoped<AnularTransaccion>();
        servicios.AddScoped<ConfirmarTransaccion>();
        servicios.AddScoped<ConsultarTransacciones>();
    }
}

internal sealed class RepositorioTransacciones(FinGeniusDbContext db, TimeProvider reloj) : IRepositorioTransacciones
{
    public async Task<T> Escribir<T>(Guid titular, Func<Task<T>> operacion, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // El catálogo y las cuentas usan el mismo bloqueo por titular.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM usuario WHERE id = {titular} FOR UPDATE", ct);
        var resultado = await operacion();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return resultado;
    }

    public Task<CuentaFinanciera?> CuentaActiva(Guid titular, Guid id, CancellationToken ct) =>
        db.Set<CuentaFinanciera>().SingleOrDefaultAsync(c => c.Id == id && c.UsuarioId == titular, ct);

    // Archivar una cuenta no oculta su historial. El titular siempre se obtiene de la cuenta.
    private IQueryable<Transaccion> Propias(Guid titular) =>
        db.Set<Transaccion>().IgnoreQueryFilters().Where(t =>
            db.Set<CuentaFinanciera>().Any(c => c.Id == t.CuentaId && c.UsuarioId == titular));

    private IQueryable<Movimiento> ConDetalle(IQueryable<Transaccion> consulta) =>
        from t in consulta.Include(t => t.Partes).Include(t => t.Etiquetas).AsSplitQuery()
        join c in db.Set<CuentaFinanciera>().IgnoreQueryFilters() on t.CuentaId equals c.Id
        select new Movimiento(t, c);

    public async Task<Movimiento?> Obtener(Guid titular, Guid id, CancellationToken ct)
    {
        var consulta = ConDetalle(Propias(titular).Where(t => t.Id == id));
        // Las escrituras ya mantienen el bloqueo del titular hasta el fin de la operación.
        if (db.Database.CurrentTransaction is not null)
            return await consulta.SingleOrDefaultAsync(ct);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var resultado = await consulta.AsNoTracking().SingleOrDefaultAsync(ct);
        await tx.CommitAsync(ct);
        return resultado;
    }

    public async Task<PaginaTransacciones> Listar(Guid titular, FiltrosTransaccion filtros, CancellationToken ct)
    {
        var consulta = Propias(titular).AsNoTracking();
        if (filtros.Estado is null)
            consulta = consulta.Where(t => t.Estado != "anulada");
        else if (filtros.Estado != "todos")
            consulta = consulta.Where(t => t.Estado == filtros.Estado);
        if (filtros.Desde is { } desde)
            consulta = consulta.Where(t => t.Fecha >= desde);
        if (filtros.Hasta is { } hasta)
            consulta = consulta.Where(t => t.Fecha <= hasta);
        if (filtros.CuentaId is { } cuenta)
            consulta = consulta.Where(t => t.CuentaId == cuenta);
        if (filtros.Tipo is { } tipo)
            consulta = consulta.Where(t => t.Tipo == tipo);
        if (filtros.CategoriaId is { } categoria)
            consulta = consulta.Where(t => t.CategoriaId == categoria ||
                t.Partes.Any(p => p.Activa && p.CategoriaId == categoria));
        if (filtros.EtiquetaId is { } etiqueta)
            consulta = consulta.Where(t => t.Etiquetas.Any(e => e.Activa && e.EtiquetaId == etiqueta));
        if (!string.IsNullOrWhiteSpace(filtros.Buscar))
        {
            var texto = filtros.Buscar.Trim().ToLowerInvariant();
            consulta = consulta.Where(t => (t.Descripcion != null && t.Descripcion.ToLower().Contains(texto)) ||
                (t.Comercio != null && t.Comercio.ToLower().Contains(texto)));
        }

        var pagina = filtros.Pagina ?? 1;
        var tamano = filtros.Tamano ?? 25;
        // El conteo y las consultas divididas de partidas y etiquetas deben ver la misma versión.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var total = await consulta.CountAsync(ct);
        var filas = await ConDetalle(consulta.OrderByDescending(t => t.Fecha).ThenByDescending(t => t.Id)
            .Skip((pagina - 1) * tamano).Take(tamano)).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new([.. filas.Select(m => m.Vista())], total, pagina, tamano);
    }

    public async Task<CambioTransaccion[]> Historial(Guid titular, Guid id, CancellationToken ct)
    {
        var filas = await db.Database.SqlQuery<FilaHistorial>($"""
            SELECT autor_id, fecha, accion, cambio
            FROM public.historial_transaccion
            WHERE autor_id = {titular} AND transaccion_id = {id}
            ORDER BY fecha, id
            """).ToArrayAsync(ct);
        return [.. filas.Select(f => new CambioTransaccion(f.AutorId, f.Fecha, f.Accion,
            JsonSerializer.Deserialize<JsonElement>(f.Cambio)))];
    }

    private sealed record FilaHistorial(Guid AutorId, DateTimeOffset Fecha, string Accion, string Cambio);

    public async Task ValidarCatalogo(Guid titular, DatosTransaccion datos, VistaTransaccion? anterior, CancellationToken ct)
    {
        var categorias = (datos.Partes ?? []).Select(p => p.CategoriaId).ToHashSet();
        if (datos.CategoriaId is { } categoria)
            categorias.Add(categoria);
        if (categorias.Count > 0)
        {
            var validas = await db.Set<Categoria>().CountAsync(c => categorias.Contains(c.Id) &&
                c.Tipo == datos.Tipo && (c.UsuarioId == null || c.UsuarioId == titular), ct);
            if (validas != categorias.Count)
                throw new ConflictoTransaccionException("Selecciona categorías activas y compatibles con el tipo.");
        }

        // Se puede conservar una etiqueta archivada, pero no asignarla de nuevo.
        var nuevas = (datos.EtiquetaIds ?? []).Except(anterior?.EtiquetaIds ?? []).ToArray();
        if (nuevas.Length > 0 && await db.Set<Etiqueta>().CountAsync(e =>
            nuevas.Contains(e.Id) && e.UsuarioId == titular, ct) != nuevas.Length)
            throw new ConflictoTransaccionException("Selecciona etiquetas propias activas.");
    }

    public Task<Guid?> PosibleDuplicado(DatosTransaccion datos, Guid? excluir, CancellationToken ct)
    {
        var desde = DateOnly.FromDayNumber(Math.Max(0, datos.Fecha.DayNumber - 2));
        var hasta = datos.Fecha.AddDays(2);
        return db.Set<Transaccion>().Where(t => t.CuentaId == datos.CuentaId && t.Id != excluir &&
            t.Monto == datos.Monto && t.Fecha >= desde && t.Fecha <= hasta)
            .OrderByDescending(t => t.Fecha).ThenBy(t => t.Id).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(ct);
    }

    public void Registrar(Movimiento movimiento, VistaTransaccion? anterior, string accion)
    {
        if (anterior is null)
            db.Add(movimiento.Transaccion);
        var cambio = JsonSerializer.Serialize(new { anterior, actual = movimiento.Vista() }, JsonSerializerOptions.Web);
        db.Add(new RegistroHistorial(movimiento.Transaccion, movimiento.Cuenta.UsuarioId, accion, cambio, reloj));
    }

    internal async Task Reasignar(Guid titular, Guid categoriaId, Guid destino, CancellationToken ct)
    {
        var movimientos = await ConDetalle(Propias(titular).Where(t => t.Estado != "anulada" &&
            (t.CategoriaId == categoriaId || t.Partes.Any(p => p.Activa && p.CategoriaId == categoriaId))))
            .ToArrayAsync(ct);
        foreach (var movimiento in movimientos)
        {
            var anterior = movimiento.Vista();
            movimiento.Transaccion.Reasignar(categoriaId, destino);
            Registrar(movimiento, anterior, "reasignar");
        }
    }
}
