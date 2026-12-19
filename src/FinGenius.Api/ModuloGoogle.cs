using System.Security.Claims;
using FinGenius.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

/// <summary>OpenID Connect con código y PKCE. Sin credenciales configuradas, la API arranca con Google desactivado.</summary>
internal static class ModuloGoogle
{
    internal const string Esquema = "Google";
    internal const string RutaCallback = "/api/identidad/google/callback";
    private const string Terminos = "terminos";

    public static void AgregarGoogle(this IServiceCollection servicios, IConfiguration configuracion)
    {
        var cliente = configuracion["Google:ClientId"];
        var secreto = configuracion["Google:ClientSecret"];
        if (string.IsNullOrEmpty(cliente) && string.IsNullOrEmpty(secreto))
        {
            return;
        }

        var web = configuracion["Identidad:OrigenWeb"]?.TrimEnd('/');
        if (string.IsNullOrEmpty(cliente) || string.IsNullOrEmpty(secreto) || string.IsNullOrEmpty(web))
        {
            throw new InvalidOperationException("Google requiere Google:ClientId, Google:ClientSecret e Identidad:OrigenWeb.");
        }

        servicios.AddAuthentication().AddOpenIdConnect(Esquema, opciones =>
        {
            opciones.Authority = "https://accounts.google.com";
            opciones.ClientId = cliente;
            opciones.ClientSecret = secreto;
            opciones.ResponseType = OpenIdConnectResponseType.Code;
            opciones.ResponseMode = OpenIdConnectResponseMode.Query;
            opciones.UsePkce = true;
            opciones.CallbackPath = RutaCallback;
            opciones.Scope.Clear();
            opciones.Scope.Add("openid");
            opciones.Scope.Add("email");
            opciones.Scope.Add("profile");
            opciones.MapInboundClaims = false;
            opciones.SaveTokens = false;
            opciones.CorrelationCookie.SameSite = SameSiteMode.Lax;
            opciones.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
            opciones.NonceCookie.SameSite = SameSiteMode.Lax;
            opciones.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;
            opciones.Events = new OpenIdConnectEvents
            {
                OnRedirectToIdentityProvider = contexto =>
                {
                    // La web y la API comparten dominio público, que puede no coincidir con el que ve este proceso.
                    contexto.ProtocolMessage.RedirectUri = web + RutaCallback;
                    return Task.CompletedTask;
                },
                OnTicketReceived = contexto => RecibirOAvisar(contexto, web),
                OnRemoteFailure = contexto =>
                {
                    // Incluye a quien pulsa «Cancelar» en Google.
                    contexto.Response.Redirect(Destino(web, "cancelado"));
                    contexto.HandleResponse();
                    return Task.CompletedTask;
                }
            };
        });
    }

    public static void MapearGoogle(this WebApplication app) =>
        app.MapGet("/api/identidad/google/iniciar", async (bool? aceptaTerminos, string? versionTerminos,
            HttpRequest peticion, IAuthenticationSchemeProvider esquemas) =>
        {
            if (await esquemas.GetSchemeAsync(Esquema) is null)
            {
                return Results.Problem(statusCode: 503, title: "El acceso con Google no está disponible.");
            }

            var propiedades = new AuthenticationProperties();
            if (aceptaTerminos == true)
            {
                if (versionTerminos is not { Length: > 0 and <= 24 } || string.IsNullOrWhiteSpace(versionTerminos) || versionTerminos.Any(char.IsControl))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["versionTerminos"] = ["Indica una versión de términos válida."] });
                }

                // Un enlace desde otro sitio no demuestra que la persona aceptó los términos en la nuestra.
                if (peticion.Headers["Sec-Fetch-Site"] == "same-origin")
                {
                    propiedades.Items[Terminos] = versionTerminos;
                }
            }

            return Results.Challenge(propiedades, [Esquema]);
        })
            .WithTags("Google").RequireRateLimiting("acceso")
            .WithSummary("Redirige a Google. Para crear una cuenta hay que aceptar los términos.")
            .Produces(302).ProducesValidationProblem().ProducesProblem(429).ProducesProblem(503);

    private static async Task RecibirOAvisar(TicketReceivedContext contexto, string web)
    {
        try
        {
            await Recibir(contexto, web);
        }
        catch (Exception error) when (!contexto.HttpContext.RequestAborted.IsCancellationRequested)
        {
            // El navegador viene de Google: sin esto quedaría en una página de error sin salida.
            contexto.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ModuloGoogle))
                .LogError(error, "Falló el acceso con Google.");
            contexto.Response.Redirect(Destino(web, "error"));
            contexto.HandleResponse();
        }
    }

    private static async Task Recibir(TicketReceivedContext contexto, string web)
    {
        var http = contexto.HttpContext;
        var persona = contexto.Principal!;
        var identidad = new IdentidadGoogle(
            persona.FindFirstValue("sub") ?? throw new InvalidOperationException("Google no envió el identificador de la cuenta."),
            persona.FindFirstValue("email"),
            string.Equals(persona.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase),
            persona.FindFirstValue("name"),
            persona.FindFirstValue("hd"));
        string? terminos = null;
        contexto.Properties?.Items.TryGetValue(Terminos, out terminos);
        var resultado = await http.RequestServices.GetRequiredService<EntrarConGoogle>()
            .Ejecutar(identidad, terminos, http.Request.Cookies[Cookies.Dispositivo], ModuloAcceso.Origen(http), http.RequestAborted);

        contexto.Response.Redirect(Destino(web, resultado.Estado switch
        {
            EstadoGoogle.CorreoNoVerificado => "correo_no_verificado",
            EstadoGoogle.CuentaExistente => "cuenta_existente",
            EstadoGoogle.TerminosRequeridos => "terminos_requeridos",
            _ => Aplicar(http, resultado.Acceso!)
        }));
        // Aquí termina el flujo: la sesión propia sustituye a la identidad que devolvió Google.
        contexto.HandleResponse();
    }

    private static string Aplicar(HttpContext contexto, ResultadoLogin acceso)
    {
        switch (acceso.Paso)
        {
            case PasoAcceso.ConfigurarMfa:
                Cookies.Guardar(contexto, Cookies.Desafio, acceso.Token!, TimeSpan.FromMinutes(15));
                return "configurar_mfa";
            case PasoAcceso.ResolverMfa:
                Cookies.Guardar(contexto, Cookies.Desafio, acceso.Token!, TimeSpan.FromMinutes(5));
                return "resolver_mfa";
            case PasoAcceso.SesionAbierta:
                Cookies.AbrirSesion(contexto, acceso.Token!, null);
                return "sesion_abierta";
            case PasoAcceso.Bloqueado:
                return "bloqueado";
            default:
                return "rechazado";
        }
    }

    // Siempre la misma página: no hay destino que otro sitio pueda elegir.
    private static string Destino(string web, string resultado) => $"{web}/acceso/google?resultado={resultado}";
}
