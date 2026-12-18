using FinGenius.Application;
using FluentValidation;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace FinGenius.Infrastructure;

public sealed class TrabajosAcceso(EnviarAvisosAcceso avisos, IHostApplicationLifetime vida)
{
    public Task Bloqueo(Guid usuario) => avisos.Bloqueo(usuario, vida.ApplicationStopping);
    public Task Desbloqueo(Guid usuario) => avisos.Desbloqueo(usuario, vida.ApplicationStopping);
    public Task DispositivoNuevo(Guid usuario, Guid sesion) => avisos.DispositivoNuevo(usuario, sesion, vida.ApplicationStopping);
}

internal sealed class ColaAcceso(IBackgroundJobClient cliente) : IColaAcceso
{
    public void Bloqueo(Guid usuario) => cliente.Enqueue<TrabajosAcceso>(t => t.Bloqueo(usuario));
    public void Desbloqueo(Guid usuario) => cliente.Enqueue<TrabajosAcceso>(t => t.Desbloqueo(usuario));
    public void DispositivoNuevo(Guid usuario, Guid sesion) =>
        cliente.Enqueue<TrabajosAcceso>(t => t.DispositivoNuevo(usuario, sesion));
}

public static class RegistroAcceso
{
    public static void AgregarAccesoApi(this IServiceCollection servicios)
    {
        AgregarComun(servicios);
        servicios.AddSingleton<IServicioMfa, ServicioMfa>();
        servicios.AddSingleton<IProteccionDispositivo, ProteccionDispositivo>();
        servicios.AddSingleton<IValidator<SolicitudLogin>, ValidadorLogin>();
        servicios.AddSingleton<IValidator<SolicitudConfirmarMfa>, ValidadorConfirmarMfa>();
        servicios.AddSingleton<IValidator<SolicitudVerificarMfa>, ValidadorVerificarMfa>();
        servicios.AddScoped<BloqueoCuenta>();
        servicios.AddScoped<AperturaSesion>();
        servicios.AddScoped<ContinuacionAcceso>();
        servicios.AddScoped<IniciarSesion>();
        servicios.AddScoped<EntrarConGoogle>();
        servicios.AddScoped<ConfigurarMfa>();
        servicios.AddScoped<ConfirmarMfa>();
        servicios.AddScoped<VerificarMfa>();
        servicios.AddScoped<ValidarSesion>();
        servicios.AddScoped<CerrarSesion>();
    }

    public static void AgregarAccesoWorker(this IServiceCollection servicios)
    {
        AgregarComun(servicios);
        servicios.AddScoped<EnviarAvisosAcceso>();
        servicios.AddScoped<TrabajosAcceso>();
        servicios.AddScoped<DesbloquearCuenta>();
    }

    private static void AgregarComun(IServiceCollection servicios)
    {
        servicios.TryAddScoped<IPersistenciaAcceso, PersistenciaAcceso>();
        servicios.TryAddScoped<IColaAcceso, ColaAcceso>();
    }
}
