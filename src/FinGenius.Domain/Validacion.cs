namespace FinGenius.Domain;

internal static class Validacion
{
    public static string Texto(string valor, int maximo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valor);
        if (valor.Length > maximo)
        {
            // PostgreSQL cuenta caracteres Unicode al aplicar el límite de varchar.
            ArgumentOutOfRangeException.ThrowIfGreaterThan(valor.EnumerateRunes().Take(maximo + 1).Count(), maximo);
        }
        return valor;
    }

    public static string? Opcional(string? valor, int maximo) =>
        valor is null ? null : Texto(valor, maximo);

    public static Guid Identificador(Guid valor) =>
        valor == Guid.Empty ? throw new ArgumentException("El identificador está vacío.", nameof(valor)) : valor;

    public static T Catalogo<T>(T valor) where T : struct, Enum =>
        Enum.IsDefined(valor) ? valor : throw new ArgumentOutOfRangeException(nameof(valor));
}
