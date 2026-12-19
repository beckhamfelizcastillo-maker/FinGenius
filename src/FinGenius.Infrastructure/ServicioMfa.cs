using System.Security.Cryptography;
using System.Text;
using FinGenius.Application;
using Microsoft.AspNetCore.DataProtection;
using OtpNet;

namespace FinGenius.Infrastructure;

internal sealed class ServicioMfa(IDataProtectionProvider proteccion, TimeProvider reloj) : IServicioMfa
{
    private const string Emisor = "FinGenius";
    private const int CantidadRespaldos = 10;
    // Sin 0, 1, I ni O: se confunden al copiarlos a mano.
    private const string Alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public SecretoTotp CrearSecreto(Guid usuarioId, string correo)
    {
        var secreto = RandomNumberGenerator.GetBytes(20);
        var base32 = Base32Encoding.ToString(secreto);
        var etiqueta = $"{Emisor}:{Uri.EscapeDataString(correo)}";
        return new(base32, $"otpauth://totp/{etiqueta}?secret={base32}&issuer={Emisor}&algorithm=SHA1&digits=6&period=30",
            Protector("totp", usuarioId).Protect(secreto));
    }

    public long? ComprobarTotp(Guid usuarioId, byte[] secretoCifrado, string codigo)
    {
        if (codigo.Length != 6 || !codigo.All(char.IsAsciiDigit))
        {
            return null;
        }

        var totp = new Totp(Protector("totp", usuarioId).Unprotect(secretoCifrado));
        return totp.VerifyTotp(reloj.GetUtcNow().UtcDateTime, codigo, out var paso, new VerificationWindow(1, 1))
            ? paso
            : null;
    }

    public CodigosRespaldo CrearRespaldo(Guid usuarioId)
    {
        var codigos = Enumerable.Range(0, CantidadRespaldos)
            .Select(_ => $"{RandomNumberGenerator.GetString(Alfabeto, 5)}-{RandomNumberGenerator.GetString(Alfabeto, 5)}")
            .ToArray();
        return new(codigos, Protector("respaldo", usuarioId).Protect([.. codigos.SelectMany(Resumen)]));
    }

    public byte[]? UsarRespaldo(Guid usuarioId, byte[] respaldoCifrado, string codigo)
    {
        var protector = Protector("respaldo", usuarioId);
        var lista = protector.Unprotect(respaldoCifrado).Chunk(SHA256.HashSizeInBytes).ToArray();
        var buscado = Resumen(codigo);
        var restantes = lista.Where(r => !CryptographicOperations.FixedTimeEquals(r, buscado)).ToArray();
        return restantes.Length == lista.Length ? null : protector.Protect([.. restantes.SelectMany(r => r)]);
    }

    // El identificador forma parte del propósito: copiar el valor cifrado a otra cuenta no sirve.
    private IDataProtector Protector(string uso, Guid usuarioId) =>
        proteccion.CreateProtector("FinGenius.Mfa.v1", uso, usuarioId.ToString("N"));

    private static byte[] Resumen(string codigo) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(codigo.Trim().Replace("-", "", StringComparison.Ordinal).ToUpperInvariant()));
}
