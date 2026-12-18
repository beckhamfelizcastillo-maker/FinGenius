namespace FinGenius.Domain;

public sealed class Auditoria
{
    private Auditoria() { }

    public Auditoria(string accion, string objeto, TimeProvider reloj, Guid? administradorId = null,
        Guid? actorUsuarioId = null, Guid? usuarioAfectadoId = null, string? referenciaObjeto = null,
        string? motivo = null)
    {
        Id = Guid.NewGuid();
        AdministradorId = administradorId.HasValue ? Validacion.Identificador(administradorId.Value) : null;
        ActorUsuarioId = actorUsuarioId.HasValue ? Validacion.Identificador(actorUsuarioId.Value) : null;
        UsuarioAfectadoId = usuarioAfectadoId.HasValue ? Validacion.Identificador(usuarioAfectadoId.Value) : null;
        Accion = Validacion.Texto(accion, 50);
        Objeto = Validacion.Texto(objeto, 80);
        ReferenciaObjeto = Validacion.Opcional(referenciaObjeto, 90);
        Fecha = reloj.GetUtcNow();
        Motivo = motivo;
    }

    public Guid Id { get; private set; }
    public Guid? AdministradorId { get; private set; }
    public Guid? ActorUsuarioId { get; private set; }
    public Guid? UsuarioAfectadoId { get; private set; }
    public string Accion { get; private set; } = null!;
    public string Objeto { get; private set; } = null!;
    public string? ReferenciaObjeto { get; private set; }
    public string? Motivo { get; private set; }
    public DateTimeOffset Fecha { get; private set; }
}
