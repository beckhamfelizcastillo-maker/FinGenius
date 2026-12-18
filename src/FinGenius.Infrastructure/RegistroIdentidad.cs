using FinGenius.Application;
using FluentValidation;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace FinGenius.Infrastructure;

public sealed class TrabajosRegistro(EnviarCodigo codigo, EnviarAvisoCuentaExistente aviso, IHostApplicationLifetime vida)
{
    public Task EnviarCodigo(Guid usuario, Guid desafio) => codigo.Ejecutar(usuario, desafio, vida.ApplicationStopping);
    public Task EnviarAviso(Guid usuario) => aviso.Ejecutar(usuario, vida.ApplicationStopping);
}

internal sealed class ColaRegistro(IBackgroundJobClient cliente) : IColaRegistro
{
    public void Codigo(Guid usuario, Guid desafio) =>
        cliente.Enqueue<TrabajosRegistro>(t => t.EnviarCodigo(usuario, desafio));
    public void Aviso(Guid usuario) =>
        cliente.Enqueue<TrabajosRegistro>(t => t.EnviarAviso(usuario));
}

public static class RegistroIdentidad
{
    public static void AgregarIdentidad(this IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AddOptions<OpcionesIdentidad>().Bind(configuracion.GetSection("Identidad"))
            .Validate(o => o.ClaveValida(), "Identidad:ClaveCodigos debe contener al menos 32 bytes en base64.")
            .Validate(o => o.MinimoContrasena is >= 8 and <= 128, "Identidad:MinimoContrasena debe estar entre 8 y 128.")
            .ValidateOnStart();
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddSingleton<IHashContrasena, HashContrasena>();
        servicios.AddSingleton<ICodigosCorreo, CodigosCorreo>();
        servicios.AddScoped<IPersistenciaRegistro, PersistenciaRegistro>();
    }

    public static void AgregarRegistroApi(this IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AgregarIdentidad(configuracion);
        servicios.AgregarClienteTrabajos(configuracion, typeof(TrabajosRegistro), typeof(TrabajosAcceso), typeof(TrabajosRecuperacion));
        servicios.AddSingleton(sp => new PoliticaContrasena(sp.GetRequiredService<IOptions<OpcionesIdentidad>>().Value.MinimoContrasena));
        servicios.AddSingleton<IValidator<SolicitudRegistro>, ValidadorRegistro>();
        servicios.AddSingleton<IValidator<SolicitudReenvio>, ValidadorReenvio>();
        servicios.AddSingleton<IValidator<SolicitudVerificacion>, ValidadorVerificacion>();
        servicios.AddScoped<IColaRegistro, ColaRegistro>();
        servicios.AddScoped<DesafiosCorreo>();
        servicios.AddScoped<RegistrarUsuario>();
        servicios.AddScoped<ReenviarCodigo>();
        servicios.AddScoped<VerificarCorreo>();
    }

    public static void AgregarRegistroWorker(this IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AgregarIdentidad(configuracion);
        servicios.AddScoped<EnviarCodigo>();
        servicios.AddScoped<EnviarAvisoCuentaExistente>();
        servicios.AddScoped<TrabajosRegistro>();
        servicios.AgregarServidorTrabajos(configuracion, typeof(TrabajosRegistro), typeof(TrabajosAcceso), typeof(TrabajosRecuperacion));
    }
}
