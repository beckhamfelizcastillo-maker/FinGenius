using FinGenius.Domain;

namespace FinGenius.Application;

public sealed record SesionActual(Guid Id, Guid UsuarioId, string Nombre, string Correo, PlanUsuario Plan, string Idioma, Tema Tema);

public sealed class ValidarSesion(IPersistenciaAcceso datos, TimeProvider reloj)
{
    public async Task<SesionActual?> Ejecutar(string token, CancellationToken ct)
    {
        var hash = Secretos.Resumir(token);
        while (await datos.SesionPorHash(hash, ct) is var (sesion, usuario))
        {
            var ahora = reloj.GetUtcNow();
            if (usuario.Estado != EstadoUsuario.Activo || !sesion.EstaVigente(ahora))
            {
                return null;
            }

            var anterior = sesion.UltimaActividad;
            if (!sesion.RegistrarActividad(ahora) || await datos.ActualizarActividad(sesion.Id, anterior, ahora, ct))
            {
                return new(sesion.Id, usuario.Id, usuario.Nombre, usuario.Correo, usuario.Plan, usuario.Idioma, usuario.Tema);
            }
        }

        return null;
    }
}

public sealed class CerrarSesion(IPersistenciaAcceso datos, TimeProvider reloj)
{
    public async Task Ejecutar(string? token, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(token))
        {
            await datos.RevocarSesion(Secretos.Resumir(token), reloj.GetUtcNow(), ct);
        }
    }
}
