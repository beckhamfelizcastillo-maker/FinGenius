using FinGenius.Domain;

namespace FinGenius.Application;

public sealed class Categorias(IRepositorioCatalogo repo)
{
    public async Task<VistaCategoria?> Obtener(Guid titular, Guid id, CancellationToken ct) =>
        await repo.CategoriaVisible(titular, id, ct) is { } categoria ? VistaCategoria.De(categoria) : null;

    public async Task<VistaCategoria[]> Listar(Guid titular, bool incluirInactivas, CancellationToken ct) =>
        [.. (await repo.Categorias(titular, incluirInactivas, ct)).Select(VistaCategoria.De)];

    public Task<VistaCategoria> Crear(Guid titular, SolicitudCategoria entrada, CancellationToken ct) =>
        repo.Modificar(titular, async () =>
        {
            var visibles = await repo.Categorias(titular, false, ct);
            ValidarPadre(visibles, entrada, null);
            var categoria = new Categoria(titular, entrada.Nombre, entrada.Tipo, entrada.CategoriaPadreId);
            repo.Registrar(categoria, null, "crear");
            return VistaCategoria.De(categoria);
        }, ct);

    public Task<VistaCategoria?> Editar(Guid titular, Guid id, SolicitudCategoria entrada, CancellationToken ct) =>
        repo.Modificar<VistaCategoria?>(titular, async () =>
        {
            var visibles = await repo.Categorias(titular, true, ct);
            var categoria = visibles.SingleOrDefault(c => c.Id == id && c.UsuarioId == titular && c.Activa);
            if (categoria is null)
                return null;
            if (categoria.Tipo != entrada.Tipo && visibles.Any(c =>
                (c.Activa && c.CategoriaPadreId == id) || c.ReasignarAId == id))
                throw new ConflictoCatalogoException("La categoría tiene subcategorías activas o reasignaciones.");
            if (categoria.Tipo != entrada.Tipo && await repo.TieneMovimientos(id, ct))
                throw new ConflictoCatalogoException("La categoría ya tiene movimientos registrados.");
            ValidarPadre(visibles, entrada, id);
            var anterior = VistaCategoria.De(categoria);
            categoria.Actualizar(entrada.Nombre, entrada.Tipo, entrada.CategoriaPadreId);
            var actual = VistaCategoria.De(categoria);
            if (anterior != actual)
                repo.Registrar(categoria, anterior, "editar");
            return actual;
        }, ct);

    public Task<bool> Desactivar(Guid titular, Guid id, Guid? destinoId, CancellationToken ct) =>
        repo.Modificar(titular, async () =>
        {
            var visibles = await repo.Categorias(titular, true, ct);
            var categoria = visibles.SingleOrDefault(c => c.Id == id && c.UsuarioId == titular);
            if (categoria is null)
                return false;
            if (!categoria.Activa)
            {
                if (categoria.ReasignarAId != destinoId)
                    throw new ConflictoCatalogoException("La categoría ya se desactivó con otro destino.");
                return true;
            }
            if (visibles.Any(c => c.Activa && c.CategoriaPadreId == id))
                throw new ConflictoCatalogoException("Mueve o desactiva las subcategorías activas primero.");
            if (destinoId.HasValue && !visibles.Any(c => c.Id == destinoId && c.Id != id &&
                c.Activa && c.Tipo == categoria.Tipo))
                throw new ConflictoCatalogoException("Selecciona otra categoría activa del mismo tipo.");

            var anterior = VistaCategoria.De(categoria);
            if (destinoId is Guid destino)
                await repo.Reasignar(titular, id, destino, ct);
            categoria.Desactivar(destinoId);
            repo.Registrar(categoria, anterior, "desactivar");
            return true;
        }, ct);

    private static void ValidarPadre(Categoria[] visibles, SolicitudCategoria entrada, Guid? id)
    {
        if (entrada.CategoriaPadreId is null)
            return;

        var porId = visibles.ToDictionary(c => c.Id);
        var visitadas = new HashSet<Guid>();
        var padreId = entrada.CategoriaPadreId;
        while (padreId is Guid actual)
        {
            if (actual == id || !visitadas.Add(actual))
                throw new ConflictoCatalogoException("La jerarquía no puede formar un ciclo.");
            if (!porId.TryGetValue(actual, out var padre) || !padre.Activa || padre.Tipo != entrada.Tipo)
                throw new ConflictoCatalogoException("Selecciona una categoría padre activa del mismo tipo.");
            padreId = padre.CategoriaPadreId;
        }
    }
}
