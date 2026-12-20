using FinGenius.Domain;
using FluentValidation;

namespace FinGenius.Application;

public sealed record SolicitudCategoria(string Nombre, string Tipo, Guid? CategoriaPadreId = null);
public sealed record SolicitudEtiqueta(string Nombre);
public sealed record DesactivacionCategoria(Guid? ReasignarAId = null);

public sealed record VistaCategoria(Guid Id, string Nombre, string Tipo, Guid? CategoriaPadreId,
    bool EsSistema, bool Activa, Guid? ReasignarAId)
{
    public static VistaCategoria De(Categoria c) =>
        new(c.Id, c.Nombre, c.Tipo, c.CategoriaPadreId, c.UsuarioId is null, c.Activa, c.ReasignarAId);
}

public sealed record VistaEtiqueta(Guid Id, string Nombre, bool Activa)
{
    public static VistaEtiqueta De(Etiqueta e) => new(e.Id, e.Nombre, e.Activa);
}

public sealed class ValidadorCategoria : AbstractValidator<SolicitudCategoria>
{
    public ValidadorCategoria()
    {
        RuleFor(x => x.Nombre).Must(NombreCatalogo.EsValido).WithMessage("Indica un nombre de 1 a 80 caracteres.");
        RuleFor(x => x.Tipo).Must(Categoria.TipoValido).WithMessage("El tipo debe ser ingreso o gasto.");
    }
}

public sealed class ValidadorEtiqueta : AbstractValidator<SolicitudEtiqueta>
{
    public ValidadorEtiqueta() =>
        RuleFor(x => x.Nombre).Must(NombreCatalogo.EsValido).WithMessage("Indica un nombre de 1 a 80 caracteres.");
}

public sealed class ConflictoCatalogoException(string mensaje) : Exception(mensaje);

public interface IRepositorioCatalogo
{
    Task<Categoria[]> Categorias(Guid titular, bool incluirInactivas, CancellationToken ct);
    Task<Categoria?> CategoriaVisible(Guid titular, Guid id, CancellationToken ct);
    Task<Etiqueta[]> Etiquetas(Guid titular, bool incluirArchivadas, CancellationToken ct);
    Task<Etiqueta?> EtiquetaPropia(Guid titular, Guid id, CancellationToken ct);
    Task<T> Modificar<T>(Guid titular, Func<Task<T>> operacion, CancellationToken ct);
    Task<bool> TieneMovimientos(Guid categoriaId, CancellationToken ct);
    Task Reasignar(Guid titular, Guid categoriaId, Guid destino, CancellationToken ct);
    void Registrar(Categoria categoria, VistaCategoria? anterior, string accion);
    void Registrar(Etiqueta etiqueta, VistaEtiqueta? anterior, string accion);
}
