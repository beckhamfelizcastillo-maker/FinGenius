/// <summary>Rechaza las peticiones que cambian estado enviadas por el navegador desde otro sitio.</summary>
internal static class ProteccionOrigen
{
    public static bool EsRutaPrivada(PathString ruta) =>
        ruta.StartsWithSegments("/api/identidad") || ruta.StartsWithSegments("/api/cuentas") ||
        ruta.StartsWithSegments("/api/categorias") || ruta.StartsWithSegments("/api/etiquetas") ||
        ruta.StartsWithSegments("/api/transacciones");

    public static void UsarProteccionOrigen(this WebApplication app)
    {
        var origenWeb = app.Configuration["Identidad:OrigenWeb"]?.TrimEnd('/');
        app.Use(async (contexto, siguiente) =>
        {
            var peticion = contexto.Request;
            var segura = HttpMethods.IsGet(peticion.Method) || HttpMethods.IsHead(peticion.Method) || HttpMethods.IsOptions(peticion.Method);
            if (!segura && !Permitida(peticion, origenWeb))
            {
                await Results.Problem(statusCode: 403, title: "Origen no permitido.").ExecuteAsync(contexto);
                return;
            }

            if (!segura && EsRutaPrivada(peticion.Path) && !peticion.HasJsonContentType())
            {
                await Results.Problem(statusCode: 415, title: "Se requiere contenido JSON.").ExecuteAsync(contexto);
                return;
            }

            await siguiente(contexto);
        });
    }

    private static bool Permitida(HttpRequest peticion, string? origenWeb)
    {
        string? origen = peticion.Headers.Origin;
        if (string.IsNullOrEmpty(origen))
        {
            return false;
        }

        return string.Equals(origen, $"{peticion.Scheme}://{peticion.Host}", StringComparison.OrdinalIgnoreCase)
            || (origenWeb is { Length: > 0 } && string.Equals(origen, origenWeb, StringComparison.OrdinalIgnoreCase));
    }
}
