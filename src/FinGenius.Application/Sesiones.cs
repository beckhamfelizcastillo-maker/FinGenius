using FinGenius.Domain;

namespace FinGenius.Application;

public sealed record SesionActual(Guid Id, Guid UsuarioId, string Nombre, string Correo, PlanUsuario Plan, string Idioma, Tema Tema);

public sealed class ValidarSesion(IPersistenciaAcceso datos, TimeProvider reloj)
{
    public async Task<SesionActual?> Ejecutar(string token, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        if (await datos.SesionPorHash(Secretos.Resumir(token), ct) is not var (sesion, usuario) ||
            usuario.Estado != EstadoUsuario.Activo || !sesion.EstaVigente(ahora))
        {
            return null;
        }

        if (sesion.RegistrarActividad(ahora))
        {
            await datos.GuardarCambios(ct);
        }

        return new(sesion.Id, usuario.Id, usuario.Nombre, usuario.Correo, usuario.Plan, usuario.Idioma, usuario.Tema);
    }
}

public sealed class CerrarSesion(IPersistenciaAcceso datos, TimeProvider reloj)
{
    public async Task Ejecutar(string? token, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(token) && await datos.SesionPorHash(Secretos.Resumir(token), ct) is var (sesion, _))
        {
            sesion.Revocar(reloj.GetUtcNow());
            await datos.GuardarCambios(ct);
        }
    }
}
