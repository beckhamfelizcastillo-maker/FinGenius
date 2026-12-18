using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FinGenius.IntegrationTests;

public sealed class FabricaApi : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("Identidad:ClaveCodigos", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
}
