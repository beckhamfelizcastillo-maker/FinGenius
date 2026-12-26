using System.Security.Claims;
using FinGenius.Application;

internal static class ModuloCatalogo
{
    public static void MapearCatalogo(this WebApplication app)
    {
        var categorias = Grupo(app, "/api/categorias", "Categorías");
        categorias.MapGet("/", async (bool? incluirInactivas, ClaimsPrincipal usuario, Categorias caso, CancellationToken ct) =>
            Results.Ok(await caso.Listar(Titular(usuario), incluirInactivas ?? false, ct)))
            .Produces<VistaCategoria[]>();

        categorias.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal usuario, Categorias caso, CancellationToken ct) =>
            await caso.Obtener(Titular(usuario), id, ct) is { } vista
                ? Results.Ok(vista) : Results.NotFound())
            .Produces<VistaCategoria>().ProducesProblem(404);

        categorias.MapPost("/", async (SolicitudCategoria entrada, HttpContext contexto, Categorias caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
            {
                var vista = await caso.Crear(Titular(contexto.User), entrada, ct);
                return Results.Created($"/api/categorias/{vista.Id}", vista);
            }, ct)).Produces<VistaCategoria>(201).ProducesValidationProblem().ProducesProblem(409);

        categorias.MapPut("/{id:guid}", async (Guid id, SolicitudCategoria entrada, HttpContext contexto, Categorias caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
                await caso.Editar(Titular(contexto.User), id, entrada, ct) is { } vista
                    ? Results.Ok(vista) : Results.NotFound(), ct))
            .Produces<VistaCategoria>().ProducesValidationProblem().ProducesProblem(404).ProducesProblem(409);

        categorias.MapPost("/{id:guid}/desactivar", async (Guid id, DesactivacionCategoria entrada, ClaimsPrincipal usuario,
            Categorias caso, CancellationToken ct) =>
            await caso.Desactivar(Titular(usuario), id, entrada.ReasignarAId, ct)
                ? Results.NoContent() : Results.NotFound())
            .Produces(204).ProducesProblem(404).ProducesProblem(409);

        var etiquetas = Grupo(app, "/api/etiquetas", "Etiquetas");
        etiquetas.MapGet("/", async (bool? incluirArchivadas, ClaimsPrincipal usuario, Etiquetas caso, CancellationToken ct) =>
            Results.Ok(await caso.Listar(Titular(usuario), incluirArchivadas ?? false, ct)))
            .Produces<VistaEtiqueta[]>();

        etiquetas.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal usuario, Etiquetas caso, CancellationToken ct) =>
            await caso.Obtener(Titular(usuario), id, ct) is { } vista
                ? Results.Ok(vista) : Results.NotFound())
            .Produces<VistaEtiqueta>().ProducesProblem(404);

        etiquetas.MapPost("/", async (SolicitudEtiqueta entrada, HttpContext contexto, Etiquetas caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
            {
                var vista = await caso.Crear(Titular(contexto.User), entrada.Nombre, ct);
                return Results.Created($"/api/etiquetas/{vista.Id}", vista);
            }, ct)).Produces<VistaEtiqueta>(201).ProducesValidationProblem().ProducesProblem(409);

        etiquetas.MapPut("/{id:guid}", async (Guid id, SolicitudEtiqueta entrada, HttpContext contexto, Etiquetas caso, CancellationToken ct) =>
            await ModuloIdentidad.Validar(entrada, contexto, async () =>
                await caso.Renombrar(Titular(contexto.User), id, entrada.Nombre, ct) is { } vista
                    ? Results.Ok(vista) : Results.NotFound(), ct))
            .Produces<VistaEtiqueta>().ProducesValidationProblem().ProducesProblem(404).ProducesProblem(409);

        etiquetas.MapPost("/{id:guid}/archivar", async (Guid id, ClaimsPrincipal usuario, Etiquetas caso, CancellationToken ct) =>
            await caso.Archivar(Titular(usuario), id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(204).ProducesProblem(404);
    }

    private static RouteGroupBuilder Grupo(WebApplication app, string ruta, string nombre)
    {
        var grupo = app.MapGroup(ruta).WithTags(nombre).RequireAuthorization();
        grupo.AddEndpointFilter(async (contexto, siguiente) =>
        {
            try
            {
                return await siguiente(contexto);
            }
            catch (ConflictoCatalogoException error)
            {
                return Results.Problem(statusCode: 409, title: error.Message);
            }
        });
        return grupo;
    }

    private static Guid Titular(ClaimsPrincipal usuario) => Guid.Parse(usuario.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
