namespace FinGenius.Domain;

public sealed record DatosCuenta(string Nombre, string Tipo, string Moneda, decimal SaldoInicial,
    DateOnly FechaApertura, string? Institucion = null, string? UltimosCuatro = null,
    short? DiaCorte = null, short? DiaPago = null, decimal? PagoMinimo = null,
    decimal? LimiteCredito = null, short? CuotasPactadas = null)
{
    public string? Error()
    {
        if (string.IsNullOrWhiteSpace(Nombre) || Nombre.Length > 100 || Nombre.Contains('\0'))
            return "El nombre debe tener de 1 a 100 caracteres.";
        if (Institucion is not null && (string.IsNullOrWhiteSpace(Institucion) || Institucion.Length > 100 || Institucion.Contains('\0')))
            return "Revisa el nombre de la institución.";
        if (Tipo is not ("ahorro" or "corriente" or "efectivo" or "billetera_digital" or "tarjeta_credito" or "prestamo"))
            return "Tipo de cuenta no válido.";
        if (Moneda is not ("DOP" or "USD"))
            return "La moneda debe ser DOP o USD.";
        if (FechaApertura == default)
            return "Indica la fecha de apertura.";
        if (UltimosCuatro is not null && (UltimosCuatro.Length != 4 || !UltimosCuatro.All(char.IsAsciiDigit)))
            return "Indica únicamente los últimos cuatro dígitos.";
        if (DiaCorte is < 1 or > 31 || DiaPago is < 1 or > 31 || CuotasPactadas is <= 0)
            return "Revisa los días de corte y pago y la cantidad de cuotas.";
        if (!MontoValido(SaldoInicial) || !MontoValido(PagoMinimo ?? 0) || !MontoValido(LimiteCredito ?? 0))
            return "Los montos admiten hasta 15 enteros y 4 decimales.";
        if (PagoMinimo is < 0 || LimiteCredito is < 0)
            return "El pago mínimo y el límite de crédito no pueden ser negativos.";
        return null;
    }

    private static bool MontoValido(decimal valor) =>
        valor is > -1000000000000000m and < 1000000000000000m && decimal.Round(valor, 4) == valor;
}

public sealed class CuentaFinanciera
{
    private CuentaFinanciera() { }

    public static IReadOnlyList<string> TiposDeuda { get; } = ["tarjeta_credito", "prestamo"];

    public CuentaFinanciera(Guid usuarioId, DatosCuenta datos)
    {
        UsuarioId = Validacion.Identificador(usuarioId);
        Editar(datos);
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UsuarioId { get; private set; }
    public DatosCuenta Datos { get; private set; } = null!;
    public string Estado { get; private set; } = "activa";

    public static bool PuedeCrear(PlanUsuario plan, int activas) =>
        plan != PlanUsuario.Gratuito || activas < 15;

    public void Editar(DatosCuenta datos)
    {
        if (Estado != "activa")
            throw new InvalidOperationException("La cuenta está archivada.");
        if (datos.Error() is { } error)
            throw new ArgumentException(error, nameof(datos));
        Datos = datos with { Nombre = datos.Nombre.Trim(), Institucion = datos.Institucion?.Trim() };
    }

    public void Archivar() => Estado = "archivada";
}
