using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FinGenius.IntegrationTests;

public sealed class FabricaApi : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("Identidad:ClaveCodigos", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
            .UseSetting("DataProtection:Blob", "https://llavero.example.test/llavero.xml")
            .UseSetting("DataProtection:Clave", "https://boveda.example.test/keys/llavero")
            // Las pruebas no llegan a Azure ni escriben en el llavero del equipo.
            .ConfigureServices(s => s.PostConfigure<KeyManagementOptions>(o =>
            {
                o.XmlRepository = new LlaveroEnMemoria();
                o.XmlEncryptor = new NullXmlEncryptor();
            }));

    private sealed class LlaveroEnMemoria : IXmlRepository
    {
        private readonly ConcurrentBag<XElement> _claves = [];
        public IReadOnlyCollection<XElement> GetAllElements() => [.. _claves];
        public void StoreElement(XElement element, string friendlyName) => _claves.Add(element);
    }
}
