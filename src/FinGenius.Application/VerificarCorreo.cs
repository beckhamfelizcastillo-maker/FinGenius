using FinGenius.Domain;

namespace FinGenius.Application;

public sealed class VerificarCorreo(IPersistenciaRegistro datos, ICodigosCorreo codigos, TimeProvider reloj)
{
    public Task<bool> Ejecutar(SolicitudVerificacion entrada, CancellationToken ct) => datos.EnTransaccion(async () =>
    {
        if (await datos.Propietario(entrada.DesafioId, ct) is not Guid id ||
            await datos.PorIdBloqueado(id, ct) is not { Estado: EstadoUsuario.PendienteCorreo } usuario ||
            await datos.Desafio(id, entrada.DesafioId, ct) is not { } desafio || !desafio.Vigente(reloj))
            return false;

        if (!codigos.Coincide(desafio, entrada.Codigo))
        {
            var numero = await datos.Fallos(id, desafio.Id, ct) + 1;
            datos.Agregar(new TokenAcceso(id, TipoToken.CorreoFallo, $"{desafio.Id:N}:{numero}", reloj.GetUtcNow().AddMinutes(10), reloj));
            if (numero >= 5)
                desafio.Invalidar(reloj);
            return false;
        }
        if (!desafio.ConsumirCodigo(reloj))
            return false;
        usuario.VerificarCorreo(reloj);
        datos.Agregar(new Auditoria("verificar_correo", "usuario", reloj, actorUsuarioId: id, usuarioAfectadoId: id));
        return true;
    }, ct);
}
