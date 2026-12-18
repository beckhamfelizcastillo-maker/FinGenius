using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FinGenius.Infrastructure;

public static class RegistroLlavero
{
    /// <summary>En desarrollo usa el llavero local del equipo; en los demás entornos exige uno compartido y cifrado.</summary>
    public static void AgregarLlavero(this IServiceCollection servicios, IConfiguration configuracion, IHostEnvironment entorno)
    {
        var proteccion = servicios.AddDataProtection().SetApplicationName("FinGenius");
        if (entorno.IsDevelopment())
        {
            return;
        }

        var credencial = new ManagedIdentityCredential(configuracion["AZURE_CLIENT_ID"] is { Length: > 0 } cliente
            ? ManagedIdentityId.FromUserAssignedClientId(cliente)
            : ManagedIdentityId.SystemAssigned);
        proteccion
            .PersistKeysToAzureBlobStorage(Direccion(configuracion, "DataProtection:Blob"), credencial)
            .ProtectKeysWithAzureKeyVault(Direccion(configuracion, "DataProtection:Clave"), credencial);
    }

    private static Uri Direccion(IConfiguration configuracion, string clave) =>
        Uri.TryCreate(configuracion[clave], UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            ? uri
            : throw new InvalidOperationException($"{clave} debe ser una dirección https: sin llavero compartido se perderían los segundos factores.");
}
