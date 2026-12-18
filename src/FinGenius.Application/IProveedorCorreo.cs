namespace FinGenius.Application;

public interface IProveedorCorreo
{
    Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken);
}
