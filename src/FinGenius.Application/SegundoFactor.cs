using FinGenius.Domain;

namespace FinGenius.Application;

public sealed class ConfigurarMfa(IPersistenciaAcceso datos, IServicioMfa mfa, TimeProvider reloj)
{
    /// <summary>Devuelve null si el desafío no sirve. Repetirlo antes de confirmar reemplaza el secreto.</summary>
    public Task<SecretoTotp?> Ejecutar(string? token, CancellationToken ct) => datos.EnTransaccion(async () =>
    {
        if (await DesafioMfa.Abrir(datos, token, TipoToken.MfaAlta, reloj, ct) is not { } desafio ||
            desafio.Usuario is not { Estado: EstadoUsuario.PendienteMfa, BloqueadoEn: null } usuario)
        {
            return null;
        }

        var secreto = mfa.CrearSecreto(usuario.Id, usuario.Correo);
        if (await datos.Configuracion(usuario.Id, ct) is { } configuracion)
        {
            configuracion.PrepararTotp(secreto.Cifrado);
        }
        else
        {
            datos.Agregar(new ConfiguracionSeguridad(usuario.Id, MetodoMfa.Totp, 0, secreto.Cifrado));
        }

        return secreto;
    }, ct);
}

public sealed class ConfirmarMfa(IPersistenciaAcceso datos, IServicioMfa mfa, AperturaSesion apertura, TimeProvider reloj)
{
    public Task<ResultadoMfa> Ejecutar(string? token, SolicitudConfirmarMfa entrada, DatosDispositivo origen,
        CancellationToken ct) => datos.EnTransaccion(async () =>
    {
        if (await DesafioMfa.Abrir(datos, token, TipoToken.MfaAlta, reloj, ct) is not { } desafio ||
            desafio.Usuario is not { Estado: EstadoUsuario.PendienteMfa, BloqueadoEn: null } usuario ||
            await datos.Configuracion(usuario.Id, ct) is not { SecretoMfaCifrado: { } secreto } configuracion)
        {
            return new ResultadoMfa(EstadoMfa.SinDesafio);
        }

        // No cuenta para el bloqueo: quien configura ya conoce el secreto y un reloj atrasado dejaría fuera a una cuenta nueva.
        if (!await DesafioMfa.UsarTotp(datos, mfa, usuario.Id, secreto, entrada.Codigo, reloj, ct))
        {
            return new(EstadoMfa.CodigoInvalido);
        }

        var respaldo = mfa.CrearRespaldo(usuario.Id);
        configuracion.Verificar(respaldo.Cifrado, reloj);
        usuario.ActivarMfa();
        desafio.Token.Invalidar(reloj);
        datos.Agregar(new Auditoria("activar_mfa", "configuracion_seguridad", reloj, actorUsuarioId: usuario.Id, usuarioAfectadoId: usuario.Id));
        var (sesion, dispositivo) = apertura.Abrir(usuario, configuracion, origen, confiar: false, avisar: true);
        return new(EstadoMfa.Aceptado, TokenSesion: sesion, Dispositivo: dispositivo, CodigosRespaldo: respaldo.Codigos);
    }, ct);
}

