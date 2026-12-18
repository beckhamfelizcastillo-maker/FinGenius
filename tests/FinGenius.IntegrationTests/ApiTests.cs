using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FinGenius.IntegrationTests;

public class ApiTests(WebApplicationFactory<Program> fabrica) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Salud_devuelve_estado_y_cabeceras()
    {
        using var cliente = fabrica.CreateClient();
        var ct = TestContext.Current.CancellationToken;
        using var respuesta = await cliente.GetAsync("/api/salud", ct);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("application/json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("""{"estado":"ok"}""", await respuesta.Content.ReadAsStringAsync(ct));
        ValidarCabecerasDeSeguridad(respuesta);
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Production", HttpStatusCode.NotFound)]
    public async Task OpenApi_solo_esta_disponible_en_desarrollo(string entorno, HttpStatusCode estado)
    {
        using var servidor = fabrica.WithWebHostBuilder(builder => builder.UseEnvironment(entorno));
        using var cliente = servidor.CreateClient();
        var ct = TestContext.Current.CancellationToken;
        using var respuesta = await cliente.GetAsync("/openapi/v1.json", ct);

        Assert.Equal(estado, respuesta.StatusCode);
        if (estado == HttpStatusCode.OK)
        {
            Assert.Equal("application/json", respuesta.Content.Headers.ContentType?.MediaType);
        }
    }

    [Theory]
    [InlineData("/pruebas/fallo", HttpStatusCode.InternalServerError, "Development")]
    [InlineData("/pruebas/fallo", HttpStatusCode.InternalServerError, "Production")]
    [InlineData("/inexistente", HttpStatusCode.NotFound, "Production")]
    public async Task Errores_devuelven_problem_details(string ruta, HttpStatusCode estado, string entorno)
    {
        using var servidor = fabrica.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(entorno);
            builder.ConfigureServices(servicios => servicios.AddSingleton<IStartupFilter, FalloDePrueba>());
        });
        using var cliente = servidor.CreateClient();
        var ct = TestContext.Current.CancellationToken;
        using var respuesta = await cliente.GetAsync(ruta, ct);
        var cuerpo = await respuesta.Content.ReadAsStringAsync(ct);

        Assert.Equal(estado, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        ValidarCabecerasDeSeguridad(respuesta);
        using var problema = JsonDocument.Parse(cuerpo);
        Assert.Equal((int)estado, problema.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problema.RootElement.GetProperty("title").GetString()));
        Assert.DoesNotContain("mensaje interno", cuerpo);
        Assert.DoesNotContain("InvalidOperationException", cuerpo);
        Assert.DoesNotContain("stackTrace", cuerpo, StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidarCabecerasDeSeguridad(HttpResponseMessage respuesta)
    {
        Assert.Equal("nosniff", Assert.Single(respuesta.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(respuesta.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(respuesta.Headers.GetValues("Referrer-Policy")));
    }

    private sealed class FalloDePrueba : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Map("/pruebas/fallo", rama => rama.Run(_ =>
                throw new InvalidOperationException("mensaje interno")));
        };
    }
}
