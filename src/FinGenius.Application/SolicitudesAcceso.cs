using FluentValidation;

namespace FinGenius.Application;

public sealed class SolicitudLogin
{
    public string Correo { get; init; } = "";
    public string Contrasena { get; init; } = "";
}

public sealed class SolicitudConfirmarMfa
{
    public string Codigo { get; init; } = "";
}

public sealed class SolicitudVerificarMfa
{
    public string? Codigo { get; init; }
    public string? CodigoRespaldo { get; init; }
    public bool ConfiarDispositivo { get; init; }
}

public sealed record DatosDispositivo(string Nombre, string? Navegador, string? Ip);

public enum PasoAcceso
{
    Rechazado,
    Bloqueado,
    VerificarCorreo,
    ConfigurarMfa,
    ResolverMfa,
    SesionAbierta
}

public sealed record ResultadoLogin(PasoAcceso Paso, string? Token = null, Guid? DesafioId = null);

public enum EstadoMfa
{
    SinDesafio,
    CodigoInvalido,
    Bloqueado,
    Aceptado
}

public sealed record ResultadoMfa(EstadoMfa Estado, int? IntentosRestantes = null, string? TokenSesion = null,
    string? Dispositivo = null, IReadOnlyList<string>? CodigosRespaldo = null);

public sealed class ValidadorLogin : AbstractValidator<SolicitudLogin>
{
    public ValidadorLogin()
    {
        RuleFor(x => x.Correo).Must(CorreoRegistro.Valido).WithMessage("Escribe una dirección de correo válida.");
        // Sin exigir la política: revelaría por qué falla una contraseña que de todas formas es incorrecta.
        RuleFor(x => x.Contrasena).Must(c => c is { Length: > 0 and <= 256 }).WithMessage("Escribe tu contraseña.");
    }
}

public sealed class ValidadorConfirmarMfa : AbstractValidator<SolicitudConfirmarMfa>
{
    public ValidadorConfirmarMfa() => RuleFor(x => x.Codigo).Must(EsCodigo).WithMessage("Escribe el código de seis dígitos.");

    internal static bool EsCodigo(string? codigo) => codigo is { Length: 6 } && codigo.All(char.IsAsciiDigit);
}

public sealed class ValidadorVerificarMfa : AbstractValidator<SolicitudVerificarMfa>
{
    public ValidadorVerificarMfa()
    {
        RuleFor(x => x.Codigo).Must(ValidadorConfirmarMfa.EsCodigo).When(x => x.CodigoRespaldo is null)
            .WithMessage("Escribe el código de seis dígitos.");
        RuleFor(x => x.CodigoRespaldo).Must(c => c is { Length: >= 10 and <= 20 }).When(x => x.CodigoRespaldo is not null)
            .WithMessage("Escribe un código de respaldo válido.");
        RuleFor(x => x.Codigo).Null().When(x => x.CodigoRespaldo is not null)
            .WithMessage("Usa un código o un código de respaldo, no ambos.");
    }
}
