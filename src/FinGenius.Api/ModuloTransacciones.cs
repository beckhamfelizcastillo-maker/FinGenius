using System.Security.Claims;
using FinGenius.Application;
using FinGenius.Domain;

internal static class ModuloTransacciones
{
    public static void MapearTransacciones(this WebApplication app)
    {
        var grupo = app.MapGroup("/api/transacciones").WithTags("Transacciones").RequireAuthorization();
        grupo.AddEndpointFilter(async (contexto, siguiente) =>
        {
            try
            {
                return await siguiente(contexto);
            }
            catch (ConflictoTransaccionException error)
            {
                return Results.Problem(statusCode: 409, title: error.Message);
            }
            catch (FechaAnteriorAperturaException error)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["fecha"] = [error.Message] },
                    title: "Revisa los campos indicados.");
            }
        });

        grupo.MapGet("/", async ([AsParameters] FiltrosTransaccion filtros, ClaimsPrincipal usuario,
            ConsultarTransacciones caso, CancellationToken ct) =>
            filtros.Validos() ? Results.Ok(await caso.Listar(Titular(usuario), filtros, ct))
                : Results.Problem(statusCode: 400, title: "Revisa los filtros y la paginación."))
            .Produces<PaginaTransacciones>().ProducesProblem(400).ProducesProblem(401);

        grupo.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal usuario, ConsultarTransacciones caso, CancellationToken ct) =>
            await caso.Obtener(Titular(usuario), id, ct) is { } vista ? Results.Ok(vista) : Results.NotFound())
            .Produces<VistaTransaccion>().ProducesProblem(404).ProducesProblem(401);

        grupo.MapGet("/{id:guid}/historial", async (Guid id, ClaimsPrincipal usuario, ConsultarTransacciones caso, CancellationToken ct) =>
            await caso.Historial(Titular(usuario), id, ct) is { } cambios ? Results.Ok(cambios) : Results.NotFound())
            .Produces<CambioTransaccion[]>().ProducesProblem(404).ProducesProblem(401);

        grupo.MapPost("/", async (DatosTransaccion entrada, HttpContext contexto, RegistrarTransaccion caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
                await caso.Ejecutar(Titular(contexto.User), entrada, ct) is { } vista
                    ? Results.Created($"/api/transacciones/{vista.Id}", vista) : Results.NotFound(), ct))
            .Produces<VistaTransaccion>(201).ProducesValidationProblem().ProducesProblem(404).ProducesProblem(409);

        grupo.MapPut("/{id:guid}", async (Guid id, DatosTransaccion entrada, HttpContext contexto, EditarTransaccion caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
                await caso.Ejecutar(Titular(contexto.User), id, entrada, ct) is { } vista
                    ? Results.Ok(vista) : Results.NotFound(), ct))
            .Produces<VistaTransaccion>().ProducesValidationProblem().ProducesProblem(404).ProducesProblem(409);

        grupo.MapPost("/{id:guid}/confirmar", async (Guid id, ClaimsPrincipal usuario, ConfirmarTransaccion caso, CancellationToken ct) =>
            await caso.Ejecutar(Titular(usuario), id, ct) is { } vista ? Results.Ok(vista) : Results.NotFound())
            .Produces<VistaTransaccion>().ProducesProblem(404).ProducesProblem(409);

        grupo.MapPost("/{id:guid}/anular", async (Guid id, Anulacion entrada, HttpContext contexto, AnularTransaccion caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
                await caso.Ejecutar(Titular(contexto.User), id, entrada.Motivo, ct)
                    ? Results.NoContent() : Results.NotFound(), ct))
            .Produces(204).ProducesValidationProblem().ProducesProblem(404).ProducesProblem(409);
    }

    private static Guid Titular(ClaimsPrincipal usuario) => Guid.Parse(usuario.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
