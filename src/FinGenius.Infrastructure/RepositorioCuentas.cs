using System.Text.Json;
using FinGenius.Application;
using FinGenius.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinGenius.Infrastructure;

public static class RegistroCuentas
{
    public static void AgregarCuentas(this IServiceCollection servicios)
    {
        servicios.AddScoped<IRepositorioCuentas, RepositorioCuentas>();
        servicios.AddScoped<IValidator<SolicitudCuenta>, ValidadorCuenta>();
        servicios.AddScoped<CrearCuenta>();
        servicios.AddScoped<EditarCuenta>();
        servicios.AddScoped<ArchivarCuenta>();
        servicios.AddScoped<ConsultarCuentas>();
    }
}

internal sealed class RepositorioCuentas(FinGeniusDbContext db, TimeProvider reloj) : IRepositorioCuentas
{
    private IQueryable<CuentaFinanciera> Propias(Guid titular, bool incluirArchivadas)
    {
        var cuentas = db.Set<CuentaFinanciera>();
        return (incluirArchivadas ? cuentas.IgnoreQueryFilters() : cuentas)
            .Where(c => c.UsuarioId == titular);
    }

    public Task<CuentaFinanciera?> Obtener(Guid titular, Guid id, bool incluirArchivadas, CancellationToken ct) =>
        Propias(titular, incluirArchivadas).SingleOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CuentaFinanciera>> Listar(Guid titular, bool incluirArchivadas, CancellationToken ct) =>
        await Propias(titular, incluirArchivadas).AsNoTracking().OrderBy(c => c.Datos.Nombre).ThenBy(c => c.Id).ToListAsync(ct);

    public async Task<bool> Crear(CuentaFinanciera cuenta, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        // Serializa las altas de un titular para no consumir dos veces el último cupo.
        var plan = await db.Usuarios.FromSql($"SELECT * FROM usuario WHERE id = {cuenta.UsuarioId} FOR UPDATE")
            .Select(u => u.Plan).SingleAsync(ct);
        var activas = await Propias(cuenta.UsuarioId, false).CountAsync(ct);
        if (!CuentaFinanciera.PuedeCrear(plan, activas))
            return false;

        db.Add(cuenta);
        db.Add(new RegistroHistorial(cuenta, "crear", JsonSerializer.Serialize(cuenta.Datos), reloj));
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return true;
    }

    public async Task Guardar(CuentaFinanciera cuenta, DatosCuenta anteriores, CancellationToken ct)
    {
        var accion = cuenta.Estado == "archivada" ? "archivar" : "editar";
        var cambio = JsonSerializer.Serialize(new { anteriores, actuales = cuenta.Datos, cuenta.Estado });
        db.Add(new RegistroHistorial(cuenta, accion, cambio, reloj));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictoCuentaException();
        }
    }
}
