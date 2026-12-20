namespace FinGenius.Domain;

public sealed class Etiqueta
{
    private Etiqueta() { }

    public Etiqueta(Guid usuarioId, string nombre)
    {
        UsuarioId = Validacion.Identificador(usuarioId);
        Renombrar(nombre);
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UsuarioId { get; private set; }
    public string Nombre { get; private set; } = null!;
    public bool Activa { get; private set; } = true;

    public void Renombrar(string nombre)
    {
        if (!Activa)
            throw new InvalidOperationException("La etiqueta está archivada.");
        Nombre = NombreCatalogo.Normalizar(nombre);
    }

    public void Archivar() => Activa = false;
}
