using System.Net.Mail;

namespace FinGenius.Application;

public sealed class MensajeCorreo
{
    public MensajeCorreo(string destinatario, string asunto, string texto, string html)
    {
        if (!EsDireccionValida(destinatario))
            throw new ArgumentException("Se requiere una dirección de correo individual.", nameof(destinatario));
        ArgumentException.ThrowIfNullOrWhiteSpace(asunto);
        if (asunto.Any(char.IsControl))
            throw new ArgumentException("El asunto contiene caracteres de control.", nameof(asunto));
        ArgumentException.ThrowIfNullOrWhiteSpace(texto);
        ArgumentException.ThrowIfNullOrWhiteSpace(html);
        Destinatario = destinatario;
        Asunto = asunto;
        Texto = texto;
        Html = html;
    }

    public string Destinatario { get; }
    public string Asunto { get; }
    public string Texto { get; }
    public string Html { get; }

    public static bool EsDireccionValida(string? direccion) =>
        !string.IsNullOrWhiteSpace(direccion) && !direccion.Any(char.IsControl)
        && MailAddress.TryCreate(direccion, out var buzon) && buzon.Address == direccion;
}
