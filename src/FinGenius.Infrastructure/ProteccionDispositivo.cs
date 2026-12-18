using System.Security.Cryptography;
using FinGenius.Application;
using Microsoft.AspNetCore.DataProtection;

namespace FinGenius.Infrastructure;

internal sealed class ProteccionDispositivo(IDataProtectionProvider proteccion) : IProteccionDispositivo
{
    private readonly IDataProtector _protector = proteccion.CreateProtector("FinGenius.Dispositivo.v1");

    public string Crear(DispositivoConocido dispositivo) =>
        _protector.Protect($"{dispositivo.UsuarioId:N}.{dispositivo.SesionId:N}.{dispositivo.VersionCredencial}");

    public DispositivoConocido? Leer(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return null;
        }

        try
        {
            return _protector.Unprotect(valor).Split('.') is [var usuario, var sesion, var version]
                ? new(Guid.Parse(usuario), Guid.Parse(sesion), int.Parse(version, System.Globalization.CultureInfo.InvariantCulture))
                : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
