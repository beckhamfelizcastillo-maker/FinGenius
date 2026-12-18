using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FinGenius.Infrastructure.Configuraciones;

internal sealed class ConversorCatalogo<T>() : ValueConverter<T, string>(
    valor => JsonNamingPolicy.SnakeCaseLower.ConvertName(valor.ToString()),
    texto => Valores[texto]) where T : struct, Enum
{
    private static readonly Dictionary<string, T> Valores = Enum.GetValues<T>()
        .ToDictionary(valor => JsonNamingPolicy.SnakeCaseLower.ConvertName(valor.ToString()));
}
