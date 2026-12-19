using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using FinGenius.Application;
using FinGenius.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace FinGenius.IntegrationTests;

[Trait("Categoria", "Docker")]
public sealed class CorreoSmtpTests
{
    [Fact]
    public async Task Mailpit_recibe_texto_y_html_en_utf8()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var mailpit = new ContainerBuilder("axllent/mailpit:v1.27.4")
            .WithPortBinding(1025, true)
            .WithPortBinding(8025, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("/mailpit", "readyz"))
            .Build();
        await mailpit.StartAsync(ct);
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Development" });
        builder.Configuration["Correo:Host"] = mailpit.Hostname;
        builder.Configuration["Correo:Puerto"] = mailpit.GetMappedPublicPort(1025).ToString();
        builder.Configuration["Correo:Seguridad"] = "None";
        builder.Configuration["Correo:Remitente"] = "emisor@example.test";
        builder.Services.AgregarCorreo(builder.Configuration, builder.Environment);
        using var host = builder.Build();
        var mensaje = new MensajeCorreo("destino@example.test", "Verificación", "¡Código único!", "<p>¡Código único!</p>");
        await host.Services.GetRequiredService<IProveedorCorreo>().EnviarAsync(mensaje, ct);

        using var http = new HttpClient { BaseAddress = new UriBuilder("http", mailpit.Hostname, mailpit.GetMappedPublicPort(8025)).Uri };
        var lista = await http.GetFromJsonAsync<JsonElement>("/api/v1/messages", ct);
        var id = Assert.Single(lista.GetProperty("messages").EnumerateArray()).GetProperty("ID").GetString();
        var correo = await http.GetFromJsonAsync<JsonElement>($"/api/v1/message/{id}", ct);
        Assert.Equal(mensaje.Asunto, correo.GetProperty("Subject").GetString());
        Assert.Equal(mensaje.Destinatario, Assert.Single(correo.GetProperty("To").EnumerateArray()).GetProperty("Address").GetString());
        Assert.Equal(mensaje.Texto, correo.GetProperty("Text").GetString()?.TrimEnd());
        Assert.Equal(mensaje.Html, correo.GetProperty("HTML").GetString()?.TrimEnd());
    }
}
