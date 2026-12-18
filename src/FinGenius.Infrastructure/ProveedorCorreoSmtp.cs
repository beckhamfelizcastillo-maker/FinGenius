using FinGenius.Application;
using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace FinGenius.Infrastructure;

internal sealed class ProveedorCorreoSmtp(IOptions<OpcionesCorreo> opciones) : IProveedorCorreo
{
    public async Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken)
    {
        var smtp = opciones.Value;
        using var correo = new MimeMessage();
        correo.From.Add(new MailboxAddress("", smtp.Remitente));
        correo.To.Add(new MailboxAddress("", mensaje.Destinatario));
        correo.Subject = mensaje.Asunto;
        correo.Body = new BodyBuilder { TextBody = mensaje.Texto, HtmlBody = mensaje.Html }.ToMessageBody();

        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(30));
        using var cliente = new SmtpClient();
        try
        {
            await cliente.ConnectAsync(smtp.Host, smtp.Puerto, smtp.Seguridad, plazo.Token);
            if (smtp.Usuario is { Length: > 0 } && smtp.Contrasena is { Length: > 0 })
                await cliente.AuthenticateAsync(smtp.Usuario, smtp.Contrasena, plazo.Token);
            await cliente.SendAsync(correo, plazo.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Se agotó el plazo de envío SMTP.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // El servidor puede incluir la dirección o el contenido en su respuesta: solo se conserva el tipo y el código.
            var codigo = ex is SmtpCommandException comando ? $" {(int)comando.StatusCode}" : "";
            throw new InvalidOperationException($"Falló el envío SMTP ({ex.GetType().Name}{codigo}).");
        }

        try
        {
            await cliente.DisconnectAsync(true, plazo.Token);
        }
        catch (Exception)
        {
            // El correo ya fue aceptado: fallar aquí haría que el trabajo lo enviara otra vez.
        }
    }
}
