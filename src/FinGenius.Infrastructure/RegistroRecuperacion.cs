using FinGenius.Application;
using FluentValidation;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FinGenius.Infrastructure;

public sealed class TrabajosRecuperacion(EnviarRecuperacion enlace, EnviarAvisosAcceso avisos, IHostApplicationLifetime vida)
{
    public Task Enlace(Guid usuario, Guid token) => enlace.Ejecutar(usuario, token, vida.ApplicationStopping);
    public Task ContrasenaCambiada(Guid usuario, Guid token) => avisos.ContrasenaCambiada(usuario, token, vida.ApplicationStopping);
}

internal sealed class ColaRecuperacion(IBackgroundJobClient cliente) : IColaRecuperacion
{
    public void Enlace(Guid usuario, Guid token) => cliente.Enqueue<TrabajosRecuperacion>(t => t.Enlace(usuario, token));
    public void ContrasenaCambiada(Guid usuario, Guid token) => cliente.Enqueue<TrabajosRecuperacion>(t => t.ContrasenaCambiada(usuario, token));
}

public static class RegistroRecuperacion
{
    public static void AgregarRecuperacionApi(this IServiceCollection servicios)
    {
        servicios.AddSingleton<IValidator<SolicitudRecuperacion>, ValidadorRecuperacion>();
        servicios.AddSingleton<IValidator<SolicitudNuevaContrasena>, ValidadorNuevaContrasena>();
        servicios.AddScoped<IColaRecuperacion, ColaRecuperacion>();
        servicios.AddScoped<SolicitarRecuperacion>();
        servicios.AddScoped<ConfirmarRecuperacion>();
    }

    public static void AgregarRecuperacionWorker(this IServiceCollection servicios, IConfiguration configuracion, IHostEnvironment entorno)
    {
        servicios.AddSingleton(new EnlacesWeb(Origen(configuracion["Identidad:OrigenWeb"], entorno.IsDevelopment())));
        servicios.AddScoped<EnviarRecuperacion>();
        servicios.AddScoped<TrabajosRecuperacion>();
    }

    internal static string Origen(string? valor, bool desarrollo) =>
        Uri.TryCreate(valor, UriKind.Absolute, out var uri) && uri.PathAndQuery == "/" && uri.Fragment.Length == 0 && uri.UserInfo.Length == 0 &&
        (uri.Scheme == Uri.UriSchemeHttps || (desarrollo && uri is { Scheme: "http", IsLoopback: true }))
            ? uri.GetLeftPart(UriPartial.Authority)
            : throw new InvalidOperationException("Identidad:OrigenWeb debe ser el origen https de la web, sin ruta.");
}
