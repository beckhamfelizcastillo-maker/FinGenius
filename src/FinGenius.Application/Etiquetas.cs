using FinGenius.Domain;

namespace FinGenius.Application;

public sealed class Etiquetas(IRepositorioCatalogo repo)
{
    public async Task<VistaEtiqueta?> Obtener(Guid titular, Guid id, CancellationToken ct) =>
        await repo.EtiquetaPropia(titular, id, ct) is { Activa: true } etiqueta ? VistaEtiqueta.De(etiqueta) : null;

    public async Task<VistaEtiqueta[]> Listar(Guid titular, bool incluirArchivadas, CancellationToken ct) =>
        [.. (await repo.Etiquetas(titular, incluirArchivadas, ct)).Select(VistaEtiqueta.De)];

    public Task<VistaEtiqueta> Crear(Guid titular, string nombre, CancellationToken ct) =>
        repo.Modificar(titular, () =>
        {
            var etiqueta = new Etiqueta(titular, nombre);
            repo.Registrar(etiqueta, null, "crear");
            return Task.FromResult(VistaEtiqueta.De(etiqueta));
        }, ct);

    public Task<VistaEtiqueta?> Renombrar(Guid titular, Guid id, string nombre, CancellationToken ct) =>
        repo.Modificar<VistaEtiqueta?>(titular, async () =>
        {
            var etiqueta = await repo.EtiquetaPropia(titular, id, ct);
            if (etiqueta is not { Activa: true })
                return null;
            var anterior = VistaEtiqueta.De(etiqueta);
            etiqueta.Renombrar(nombre);
            if (anterior.Nombre != etiqueta.Nombre)
                repo.Registrar(etiqueta, anterior, "renombrar");
            return VistaEtiqueta.De(etiqueta);
        }, ct);

    public Task<bool> Archivar(Guid titular, Guid id, CancellationToken ct) =>
        repo.Modificar(titular, async () =>
        {
            var etiqueta = await repo.EtiquetaPropia(titular, id, ct);
            if (etiqueta is null)
                return false;
            if (etiqueta.Activa)
            {
                var anterior = VistaEtiqueta.De(etiqueta);
                etiqueta.Archivar();
                repo.Registrar(etiqueta, anterior, "archivar");
            }
            return true;
        }, ct);
}
