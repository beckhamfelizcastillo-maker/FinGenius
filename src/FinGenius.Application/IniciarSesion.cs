using FinGenius.Domain;

namespace FinGenius.Application;

public sealed class IniciarSesion(IPersistenciaAcceso datos, IHashContrasena hashes, DesafiosCorreo desafios,
    IProteccionDispositivo dispositivos, BloqueoCuenta bloqueo, TimeProvider reloj)
{
    public async Task<ResultadoLogin> Ejecutar(SolicitudLogin entrada, string? valorDispositivo, DatosDispositivo origen,
        CancellationToken ct)
    {
        var correo = CorreoRegistro.Normalizar(entrada.Correo);
        // El cálculo lento ocurre siempre, exista o no la cuenta, y fuera de la transacción.
        var previo = await datos.HashContrasena(correo, ct);
        var correcta = hashes.Verificar(entrada.Contrasena, previo);

        return await datos.EnTransaccion(async () =>
        {
            var usuario = await datos.PorCorreoBloqueado(correo, ct);
            if (usuario?.HashContrasena is null || usuario.HashContrasena != previo || usuario.Estado == EstadoUsuario.Desactivado)
            {
                return new ResultadoLogin(PasoAcceso.Rechazado);
            }

            if (!correcta)
            {
                // Siempre el mismo rechazo: decir que quedó bloqueada revelaría que la cuenta existe.
                bloqueo.RegistrarFallo(usuario);
                return new(PasoAcceso.Rechazado);
            }

            if (usuario.BloqueadoEn is not null)
            {
                return new(PasoAcceso.Bloqueado);
            }

            return usuario.Estado switch
            {
                EstadoUsuario.PendienteCorreo => new(PasoAcceso.VerificarCorreo, DesafioId: await desafios.Emitir(usuario, ct)),
                EstadoUsuario.PendienteMfa => await Desafiar(usuario, PasoAcceso.ConfigurarMfa, TipoToken.MfaAlta, 15, origen, ct),
                _ when await EsDeConfianza(usuario, valorDispositivo, ct) => Abrir(usuario, origen),
                _ => await Desafiar(usuario, PasoAcceso.ResolverMfa, TipoToken.MfaLogin, 5, origen, ct)
            };
        }, ct);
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

public sealed class BloqueoCuenta(IPersistenciaAcceso datos, IColaAcceso cola, TimeProvider reloj)
{
    /// <summary>Cuenta un fallo de contraseña o de segundo factor. Requiere la fila del usuario bloqueada.</summary>
    internal void RegistrarFallo(Usuario usuario)
    {
        if (!usuario.RegistrarFallo(reloj))
        {
            return;
        }

        datos.Agregar(new Auditoria("bloquear_cuenta", "usuario", reloj, usuarioAfectadoId: usuario.Id,
            motivo: "Intentos fallidos consecutivos"));
        cola.Bloqueo(usuario.Id);
    }
}

/// <summary>Lo ejecuta soporte con un comando del Worker. El motivo queda en la auditoría.</summary>
public sealed class DesbloquearCuenta(IPersistenciaAcceso datos, IColaAcceso cola, TimeProvider reloj)
{
    public Task<bool> Ejecutar(string correo, string motivo, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);
        return datos.EnTransaccion(async () =>
        {
            if (await datos.PorCorreoBloqueado(CorreoRegistro.Normalizar(correo), ct) is not { BloqueadoEn: not null } usuario)
            {
                return false;
            }

            usuario.Desbloquear();
            datos.Agregar(new Auditoria("desbloquear_cuenta", "usuario", reloj, usuarioAfectadoId: usuario.Id, motivo: motivo.Trim()));
            cola.Desbloqueo(usuario.Id);
            return true;
        }, ct);
    }
}
