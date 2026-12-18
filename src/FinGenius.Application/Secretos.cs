using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace FinGenius.Application;

/// <summary>Valores opacos de 32 bytes. Solo se guarda su SHA-256; con esa entropía no hace falta un hash lento.</summary>
public static class Secretos
{
    public static string Crear() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string Resumir(string secreto) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secreto)));
}
