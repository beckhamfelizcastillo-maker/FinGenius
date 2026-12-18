using System.Text.Json;
using System.Threading.RateLimiting;
using FinGenius.Application;
using FluentValidation;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;

internal static class ModuloIdentidad
{
    private const int MaximoCuerpo = 8192;
    private sealed record Desafio(Guid DesafioId);

    public static void AgregarLimiteRegistro(this IServiceCollection servicios) => servicios.AddRateLimiter(opciones =>
    {
        opciones.OnRejected = (contexto, _) => new ValueTask(Results.Problem(statusCode: 429,
            title: "Demasiadas solicitudes.").ExecuteAsync(contexto.HttpContext));
        opciones.AddPolicy("registro", contexto => RateLimitPartition.GetFixedWindowLimiter(
            contexto.Connection.RemoteIpAddress?.ToString() ?? "local",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
        opciones.AddPolicy("acceso", contexto => RateLimitPartition.GetFixedWindowLimiter(
            contexto.Connection.RemoteIpAddress?.ToString() ?? "local",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    });

    public static void MapearIdentidad(this WebApplication app)
    {
        app.Use(async (contexto, siguiente) =>
        {
            if (contexto.Request.Path.StartsWithSegments("/api/identidad"))
            {
                contexto.Response.Headers.CacheControl = "no-store";
                if (contexto.Request.ContentLength > MaximoCuerpo)
                {
                    await Results.Problem(statusCode: 413, title: "El cuerpo supera el límite permitido.").ExecuteAsync(contexto);
                    return;
                }
                if (contexto.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limite)
                    limite.MaxRequestBodySize = MaximoCuerpo;
                else if (contexto.Request.ContentLength is null)
                {
                    // Algunos servidores no exponen el límite nativo para cuerpos sin Content-Length.
                    contexto.Request.EnableBuffering();
                    var buffer = new byte[MaximoCuerpo + 1];
                    var longitud = await contexto.Request.Body.ReadAtLeastAsync(buffer, buffer.Length,
                        throwOnEndOfStream: false, contexto.RequestAborted);
                    if (longitud > MaximoCuerpo)
                    {
                        await Results.Problem(statusCode: 413, title: "El cuerpo supera el límite permitido.").ExecuteAsync(contexto);
                        return;
                    }
                    contexto.Request.Body.Position = 0;
                }
            }
            await siguiente(contexto);
        });

        var grupo = app.MapGroup("/api/identidad").WithTags("Identidad").RequireRateLimiting("registro");
        grupo.MapPost("/registro", async (SolicitudRegistro entrada, HttpContext contexto, CancellationToken ct) =>
            await Validar(entrada, contexto, async () => Results.Json(new Desafio(await contexto.RequestServices
                .GetRequiredService<RegistrarUsuario>().Ejecutar(entrada, ct)), statusCode: 202), ct))
            .WithSummary("Registra una cuenta con correo y solicita un código.")
            .Produces<Desafio>(202).ProducesValidationProblem().ProducesProblem(429).ProducesProblem(413);
        grupo.MapPost("/correo/reenviar", async (SolicitudReenvio entrada, HttpContext contexto, CancellationToken ct) =>
            await Validar(entrada, contexto, async () => Results.Json(new Desafio(await contexto.RequestServices
                .GetRequiredService<ReenviarCodigo>().Ejecutar(entrada, ct)), statusCode: 202), ct))
            .WithSummary("Solicita otro código para el desafío del navegador.")
            .Produces<Desafio>(202).ProducesValidationProblem().ProducesProblem(429).ProducesProblem(413);
        grupo.MapPost("/correo/verificar", async (SolicitudVerificacion entrada, HttpContext contexto, CancellationToken ct) =>
            await Validar(entrada, contexto, async () => await contexto.RequestServices.GetRequiredService<VerificarCorreo>()
                .Ejecutar(entrada, ct) ? Results.NoContent() : Results.ValidationProblem(
                    new Dictionary<string, string[]> { ["codigo"] = ["El código o el desafío es inválido."] }), ct))
            .WithSummary("Verifica el correo con el desafío y el código recibido.")
            .Produces(204).ProducesValidationProblem().ProducesProblem(429).ProducesProblem(413);
    }

    internal static async Task<IResult> Validar<T>(T entrada, HttpContext contexto, Func<Task<IResult>> accion, CancellationToken ct)
    {
        var resultado = await contexto.RequestServices.GetRequiredService<IValidator<T>>().ValidateAsync(entrada, ct);
        if (resultado.IsValid)
            return await accion();
        return Results.ValidationProblem(resultado.Errors.GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()), title: "Revisa los campos indicados.");
    }
}
