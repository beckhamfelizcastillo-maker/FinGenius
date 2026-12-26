namespace FinGenius.Domain;

public sealed class Categoria
{
    private Categoria() { }

    public Categoria(Guid usuarioId, string nombre, string tipo, Guid? categoriaPadreId = null)
    {
        UsuarioId = Validacion.Identificador(usuarioId);
        Actualizar(nombre, tipo, categoriaPadreId);
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? UsuarioId { get; private set; }
    public string Nombre { get; private set; } = null!;
    public string Tipo { get; private set; } = null!;
    public Guid? CategoriaPadreId { get; private set; }
    public Guid? ReasignarAId { get; private set; }
    public bool Activa { get; private set; } = true;

    public static bool TipoValido(string tipo) => tipo is "ingreso" or "gasto";

    public void Actualizar(string nombre, string tipo, Guid? categoriaPadreId)
    {
        if (!Activa || UsuarioId is null)
            throw new InvalidOperationException("Solo se pueden editar categorías propias activas.");
        if (!TipoValido(tipo))
            throw new ArgumentException("Tipo de categoría inválido.", nameof(tipo));
        if (categoriaPadreId == Id || categoriaPadreId == Guid.Empty)
            throw new ArgumentException("Categoría padre inválida.", nameof(categoriaPadreId));
        Nombre = NombreCatalogo.Normalizar(nombre);
        Tipo = tipo;
        CategoriaPadreId = categoriaPadreId;
    }

    public void Desactivar(Guid? reasignarAId)
    {
        if (UsuarioId is null || !Activa)
            throw new InvalidOperationException("Solo se pueden desactivar categorías propias activas.");
        if (reasignarAId == Id || reasignarAId == Guid.Empty)
            throw new ArgumentException("Destino inválido.", nameof(reasignarAId));
        ReasignarAId = reasignarAId;
        Activa = false;
    }
}

public static class NombreCatalogo
{
    public static bool EsValido(string? nombre) =>
        !string.IsNullOrWhiteSpace(nombre) && !nombre.Any(char.IsControl) &&
        nombre.Trim().EnumerateRunes().Take(81).Count() <= 80;

    internal static string Normalizar(string nombre) => EsValido(nombre)
        ? nombre.Trim() : throw new ArgumentException("Nombre inválido.", nameof(nombre));
}
