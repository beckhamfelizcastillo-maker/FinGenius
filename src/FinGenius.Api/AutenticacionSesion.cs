using System.Security.Claims;
using System.Text.Encodings.Web;
using FinGenius.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

/// <summary>Esquema predeterminado. Cualquier módulo protege sus rutas con RequireAuthorization().</summary>
internal sealed class AutenticacionSesion(IOptionsMonitor<AuthenticationSchemeOptions> opciones, ILoggerFactory registro,
    UrlEncoder codificador) : AuthenticationHandler<AuthenticationSchemeOptions>(opciones, registro, codificador)
{
    internal const string Esquema = "Sesion";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Cookies[Cookies.Sesion] is not { Length: > 0 } token)
        {
            return AuthenticateResult.NoResult();
        }

        // Se resuelve aquí para que las peticiones sin cookie no dependan de la base de datos.
        var validar = Context.RequestServices.GetRequiredService<ValidarSesion>();
        if (await validar.Ejecutar(token, Context.RequestAborted) is not { } sesion)
        {
            return AuthenticateResult.Fail("La sesión no está vigente.");
        }

        Context.Features.Set(sesion);
        var identidad = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, sesion.UsuarioId.ToString())], Esquema);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidad), Esquema));
    }
}
