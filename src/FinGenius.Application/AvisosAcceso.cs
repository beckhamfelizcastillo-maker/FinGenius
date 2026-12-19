using System.Globalization;
using System.Net;
using FinGenius.Domain;

namespace FinGenius.Application;

public sealed class EnviarAvisosAcceso(IPersistenciaAcceso datos, IProveedorCorreo correo)
{
    // Los trabajos se encolan antes del commit: se espera a que termine y se comprueba que el cambio quedó guardado.
    public Task Bloqueo(Guid usuario, CancellationToken ct) => EnviarSi(usuario, u => Task.FromResult(u.BloqueadoEn is not null), "Bloqueamos tu cuenta de FinGenius",
        "Hubo varios intentos fallidos seguidos y bloqueamos tu cuenta para protegerla. Contacta a soporte para verificar tu identidad y desbloquearla.", ct);

    public Task Desbloqueo(Guid usuario, CancellationToken ct) => EnviarSi(usuario, u => Task.FromResult(u.BloqueadoEn is null), "Tu cuenta de FinGenius está desbloqueada",
        "Soporte desbloqueó tu cuenta. Si no lo pediste, cambia tu contraseña.", ct);

    public Task ContrasenaCambiada(Guid usuario, Guid token, CancellationToken ct) => EnviarSi(usuario,
        async _ => (await datos.TokenPorId(usuario, token, TipoToken.Recuperacion, ct))?.UsadoEn is not null, "Cambiaste tu contraseña de FinGenius",
        "Tu contraseña cambió y cerramos todas tus sesiones. Si no fuiste tú, contacta a soporte de inmediato.", ct);

    public async Task DispositivoNuevo(Guid usuario, Guid sesion, CancellationToken ct)
    {
        // Esperar al commit de la sesión, pero liberar el bloqueo antes de contactar al servidor SMTP.
        var referencia = await datos.EnTransaccion(async () => await datos.PorIdBloqueado(usuario, ct) is null
            ? null : await datos.SesionPorId(usuario, sesion, ct), ct);
        if (referencia is null)
        {
            return;
        }

        var momento = referencia.Inicio.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        var equipo = referencia.Navegador is null ? referencia.Dispositivo : $"{referencia.Navegador} en {referencia.Dispositivo}";
        await Enviar(usuario, "Nuevo inicio de sesión en FinGenius",
            $"Se inició sesión desde un dispositivo nuevo: {equipo}, {momento} UTC. Si no fuiste tú, cambia tu contraseña.", ct);
    }

    private async Task EnviarSi(Guid id, Func<Usuario, Task<bool>> confirmado, string asunto, string texto, CancellationToken ct)
    {
        if (await datos.EnTransaccion(async () => await datos.PorIdBloqueado(id, ct) is { } usuario && await confirmado(usuario), ct))
        {
            await Enviar(id, asunto, texto, ct);
        }
    }

    private async Task Enviar(Guid id, string asunto, string texto, CancellationToken ct)
    {
        if (await datos.PorId(id, ct) is { } usuario && usuario.Estado != EstadoUsuario.Desactivado)
        {
            await correo.EnviarAsync(new MensajeCorreo(usuario.Correo, asunto, $"Hola, {usuario.Nombre}. {texto}",
                $"<p>Hola, {WebUtility.HtmlEncode(usuario.Nombre)}. {WebUtility.HtmlEncode(texto)}</p>"), ct);
        }
    }
}
