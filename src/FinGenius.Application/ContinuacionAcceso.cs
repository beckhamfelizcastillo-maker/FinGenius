using FinGenius.Domain;

namespace FinGenius.Application;

/// <summary>Decide qué falta después de acreditar la identidad, con contraseña o con Google.</summary>
public sealed class ContinuacionAcceso(IPersistenciaAcceso datos, IProteccionDispositivo dispositivos, TimeProvider reloj)
{
    /// <summary>Requiere la fila del usuario bloqueada y una cuenta con el correo verificado.</summary>
    internal async Task<ResultadoLogin> Ejecutar(Usuario usuario, string? valorDispositivo, DatosDispositivo origen, CancellationToken ct)
    {
        if (usuario.BloqueadoEn is not null)
        {
            return new(PasoAcceso.Bloqueado);
        }

        return usuario.Estado switch
        {
            EstadoUsuario.PendienteMfa => await Desafiar(usuario, PasoAcceso.ConfigurarMfa, TipoToken.MfaAlta, 15, origen, ct),
            EstadoUsuario.Activo when await EsDeConfianza(usuario, valorDispositivo, ct) => Abrir(usuario, origen),
            EstadoUsuario.Activo => await Desafiar(usuario, PasoAcceso.ResolverMfa, TipoToken.MfaLogin, 5, origen, ct),
            _ => new(PasoAcceso.Rechazado)
        };
    }

    private async Task<ResultadoLogin> Desafiar(Usuario usuario, PasoAcceso paso, TipoToken tipo, int minutos,
        DatosDispositivo origen, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        await datos.InvalidarTokens(usuario.Id, [tipo], ahora, ct);
        var token = Secretos.Crear();
        datos.Agregar(new TokenAcceso(usuario.Id, tipo, Secretos.Resumir(token), ahora.AddMinutes(minutos), reloj, origen.Ip));
        return new(paso, token);
    }

    private ResultadoLogin Abrir(Usuario usuario, DatosDispositivo origen)
    {
        usuario.RegistrarAcceso();
        var token = Secretos.Crear();
        datos.Agregar(new Sesion(usuario.Id, Secretos.Resumir(token), origen.Nombre, reloj, origen.Navegador));
        return new(PasoAcceso.SesionAbierta, token);
    }

    private async Task<bool> EsDeConfianza(Usuario usuario, string? valor, CancellationToken ct)
    {
        if (dispositivos.Leer(valor) is not { } dispositivo || dispositivo.UsuarioId != usuario.Id ||
            await datos.Configuracion(usuario.Id, ct) is not { } configuracion ||
            configuracion.VersionCredencial != dispositivo.VersionCredencial)
        {
            return false;
        }

        var referencia = await datos.SesionPorId(usuario.Id, dispositivo.SesionId, ct);
        return referencia?.ConfiableHasta > reloj.GetUtcNow();
    }
}
