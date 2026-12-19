using System.Net;
using FinGenius.Domain;
using FluentValidation;

namespace FinGenius.Application;

public sealed record SolicitudRecuperacion(string Correo);

public sealed class SolicitudNuevaContrasena
{
    public string Token { get; init; } = "";
    public string Contrasena { get; init; } = "";
    public string Confirmacion { get; init; } = "";
}

/// <summary>Origen público de la web, sin barra final. Nunca se toma de la petición: permitiría enviar enlaces a otro sitio.</summary>
public sealed record EnlacesWeb(string Origen);

public interface IColaRecuperacion
{
    void Enlace(Guid usuario, Guid token);
    void ContrasenaCambiada(Guid usuario, Guid token);
}

public sealed class ValidadorRecuperacion : AbstractValidator<SolicitudRecuperacion>
{
    public ValidadorRecuperacion() =>
        RuleFor(x => x.Correo).Must(CorreoRegistro.Valido).WithMessage("Escribe una dirección de correo válida.");
}

public sealed class ValidadorNuevaContrasena : AbstractValidator<SolicitudNuevaContrasena>
{
    public ValidadorNuevaContrasena(PoliticaContrasena politica)
    {
        RuleFor(x => x.Token).Must(t => t is { Length: > 0 and <= 100 }).WithMessage("El enlace no es válido.");
        RuleFor(x => x.Contrasena).Must(politica.Cumple)
            .WithMessage($"Usa entre {politica.Minimo} y 128 caracteres, con un número y un carácter especial.");
        RuleFor(x => x.Confirmacion).Equal(x => x.Contrasena).WithMessage("Las contraseñas deben coincidir.");
    }
}

public sealed class SolicitarRecuperacion(IPersistenciaAcceso datos, IColaRecuperacion cola, TimeProvider reloj)
{
    private const int MaximoPorHora = 3;

    public Task Ejecutar(SolicitudRecuperacion entrada, CancellationToken ct) => datos.EnTransaccion(async () =>
    {
        var ahora = reloj.GetUtcNow();
        var usuario = await datos.PorCorreoBloqueado(CorreoRegistro.Normalizar(entrada.Correo), ct);
        if (usuario is not { Estado: EstadoUsuario.Activo or EstadoUsuario.PendienteMfa } ||
            await datos.ContarTokens(usuario.Id, TipoToken.Recuperacion, ahora.AddHours(-1), ct) >= MaximoPorHora)
        {
            // Se encola igual para que la respuesta tarde lo mismo exista o no la cuenta.
            cola.Enlace(Guid.NewGuid(), Guid.NewGuid());
            return false;
        }

        await datos.InvalidarTokens(usuario.Id, [TipoToken.Recuperacion], ahora, ct);
        var id = Guid.NewGuid();
        datos.Agregar(new TokenAcceso(usuario.Id, TipoToken.Recuperacion, $"pendiente:{id:N}", ahora.AddMinutes(30), reloj, id: id));
        cola.Enlace(usuario.Id, id);
        return true;
    }, ct);
}

public sealed class ConfirmarRecuperacion(IPersistenciaAcceso datos, IHashContrasena hashes, IColaRecuperacion cola, TimeProvider reloj)
{
    public async Task<bool> Ejecutar(SolicitudNuevaContrasena entrada, CancellationToken ct)
    {
        var hash = Secretos.Resumir(entrada.Token);
        if (await datos.Propietario(hash, TipoToken.Recuperacion, ct) is not { } id)
        {
            return false;
        }

        var nueva = hashes.Crear(entrada.Contrasena);
        return await datos.EnTransaccion(async () =>
        {
            if (await datos.PorIdBloqueado(id, ct) is not { Estado: EstadoUsuario.Activo or EstadoUsuario.PendienteMfa } usuario ||
                await datos.Token(id, hash, TipoToken.Recuperacion, ct) is not { } token || !token.Vigente(reloj))
            {
                return false;
            }

            // No desbloquea ni reinicia los intentos: eso exige que soporte verifique la identidad.
            usuario.CambiarContrasena(nueva);
            (await datos.Configuracion(id, ct))?.RenovarCredencial();
            var ahora = reloj.GetUtcNow();
            await datos.InvalidarTokens(id, [TipoToken.Recuperacion, TipoToken.MfaAlta, TipoToken.MfaLogin], ahora, ct);
            await datos.RevocarSesiones(id, ahora, ct);
            datos.Agregar(new Auditoria("cambiar_contrasena", "usuario", reloj, actorUsuarioId: id, usuarioAfectadoId: id,
                motivo: "Recuperación por correo"));
            cola.ContrasenaCambiada(id, token.Id);
            return true;
        }, ct);
    }
}

public sealed class EnviarRecuperacion(IPersistenciaAcceso datos, IProveedorCorreo correo, EnlacesWeb web, TimeProvider reloj)
{
    public async Task Ejecutar(Guid usuarioId, Guid tokenId, CancellationToken ct)
    {
        // Se envía después de confirmar: un servidor de correo lento no debe retener la fila del usuario.
        if (await Preparar(usuarioId, tokenId, ct) is { } mensaje)
        {
            await correo.EnviarAsync(mensaje, ct);
        }
    }

    private Task<MensajeCorreo?> Preparar(Guid usuarioId, Guid tokenId, CancellationToken ct) => datos.EnTransaccion(async () =>
    {
        if (await datos.PorIdBloqueado(usuarioId, ct) is not { Estado: EstadoUsuario.Activo or EstadoUsuario.PendienteMfa } usuario ||
            await datos.TokenPorId(usuarioId, tokenId, TipoToken.Recuperacion, ct) is not { } token || !token.Vigente(reloj))
        {
            return null;
        }

        var nombre = WebUtility.HtmlEncode(usuario.Nombre);
        if (usuario.HashContrasena is null)
        {
            const string aviso = "Pediste recuperar tu contraseña, pero tu cuenta entra con Google y no tiene contraseña. Usa el botón «Continuar con Google».";
            return new MensajeCorreo(usuario.Correo, "Acceso a tu cuenta de FinGenius",
                $"Hola, {usuario.Nombre}. {aviso}", $"<p>Hola, {nombre}. {aviso}</p>");
        }

        // Un reintento genera otro enlace y deja sin valor el anterior.
        var secreto = Secretos.Crear();
        token.FijarSecreto(Secretos.Resumir(secreto), reloj);
        // El fragmento (#) no se envía al servidor: el token no queda en logs ni en la cabecera Referer.
        var enlace = $"{web.Origen}/recuperar#token={secreto}";
        const string nota = "Vence a los 30 minutos de pedirlo y sirve una sola vez. Si no lo pediste, ignora este mensaje.";
        return new MensajeCorreo(usuario.Correo, "Recupera tu contraseña de FinGenius",
            $"Hola, {usuario.Nombre}. Crea una contraseña nueva en {enlace} . {nota}",
            $"<p>Hola, {nombre}. <a href=\"{WebUtility.HtmlEncode(enlace)}\">Crea una contraseña nueva</a>.</p><p>{nota}</p>");
    }, ct);
}
