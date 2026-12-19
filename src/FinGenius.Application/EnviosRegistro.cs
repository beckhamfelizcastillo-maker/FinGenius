using System.Net;
using FinGenius.Domain;

namespace FinGenius.Application;

public sealed class EnviarCodigo(IPersistenciaRegistro datos, ICodigosCorreo codigos, IProveedorCorreo correo, TimeProvider reloj)
{
    public async Task Ejecutar(Guid usuarioId, Guid desafioId, CancellationToken ct)
    {
        // Se envía después de confirmar: un servidor de correo lento no debe retener la fila del usuario.
        if (await Preparar(usuarioId, desafioId, ct) is { } mensaje)
            await correo.EnviarAsync(mensaje, ct);
    }

    private Task<MensajeCorreo?> Preparar(Guid usuarioId, Guid desafioId, CancellationToken ct) => datos.EnTransaccion(async () =>
    {
        if (await datos.PorIdBloqueado(usuarioId, ct) is not { Estado: EstadoUsuario.PendienteCorreo } usuario ||
            await datos.Desafio(usuarioId, desafioId, ct) is not { } desafio || !desafio.Vigente(reloj))
            return null;

        string codigo;
        do { codigo = codigos.Generar(); } while (codigos.Coincide(desafio, codigo));
        if (!desafio.ActualizarCodigo(codigos.Calcular(usuarioId, desafioId, codigo), reloj))
            return null;
        return new MensajeCorreo(usuario.Correo, "Verifica tu correo de FinGenius",
            $"Hola, {usuario.Nombre}. Tu código es {codigo}.",
            $"<p>Hola, {WebUtility.HtmlEncode(usuario.Nombre)}. Tu código es <strong>{codigo}</strong>.</p>");
    }, ct);
}

public sealed class EnviarAvisoCuentaExistente(IPersistenciaRegistro datos, IProveedorCorreo correo)
{
    public async Task Ejecutar(Guid usuarioId, CancellationToken ct)
    {
        if (await datos.EnTransaccion(() => datos.PorIdBloqueado(usuarioId, ct), ct)
            is not { Estado: EstadoUsuario.Activo or EstadoUsuario.PendienteMfa } usuario)
            return;

        const string aviso = "Recibimos una solicitud de registro para tu correo. Ya tienes una cuenta: inicia sesión o recupera tu contraseña.";
        await correo.EnviarAsync(new MensajeCorreo(usuario.Correo, "Solicitud de registro en FinGenius",
            $"Hola, {usuario.Nombre}. {aviso}", $"<p>Hola, {WebUtility.HtmlEncode(usuario.Nombre)}. {aviso}</p>"), ct);
    }
}
