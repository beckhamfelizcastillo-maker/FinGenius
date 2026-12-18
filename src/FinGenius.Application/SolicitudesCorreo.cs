using System.Text;
using FluentValidation;

namespace FinGenius.Application;

public sealed class SolicitudRegistro
{
    public string Nombre { get; init; } = "";
    public string Correo { get; init; } = "";
    public string Contrasena { get; init; } = "";
    public string Confirmacion { get; init; } = "";
    public bool AceptaTerminos { get; init; }
    public string VersionTerminos { get; init; } = "";
}

public sealed record SolicitudReenvio(string Correo, Guid? DesafioId = null);

public sealed class SolicitudVerificacion
{
    public Guid DesafioId { get; init; }
    public string Codigo { get; init; } = "";
}

public sealed class PoliticaContrasena
{
    public PoliticaContrasena(int minimo = 12)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minimo, 8);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minimo, 128);
        Minimo = minimo;
    }

    public int Minimo { get; }
    public bool Cumple(string? valor)
    {
        if (valor is null)
            return false;
        var caracteres = valor.EnumerateRunes();
        var longitud = caracteres.Count();
        return longitud >= Minimo && longitud <= 128 && caracteres.Any(Rune.IsDigit)
            && caracteres.Any(c => Rune.IsPunctuation(c) || Rune.IsSymbol(c));
    }
}

public static class CorreoRegistro
{
    public static string Normalizar(string correo) => correo.Trim().ToLowerInvariant();

    internal static bool Valido(string? correo)
    {
        if (correo is null)
            return false;
        var direccion = Normalizar(correo);
        return direccion.EnumerateRunes().Count() <= 254 && MensajeCorreo.EsDireccionValida(direccion);
    }
}

public sealed class ValidadorRegistro : AbstractValidator<SolicitudRegistro>
{
    public ValidadorRegistro(PoliticaContrasena politica)
    {
        RuleFor(x => x.Nombre).Must(n => TextoValido(n, 120)).WithMessage("Escribe un nombre de hasta 120 caracteres.");
        RuleFor(x => x.Correo).Must(CorreoRegistro.Valido).WithMessage("Escribe una dirección de correo válida.");
        RuleFor(x => x.Contrasena).Must(politica.Cumple)
            .WithMessage($"Usa entre {politica.Minimo} y 128 caracteres, con un número y un carácter especial.");
        RuleFor(x => x.Confirmacion).Equal(x => x.Contrasena).WithMessage("Las contraseñas deben coincidir.");
        RuleFor(x => x.AceptaTerminos).Equal(true).WithMessage("Debes aceptar los términos.");
        RuleFor(x => x.VersionTerminos).Must(v => TextoValido(v, 24)).WithMessage("Indica una versión de términos válida.");
    }

    private static bool TextoValido(string? texto, int maximo) =>
        !string.IsNullOrWhiteSpace(texto) && texto.EnumerateRunes().Count() <= maximo && !texto.Any(char.IsControl);
}

public sealed class ValidadorReenvio : AbstractValidator<SolicitudReenvio>
{
    public ValidadorReenvio() =>
        RuleFor(x => x.Correo).Must(CorreoRegistro.Valido).WithMessage("Escribe una dirección de correo válida.");
}

public sealed class ValidadorVerificacion : AbstractValidator<SolicitudVerificacion>
{
    public ValidadorVerificacion()
    {
        RuleFor(x => x.DesafioId).NotEmpty().WithMessage("Indica el desafío.");
        RuleFor(x => x.Codigo).Must(c => c is { Length: 6 } && c.All(char.IsAsciiDigit))
            .WithMessage("Escribe el código de seis dígitos.");
    }
}
