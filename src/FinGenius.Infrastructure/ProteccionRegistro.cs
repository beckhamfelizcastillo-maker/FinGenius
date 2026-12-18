using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FinGenius.Application;
using FinGenius.Domain;
using Microsoft.Extensions.Options;

namespace FinGenius.Infrastructure;

public sealed class HashContrasena : IHashContrasena
{
    private const string Formato = "v1$pbkdf2-sha256$600000";

    private static byte[] Derivar(string contrasena, byte[] sal) =>
        Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, 600_000, HashAlgorithmName.SHA256, 32);

    public string Crear(string contrasena)
    {
        var sal = RandomNumberGenerator.GetBytes(16);
        return $"{Formato}${Convert.ToBase64String(sal)}${Convert.ToBase64String(Derivar(contrasena, sal))}";
    }

    public bool Verificar(string contrasena, string? hash)
    {
        if (hash is null)
        {
            _ = Derivar(contrasena, new byte[16]);
            return false;
        }

        var campos = hash.Split('$');
        if (campos.Length != 5 || !hash.StartsWith(Formato + "$", StringComparison.Ordinal))
            return false;
        Span<byte> sal = stackalloc byte[16];
        Span<byte> esperado = stackalloc byte[32];
        return Convert.TryFromBase64String(campos[3], sal, out var n) && n == sal.Length
            && Convert.TryFromBase64String(campos[4], esperado, out n) && n == esperado.Length
            && CryptographicOperations.FixedTimeEquals(esperado, Derivar(contrasena, sal.ToArray()));
    }
}

public sealed class OpcionesIdentidad
{
    public string ClaveCodigos { get; set; } = "";
    public int MinimoContrasena { get; set; } = 12;

    internal bool ClaveValida()
    {
        try { return Convert.FromBase64String(ClaveCodigos).Length >= 32; }
        catch (FormatException) { return false; }
    }
}

public sealed class CodigosCorreo(IOptions<OpcionesIdentidad> opciones) : ICodigosCorreo
{
    private readonly byte[] _clave = Convert.FromBase64String(opciones.Value.ClaveCodigos);

    public string Generar() => RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);

    public string Calcular(Guid usuario, Guid desafio, string codigo) =>
        Convert.ToHexString(HMACSHA256.HashData(_clave, Encoding.ASCII.GetBytes($"verificar_correo:{usuario:N}:{desafio:N}:{codigo}")));

    public bool Coincide(TokenAcceso desafio, string codigo) => desafio.Tipo == TipoToken.VerificarCorreo && CryptographicOperations.FixedTimeEquals(
        Encoding.ASCII.GetBytes(desafio.TokenHash), Encoding.ASCII.GetBytes(Calcular(desafio.UsuarioId, desafio.Id, codigo)));
}
