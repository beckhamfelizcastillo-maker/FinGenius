using System.Security.Claims;
using FinGenius.Application;

internal static class ModuloCuentas
{
    public static void MapearCuentas(this WebApplication app)
    {
        var grupo = app.MapGroup("/api/cuentas").WithTags("Cuentas").RequireAuthorization();
        grupo.AddEndpointFilter(async (contexto, siguiente) =>
        {
            try
            {
                return await siguiente(contexto);
            }
            catch (ConflictoCuentaException)
            {
                return Results.Problem(statusCode: 409, title: "La cuenta cambió. Vuelve a consultarla.");
            }
        });

        grupo.MapGet("/", async (bool? incluirArchivadas, ClaimsPrincipal usuario, ConsultarCuentas caso, CancellationToken ct) =>
            Results.Ok(await caso.Listar(Titular(usuario), incluirArchivadas ?? false, ct)))
            .Produces<VistaCuenta[]>().ProducesProblem(401);

        grupo.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal usuario, ConsultarCuentas caso, CancellationToken ct) =>
            await caso.Obtener(Titular(usuario), id, ct) is { } cuenta ? Results.Ok(cuenta) : Results.NotFound())
            .Produces<VistaCuenta>().ProducesProblem(404).ProducesProblem(401);

        grupo.MapPost("/", async (SolicitudCuenta entrada, HttpContext contexto, CrearCuenta caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
                await caso.Ejecutar(Titular(contexto.User), entrada.Datos(), ct) is { } cuenta
                    ? Results.Created($"/api/cuentas/{cuenta.Id}", cuenta)
                    : Results.Problem(statusCode: 409, title: "El plan gratuito admite hasta 15 cuentas activas."), ct))
            .Produces<VistaCuenta>(201).ProducesValidationProblem().ProducesProblem(409).ProducesProblem(401);

        grupo.MapPut("/{id:guid}", async (Guid id, SolicitudCuenta entrada, HttpContext contexto, EditarCuenta caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
                await caso.Ejecutar(Titular(contexto.User), id, entrada.Datos(), ct) is { } cuenta
                    ? Results.Ok(cuenta) : Results.NotFound(), ct))
            .Produces<VistaCuenta>().ProducesValidationProblem().ProducesProblem(404).ProducesProblem(409).ProducesProblem(401);

        grupo.MapPost("/{id:guid}/archivar", async (Guid id, ClaimsPrincipal usuario, ArchivarCuenta caso, CancellationToken ct) =>
            await caso.Ejecutar(Titular(usuario), id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(204).ProducesProblem(404).ProducesProblem(409).ProducesProblem(401);
    }

    private static Guid Titular(ClaimsPrincipal usuario) => Guid.Parse(usuario.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
