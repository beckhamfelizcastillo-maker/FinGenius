using FinGenius.Application;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FinGenius.Infrastructure;

public sealed class OpcionesCorreo
{
    public string Host { get; set; } = "";
    public int Puerto { get; set; }
    public string Remitente { get; set; } = "";
    public SecureSocketOptions Seguridad { get; set; } = SecureSocketOptions.StartTls;
    public string? Usuario { get; set; }
    public string? Contrasena { get; set; }
}

public static class RegistroCorreo
{
    public static void AgregarCorreo(this IServiceCollection servicios, IConfiguration configuracion, IHostEnvironment entorno)
    {
        servicios.AddOptions<OpcionesCorreo>().Bind(configuracion.GetSection("Correo"))
            .Validate(o => Uri.CheckHostName(o.Host) != UriHostNameType.Unknown, "Correo:Host debe ser un host SMTP válido.")
            .Validate(o => o.Puerto is >= 1 and <= 65535, "Correo:Puerto debe estar entre 1 y 65535.")
            .Validate(o => MensajeCorreo.EsDireccionValida(o.Remitente), "Correo:Remitente debe ser una dirección individual válida.")
            .Validate(o => o.Seguridad is SecureSocketOptions.StartTls or SecureSocketOptions.SslOnConnect
                || (o.Seguridad == SecureSocketOptions.None && entorno.IsDevelopment()),
                "Correo:Seguridad requiere TLS (StartTls o SslOnConnect). None solo se admite en Development.")
            .Validate(o => (string.IsNullOrEmpty(o.Usuario) && string.IsNullOrEmpty(o.Contrasena))
                || (!string.IsNullOrWhiteSpace(o.Usuario) && !string.IsNullOrEmpty(o.Contrasena)),
                "Configura conjuntamente Correo:Usuario y Correo:Contrasena.")
            .ValidateOnStart();
        servicios.AddTransient<IProveedorCorreo, ProveedorCorreoSmtp>();
    }
}
