using FinGenius.Application;

/// <summary>El prefijo __Host- hace que el navegador exija Secure y ruta raíz, e impide fijarlas desde un subdominio.</summary>
internal static class Cookies
{
    internal const string Sesion = "__Host-fg_sesion";
    internal const string Desafio = "__Host-fg_desafio";
    internal const string Dispositivo = "__Host-fg_dispositivo";

    internal static void Guardar(HttpContext contexto, string nombre, string valor, TimeSpan? duracion = null) =>
        contexto.Response.Cookies.Append(nombre, valor, Opciones(duracion));

    internal static void Quitar(HttpContext contexto, string nombre) => contexto.Response.Cookies.Delete(nombre, Opciones(null));

    internal static void AbrirSesion(HttpContext contexto, string sesion, string? dispositivo)
    {
        Quitar(contexto, Desafio);
        Guardar(contexto, Sesion, sesion);
        if (dispositivo is not null)
        {
            Guardar(contexto, Dispositivo, dispositivo, AperturaSesion.Confianza);
        }
    }

    private static CookieOptions Opciones(TimeSpan? duracion) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        IsEssential = true,
        MaxAge = duracion
    };
}
