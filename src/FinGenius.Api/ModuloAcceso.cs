using FinGenius.Application;
using Microsoft.AspNetCore.Authentication;

internal static class ModuloAcceso
{
    private sealed record Paso(string SiguientePaso, Guid? DesafioId = null);
    private sealed record Totp(string Secreto, string Uri);
    private sealed record Respaldos(IReadOnlyList<string> CodigosRespaldo);
    private sealed record Perfil(string Nombre, string Correo, string Plan, string Idioma, string Tema);

    public static void AgregarAutenticacion(this IServiceCollection servicios)
    {
        servicios.AddAuthentication(AutenticacionSesion.Esquema)
            .AddScheme<AuthenticationSchemeOptions, AutenticacionSesion>(AutenticacionSesion.Esquema, null);
        servicios.AddAuthorization();
    }

    public static void MapearAcceso(this WebApplication app)
    {
        var grupo = app.MapGroup("/api/identidad").WithTags("Acceso").RequireRateLimiting("acceso");

        grupo.MapPost("/login", async (SolicitudLogin entrada, HttpContext contexto, IniciarSesion caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
            {
                var resultado = await caso.Ejecutar(entrada, contexto.Request.Cookies[Cookies.Dispositivo], Origen(contexto), ct);
                switch (resultado.Paso)
                {
                    case PasoAcceso.Rechazado:
                        return Results.Problem(statusCode: 401, title: "El correo o la contraseña no son correctos.");
                    case PasoAcceso.Bloqueado:
                        return Bloqueada();
                    case PasoAcceso.VerificarCorreo:
                        return Results.Ok(new Paso("verificar_correo", resultado.DesafioId));
                    case PasoAcceso.ConfigurarMfa:
                        Cookies.Guardar(contexto, Cookies.Desafio, resultado.Token!, TimeSpan.FromMinutes(15));
                        return Results.Ok(new Paso("configurar_mfa"));
                    case PasoAcceso.ResolverMfa:
                        Cookies.Guardar(contexto, Cookies.Desafio, resultado.Token!, TimeSpan.FromMinutes(5));
                        return Results.Ok(new Paso("resolver_mfa"));
                    default:
                        Cookies.AbrirSesion(contexto, resultado.Token!, null);
                        return Results.Ok(new Paso("sesion_abierta"));
                }
            }, ct))
            .WithSummary("Comprueba la contraseña e indica el siguiente paso.")
            .Produces<Paso>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(423).ProducesProblem(429);

        grupo.MapPost("/mfa/configurar", async (HttpContext contexto, ConfigurarMfa caso, CancellationToken ct) =>
            await caso.Ejecutar(contexto.Request.Cookies[Cookies.Desafio], ct) is { } secreto
                ? Results.Ok(new Totp(secreto.Base32, secreto.Uri))
                : SinDesafio())
            .WithSummary("Genera el secreto TOTP de una cuenta que aún no lo tiene verificado.")
            .Produces<Totp>().ProducesProblem(401).ProducesProblem(429);

        grupo.MapPost("/mfa/confirmar", async (SolicitudConfirmarMfa entrada, HttpContext contexto, ConfirmarMfa caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () => Responder(contexto,
                await caso.Ejecutar(contexto.Request.Cookies[Cookies.Desafio], entrada, Origen(contexto), ct)), ct))
            .WithSummary("Activa el segundo factor, abre la sesión y muestra una sola vez los códigos de respaldo.")
            .Produces<Respaldos>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(429);

        grupo.MapPost("/mfa/verificar", async (SolicitudVerificarMfa entrada, HttpContext contexto, VerificarMfa caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () => Responder(contexto,
                await caso.Ejecutar(contexto.Request.Cookies[Cookies.Desafio], entrada, contexto.Request.Cookies[Cookies.Dispositivo],
                    Origen(contexto), ct)), ct))
            .WithSummary("Completa el acceso con un código TOTP o de respaldo.")
            .Produces(204).ProducesValidationProblem().ProducesProblem(401).ProducesProblem(423).ProducesProblem(429);

        grupo.MapGet("/sesion", (HttpContext contexto) =>
        {
            var sesion = contexto.Features.Get<SesionActual>()!;
            return new Perfil(sesion.Nombre, sesion.Correo, sesion.Plan.ToString().ToLowerInvariant(), sesion.Idioma,
                sesion.Tema.ToString().ToLowerInvariant());
        })
            .RequireAuthorization().DisableRateLimiting()
            .WithSummary("Devuelve quién tiene la sesión. Cuenta como actividad: no la consultes en segundo plano.")
            .Produces<Perfil>().ProducesProblem(401);

        grupo.MapPost("/logout", async (HttpContext contexto, CerrarSesion caso, CancellationToken ct) =>
        {
            await caso.Ejecutar(contexto.Request.Cookies[Cookies.Sesion], ct);
            Cookies.Quitar(contexto, Cookies.Sesion);
            return Results.NoContent();
        })
            .DisableRateLimiting()
            .WithSummary("Cierra la sesión. No olvida el dispositivo de confianza.").Produces(204);
    }

    private static IResult Responder(HttpContext contexto, ResultadoMfa resultado)
    {
        switch (resultado.Estado)
        {
            case EstadoMfa.SinDesafio:
                Cookies.Quitar(contexto, Cookies.Desafio);
                return SinDesafio();
            case EstadoMfa.Bloqueado:
                Cookies.Quitar(contexto, Cookies.Desafio);
                return Bloqueada();
            case EstadoMfa.CodigoInvalido:
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["codigo"] = ["El código no es válido."] },
                    title: "El código no es válido.", extensions: resultado.IntentosRestantes is { } restantes
                        ? new Dictionary<string, object?> { ["intentosRestantes"] = restantes } : null);
            default:
                Cookies.AbrirSesion(contexto, resultado.TokenSesion!, resultado.Dispositivo);
                return resultado.CodigosRespaldo is { } codigos ? Results.Ok(new Respaldos(codigos)) : Results.NoContent();
        }
    }

    private static IResult SinDesafio() => Results.Problem(statusCode: 401, title: "El paso venció. Inicia sesión otra vez.");

    private static IResult Bloqueada() => Results.Problem(statusCode: 423, title: "Bloqueado hasta verificar tu identidad.",
        detail: "Contacta a soporte para desbloquear la cuenta.");

    internal static DatosDispositivo Origen(HttpContext contexto)
    {
        var agente = contexto.Request.Headers.UserAgent.ToString();
        return new(
            Primero(agente, ("Android", "Android"), ("iPhone", "iPhone"), ("iPad", "iPad"), ("Windows", "Windows"), ("Mac OS", "Mac"),
                ("CrOS", "ChromeOS"), ("Linux", "Linux")) ?? "Dispositivo desconocido",
            Primero(agente, ("Edg", "Edge"), ("OPR/", "Opera"), ("Firefox/", "Firefox"), ("FxiOS", "Firefox"), ("Chrome/", "Chrome"),
                ("CriOS", "Chrome"), ("Safari/", "Safari")),
            contexto.Connection.RemoteIpAddress?.ToString() is { Length: <= 45 } ip ? ip : null);
    }

    // El agente de usuario lo controla el cliente: solo se guardan nombres de esta lista.
    private static string? Primero(string agente, params (string Marca, string Nombre)[] opciones) =>
        opciones.FirstOrDefault(o => agente.Contains(o.Marca, StringComparison.Ordinal)).Nombre;
}