public sealed class VerificarMfa(IPersistenciaAcceso datos, IServicioMfa mfa, IProteccionDispositivo dispositivos,
    AperturaSesion apertura, BloqueoCuenta bloqueo, TimeProvider reloj)
{
    public Task<ResultadoMfa> Ejecutar(string? token, SolicitudVerificarMfa entrada, string? valorDispositivo,
        DatosDispositivo origen, CancellationToken ct) => datos.EnTransaccion(async () =>
    {
        if (await DesafioMfa.Abrir(datos, token, TipoToken.MfaLogin, reloj, ct) is not { } desafio ||
            desafio.Usuario is not { Estado: EstadoUsuario.Activo } usuario ||
            await datos.Configuracion(usuario.Id, ct) is not { VerificadoEn: not null, SecretoMfaCifrado: { } secreto } configuracion)
        {
            return new ResultadoMfa(EstadoMfa.SinDesafio);
        }

        if (usuario.BloqueadoEn is not null)
        {
            return new(EstadoMfa.Bloqueado);
        }

        var aceptado = entrada.CodigoRespaldo is { } codigo
            ? UsarRespaldo(usuario, configuracion, codigo)
            : await DesafioMfa.UsarTotp(datos, mfa, usuario.Id, secreto, entrada.Codigo!, reloj, ct);
        if (!aceptado)
        {
            bloqueo.RegistrarFallo(usuario);
            if (usuario.BloqueadoEn is null)
            {
                return new(EstadoMfa.CodigoInvalido, Usuario.MaximoIntentos - usuario.IntentosFallidos);
            }

            desafio.Token.Invalidar(reloj);
            return new(EstadoMfa.Bloqueado);
        }

        desafio.Token.Invalidar(reloj);
        var conocido = dispositivos.Leer(valorDispositivo) is { } d && d.UsuarioId == usuario.Id &&
            d.VersionCredencial == configuracion.VersionCredencial &&
            await datos.SesionPorId(usuario.Id, d.SesionId, ct) is { } referencia &&
            reloj.GetUtcNow() < referencia.Inicio + AperturaSesion.Confianza;
        var (sesion, dispositivo) = apertura.Abrir(usuario, configuracion, origen, entrada.ConfiarDispositivo, avisar: !conocido);
        return new(EstadoMfa.Aceptado, TokenSesion: sesion, Dispositivo: dispositivo);
    }, ct);

    private bool UsarRespaldo(Usuario usuario, ConfiguracionSeguridad configuracion, string codigo)
    {
        if (configuracion.RespaldoCifrado is not { } cifrado || mfa.UsarRespaldo(usuario.Id, cifrado, codigo) is not { } restante)
        {
            return false;
        }

        configuracion.ReemplazarRespaldo(restante);
        datos.Agregar(new Auditoria("usar_codigo_respaldo", "configuracion_seguridad", reloj, actorUsuarioId: usuario.Id, usuarioAfectadoId: usuario.Id));
        return true;
    }
}

public sealed class AperturaSesion(IPersistenciaAcceso datos, IProteccionDispositivo dispositivos, IColaAcceso cola, TimeProvider reloj)
{
    public static readonly TimeSpan Confianza = TimeSpan.FromDays(30);

    internal (string Sesion, string Dispositivo) Abrir(Usuario usuario, ConfiguracionSeguridad configuracion,
        DatosDispositivo origen, bool confiar, bool avisar)
    {
        usuario.RegistrarAcceso();
        var token = Secretos.Crear();
        var sesion = new Sesion(usuario.Id, Secretos.Resumir(token), origen.Nombre, reloj, origen.Navegador,
            confiableHasta: confiar ? reloj.GetUtcNow() + Confianza : null);
        datos.Agregar(sesion);
        if (avisar)
        {
            cola.DispositivoNuevo(usuario.Id, sesion.Id);
        }

        return (token, dispositivos.Crear(new(usuario.Id, sesion.Id, configuracion.VersionCredencial)));
    }
}

internal static class DesafioMfa
{
    internal static async Task<(TokenAcceso Token, Usuario Usuario)?> Abrir(IPersistenciaAcceso datos, string? token,
        TipoToken tipo, TimeProvider reloj, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        // Primero se bloquea al usuario y después se lee el token, para que dos peticiones no lo usen a la vez.
        var hash = Secretos.Resumir(token);
        return await datos.Propietario(hash, tipo, ct) is { } id && await datos.PorIdBloqueado(id, ct) is { } usuario &&
            await datos.Token(id, hash, tipo, ct) is { } encontrado && encontrado.Vigente(reloj)
                ? (encontrado, usuario)
                : null;
    }

    internal static async Task<bool> UsarTotp(IPersistenciaAcceso datos, IServicioMfa mfa, Guid usuario, byte[] secreto,
        string codigo, TimeProvider reloj, CancellationToken ct)
    {
        if (mfa.ComprobarTotp(usuario, secreto, codigo) is not { } paso)
        {
            return false;
        }

        // Un código visto por otra persona no puede volver a usarse mientras siga siendo válido.
        var hash = Secretos.Resumir($"totp:{usuario:N}:{paso}");
        if (await datos.ExisteToken(hash, ct))
        {
            return false;
        }

        datos.Agregar(new TokenAcceso(usuario, TipoToken.TotpUsado, hash, reloj.GetUtcNow().AddMinutes(2), reloj));
        return true;
    }
}
