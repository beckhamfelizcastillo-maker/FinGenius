using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinGenius.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace FinGenius.IntegrationTests;

public class ApiTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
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
    [InlineData(false, "application/json", HttpStatusCode.Forbidden)]
    [InlineData(true, "text/plain", HttpStatusCode.UnsupportedMediaType)]
    public async Task Logout_exige_origen_y_json(bool origen, string tipo, HttpStatusCode esperado)
    {
        using var cliente = fabrica.CreateClient();
        if (origen)
        {
            cliente.DefaultRequestHeaders.Add("Origin", cliente.BaseAddress!.GetLeftPart(UriPartial.Authority));
        }

        using var contenido = new StringContent("{}", System.Text.Encoding.UTF8, tipo);
        using var respuesta = await cliente.PostAsync("/api/identidad/logout", contenido, TestContext.Current.CancellationToken);
        Assert.Equal(esperado, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Sesion_ausente_tambien_prohibe_cache()
    {
        using var cliente = fabrica.CreateClient();
        using var respuesta = await cliente.GetAsync("/api/identidad/sesion", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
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
    [InlineData("/pruebas/llavero", HttpStatusCode.ServiceUnavailable, "Production")]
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

    [Theory]
    [InlineData("")]
    [InlineData("base64-invalido")]
    [InlineData("YWJj")]
    public async Task Clave_ausente_invalida_o_corta_impide_arrancar(string clave)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders().AddConsole();
        builder.Configuration["Identidad:ClaveCodigos"] = clave;
        builder.Services.AddDbContext<FinGeniusDbContext>();
        builder.Services.AgregarIdentidad(builder.Configuration);
        using var host = builder.Build();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));
        Assert.Contains("Identidad:ClaveCodigos", error.Message);
    }

    [Fact]
    public async Task Registro_rechaza_terminos_por_campo_sin_conexion()
    {
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add("Origin", cliente.BaseAddress!.GetLeftPart(UriPartial.Authority));
        using var respuesta = await cliente.PostAsJsonAsync("/api/identidad/registro", new
        {
            nombre = "Ana",
            correo = "ana@example.test",
            contrasena = "Ejemplo-largo-9",
            confirmacion = "Ejemplo-largo-9",
            aceptaTerminos = false,
            versionTerminos = "v1"
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("aceptaTerminos", Assert.Single(json.GetProperty("errors").EnumerateObject()).Name);
    }

    [Fact]
    public async Task Identidad_limita_el_cuerpo_y_las_peticiones_por_ip()
    {
        using var instancia = fabrica.WithWebHostBuilder(_ => { });
        using var cliente = instancia.CreateClient();
        cliente.DefaultRequestHeaders.Add("Origin", cliente.BaseAddress!.GetLeftPart(UriPartial.Authority));
        var ct = TestContext.Current.CancellationToken;
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, "/api/identidad/registro")
        {
            Content = JsonContent.Create(new { nombre = new string('a', 10000) })
        };
        solicitud.Headers.Add("Cookie", "__Host-fg_sesion=obsoleta");
        using var grande = await cliente.SendAsync(solicitud, ct);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, grande.StatusCode);
        for (int i = 1; i < 20; i++)
        {
            using var invalida = await cliente.PostAsJsonAsync("/api/identidad/correo/verificar", new { }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        }
        using var limitada = await cliente.PostAsJsonAsync("/api/identidad/registro", new { }, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, limitada.StatusCode);
        Assert.Equal("application/problem+json", limitada.Content.Headers.ContentType?.MediaType);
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
            app.Map("/pruebas/llavero", rama => rama.Run(_ =>
                throw new System.Security.Cryptography.CryptographicException("mensaje interno")));
            app.Map("/pruebas/fallo", rama => rama.Run(_ =>
                throw new InvalidOperationException("mensaje interno")));
        };
    }
}
