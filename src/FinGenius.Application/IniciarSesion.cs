using FinGenius.Domain;

namespace FinGenius.Application;

public sealed class IniciarSesion(IPersistenciaAcceso datos, IHashContrasena hashes, DesafiosCorreo desafios,
    ContinuacionAcceso continuacion, BloqueoCuenta bloqueo)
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

            return usuario.Estado == EstadoUsuario.PendienteCorreo
                ? new(PasoAcceso.VerificarCorreo, DesafioId: await desafios.Emitir(usuario, ct))
                : await continuacion.Ejecutar(usuario, valorDispositivo, origen, ct);
        }, ct);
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
