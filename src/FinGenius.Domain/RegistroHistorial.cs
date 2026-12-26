namespace FinGenius.Domain;

public sealed class RegistroHistorial
{
    private RegistroHistorial() { }

    private RegistroHistorial(Guid autor, string accion, string cambio, TimeProvider reloj)
    {
        AutorId = Validacion.Identificador(autor);
        Accion = Validacion.Texto(accion, 30);
        Cambio = cambio;
        Fecha = reloj.GetUtcNow();
    }

    public RegistroHistorial(CuentaFinanciera cuenta, string accion, string cambio, TimeProvider reloj)
        : this(cuenta.UsuarioId, accion, cambio, reloj) => CuentaId = cuenta.Id;

    public RegistroHistorial(Categoria categoria, string accion, string cambio, TimeProvider reloj)
        : this(categoria.UsuarioId ?? throw new InvalidOperationException("La categoría es del sistema."),
            accion, cambio, reloj) => CategoriaId = categoria.Id;

    public RegistroHistorial(Etiqueta etiqueta, string accion, string cambio, TimeProvider reloj)
        : this(etiqueta.UsuarioId, accion, cambio, reloj) => EtiquetaId = etiqueta.Id;

    public RegistroHistorial(Transaccion transaccion, Guid autor, string accion, string cambio, TimeProvider reloj)
        : this(autor, accion, cambio, reloj) => TransaccionId = transaccion.Id;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid AutorId { get; private set; }
    public Guid? CuentaId { get; private set; }
    public Guid? CategoriaId { get; private set; }
    public Guid? EtiquetaId { get; private set; }
    public Guid? TransaccionId { get; private set; }
    public string Accion { get; private set; } = null!;
    public string Cambio { get; private set; } = null!;
    public DateTimeOffset Fecha { get; private set; }
}
