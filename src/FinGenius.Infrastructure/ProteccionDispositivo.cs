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
            return _protector.Unprotect(valor).Split('.') is [var usuario, var sesion, var version] &&
                Guid.TryParseExact(usuario, "N", out var usuarioId) && Guid.TryParseExact(sesion, "N", out var sesionId) &&
                int.TryParse(version, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var credencial)
                ? new(usuarioId, sesionId, credencial)
                : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
