using FinGenius.Application;
using FinGenius.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace FinGenius.UnitTests;

public sealed class CorreoTests
{
    [Theory]
    [InlineData("uno@example.test\r\nBcc: dos@example.test", "Asunto")]
    [InlineData("uno@example.test, dos@example.test", "Asunto")]
    [InlineData("uno@example.test", "Asunto\nBcc: dos@example.test")]
    [InlineData("uno@example.test", " ")]
    [InlineData("inválido", "Asunto")]
    public void Rechaza_cabeceras_invalidas(string destinatario, string asunto) =>
        Assert.Throws<ArgumentException>(() => new MensajeCorreo(destinatario, asunto, "texto", "<p>texto</p>"));

    [Fact]
    public void Mensaje_conserva_ambas_partes()
    {
        var mensaje = new MensajeCorreo("uno@example.test", "Confirmación", "¡Hola!\n", "<p>¡Hola!</p>");
        Assert.Equal(("uno@example.test", "Confirmación", "¡Hola!\n", "<p>¡Hola!</p>"),
            (mensaje.Destinatario, mensaje.Asunto, mensaje.Texto, mensaje.Html));
    }

    [Theory]
    [InlineData("Host", "")]
    [InlineData("Puerto", "0")]
    [InlineData("Puerto", "65536")]
    [InlineData("Remitente", "uno@example.test\r\nBcc: dos@example.test")]
    [InlineData("Usuario", "usuario")]
    [InlineData("Contrasena", "prueba")]
    [InlineData("Seguridad", "Auto")]
    [InlineData("Seguridad", "StartTlsWhenAvailable")]
    [InlineData("Seguridad", "None")]
    public async Task Configuracion_invalida_impide_arranque(string opcion, string valor)
    {
        var builder = CrearBuilder("Production");
        builder.Configuration["Correo:" + opcion] = valor;
        using var host = builder.Build();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));
        Assert.Contains(opcion == "Seguridad" ? "TLS" : opcion, error.Message);
    }

    [Theory]
    [InlineData("Development", "None")]
    [InlineData("Production", "StartTls")]
    [InlineData("Production", "SslOnConnect")]
    public async Task Configuracion_admitida_arranca(string entorno, string seguridad)
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = CrearBuilder(entorno);
        builder.Configuration["Correo:Seguridad"] = seguridad;
        using var host = builder.Build();
        await host.StartAsync(ct);
        Assert.NotNull(host.Services.GetRequiredService<IProveedorCorreo>());
        await host.StopAsync(ct);
    }

    private static HostApplicationBuilder CrearBuilder(string entorno)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = entorno, DisableDefaults = true });
        builder.Configuration["Correo:Host"] = "localhost";
        builder.Configuration["Correo:Puerto"] = "1025";
        builder.Configuration["Correo:Remitente"] = "uno@example.test";
        builder.Services.AgregarCorreo(builder.Configuration, builder.Environment);
        return builder;
    }
}
