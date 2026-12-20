namespace FinGenius.Domain;

public sealed class RegistroHistorial
{
    private RegistroHistorial() { }

    public RegistroHistorial(CuentaFinanciera cuenta, string accion, string cambio, TimeProvider reloj)
    {
        CuentaId = cuenta.Id;
        AutorId = cuenta.UsuarioId;
        Accion = Validacion.Texto(accion, 30);
        Cambio = cambio;
        Fecha = reloj.GetUtcNow();
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid AutorId { get; private set; }
    public Guid CuentaId { get; private set; }
    public string Accion { get; private set; } = null!;
    public string Cambio { get; private set; } = null!;
    public DateTimeOffset Fecha { get; private set; }
}
