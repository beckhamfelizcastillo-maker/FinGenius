using FinGenius.Application;

internal static class ModuloRecuperacion
{
    public static void MapearRecuperacion(this WebApplication app)
    {
        var grupo = app.MapGroup("/api/identidad/recuperacion").WithTags("Recuperación").RequireRateLimiting("registro");

        grupo.MapPost("", async (SolicitudRecuperacion entrada, HttpContext contexto, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
            {
                await contexto.RequestServices.GetRequiredService<SolicitarRecuperacion>().Ejecutar(entrada, ct);
                return Results.Accepted();
            }, ct))
            .WithSummary("Pide un enlace de recuperación. Responde igual exista o no la cuenta.")
            .Produces(202).ProducesValidationProblem().ProducesProblem(429);

        grupo.MapPost("/confirmar", async (SolicitudNuevaContrasena entrada, HttpContext contexto, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
            {
                if (!await contexto.RequestServices.GetRequiredService<ConfirmarRecuperacion>().Ejecutar(entrada, ct))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["token"] = ["El enlace no es válido o ya venció."] },
                        title: "El enlace no es válido o ya venció.");
                }

                Cookies.Quitar(contexto, Cookies.Sesion);
                Cookies.Quitar(contexto, Cookies.Desafio);
                Cookies.Quitar(contexto, Cookies.Dispositivo);
                return Results.NoContent();
            }, ct))
            .WithSummary("Cambia la contraseña con el enlace, cierra las sesiones y olvida los dispositivos.")
            .Produces(204).ProducesValidationProblem().ProducesProblem(429);
    }
}
