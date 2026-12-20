using FinGenius.Domain;
using FluentValidation;

namespace FinGenius.Application;

public sealed record SolicitudCuenta(string Nombre, string Tipo, string Moneda, decimal? SaldoInicial,
    DateOnly FechaApertura, string? Institucion = null, string? UltimosCuatro = null,
    short? DiaCorte = null, short? DiaPago = null, decimal? PagoMinimo = null,
    decimal? LimiteCredito = null, short? CuotasPactadas = null)
{
    public DatosCuenta Datos() => new(Nombre, Tipo, Moneda, SaldoInicial!.Value, FechaApertura,
        Institucion, UltimosCuatro, DiaCorte, DiaPago, PagoMinimo, LimiteCredito, CuotasPactadas);
}

public sealed class ValidadorCuenta : AbstractValidator<SolicitudCuenta>
{
    public ValidadorCuenta()
    {
        RuleFor(x => x.SaldoInicial).NotNull().WithMessage("Indica el saldo inicial.");
        RuleFor(x => x).Custom((entrada, contexto) =>
        {
            if (entrada.SaldoInicial.HasValue && entrada.Datos().Error() is { } error)
                contexto.AddFailure("cuenta", error);
        });
    }
}

public sealed record VistaCuenta(Guid Id, string Estado, DatosCuenta Datos, decimal SaldoActual)
{
    public static VistaCuenta De(CuentaFinanciera cuenta, decimal neto) =>
        new(cuenta.Id, cuenta.Estado, cuenta.Datos, cuenta.Datos.SaldoInicial + neto);
}

public interface IRepositorioCuentas
{
    Task<bool> Crear(CuentaFinanciera cuenta, CancellationToken ct);
    Task<CuentaFinanciera?> Obtener(Guid titular, Guid id, bool incluirArchivadas, CancellationToken ct);
    Task<VistaCuenta[]> Consultar(Guid titular, Guid? id, bool incluirArchivadas, CancellationToken ct);
    Task Guardar(CuentaFinanciera cuenta, DatosCuenta anteriores, CancellationToken ct);
}

public sealed class ConflictoCuentaException(string mensaje = "La cuenta cambió. Vuelve a consultarla.") : Exception(mensaje);

public sealed class CrearCuenta(IRepositorioCuentas repositorio)
{
    public async Task<VistaCuenta?> Ejecutar(Guid titular, DatosCuenta datos, CancellationToken ct)
    {
        var cuenta = new CuentaFinanciera(titular, datos);
        return await repositorio.Crear(cuenta, ct) ? VistaCuenta.De(cuenta, 0) : null;
    }
}

public sealed class EditarCuenta(IRepositorioCuentas repositorio)
{
    public async Task<VistaCuenta?> Ejecutar(Guid titular, Guid id, DatosCuenta datos, CancellationToken ct)
    {
        var cuenta = await repositorio.Obtener(titular, id, false, ct);
        if (cuenta is null)
            return null;

        var anteriores = cuenta.Datos;
        cuenta.Editar(datos);
        if (anteriores != cuenta.Datos)
            await repositorio.Guardar(cuenta, anteriores, ct);
        return (await repositorio.Consultar(titular, id, false, ct)).SingleOrDefault();
    }
}

public sealed class ArchivarCuenta(IRepositorioCuentas repositorio)
{
    public async Task<bool> Ejecutar(Guid titular, Guid id, CancellationToken ct)
    {
        var cuenta = await repositorio.Obtener(titular, id, true, ct);
        if (cuenta is null)
            return false;
        if (cuenta.Estado == "activa")
        {
            cuenta.Archivar();
            await repositorio.Guardar(cuenta, cuenta.Datos, ct);
        }
        return true;
    }
}

public sealed class ConsultarCuentas(IRepositorioCuentas repositorio)
{
    public async Task<VistaCuenta?> Obtener(Guid titular, Guid id, CancellationToken ct) =>
        (await repositorio.Consultar(titular, id, false, ct)).SingleOrDefault();

    public Task<VistaCuenta[]> Listar(Guid titular, bool incluirArchivadas, CancellationToken ct) =>
        repositorio.Consultar(titular, null, incluirArchivadas, ct);
}
