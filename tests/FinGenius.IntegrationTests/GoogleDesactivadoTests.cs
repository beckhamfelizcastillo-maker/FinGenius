using System.Net;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace FinGenius.IntegrationTests;

public sealed class GoogleDesactivadoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    [Fact]
    public async Task Sin_credenciales_la_api_arranca_y_responde_503()
    {
        using var cliente = fabrica.CreateClient();
        using var respuesta = await cliente.GetAsync("/api/identidad/google/iniciar", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public void Credenciales_incompletas_impiden_arrancar()
    {
        using var incompleta = fabrica.WithWebHostBuilder(b => b.UseSetting("Google:ClientId", "cliente"));
        Assert.Throws<InvalidOperationException>(() => incompleta.CreateClient());
    }
}
