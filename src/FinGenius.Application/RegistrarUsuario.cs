using FinGenius.Domain;

namespace FinGenius.Application;

public sealed class RegistrarUsuario(IPersistenciaRegistro datos, IHashContrasena hashes, DesafiosCorreo desafios, TimeProvider reloj)
{
    public Task<Guid> Ejecutar(SolicitudRegistro entrada, CancellationToken ct)
    {
        var correo = CorreoRegistro.Normalizar(entrada.Correo);
        var hash = hashes.Crear(entrada.Contrasena);
        return datos.EnTransaccion(async () =>
        {
            var usuario = await datos.PorCorreoBloqueado(correo, ct);
            if (usuario is null)
            {
                usuario = new Usuario(correo, entrada.Nombre.Trim(), hash, null, "es", Tema.Sistema,
                    PlanUsuario.Gratuito, EstadoUsuario.PendienteCorreo, entrada.VersionTerminos, reloj);
                await datos.BloquearNuevo(usuario.Id, ct);
                datos.Agregar(usuario);
            }
            else if (usuario.Estado == EstadoUsuario.PendienteCorreo && usuario.SujetoGoogle is null)
                usuario.ReemplazarRegistro(entrada.Nombre.Trim(), hash, entrada.VersionTerminos, reloj);

            return await desafios.Emitir(usuario, ct);
        }, ct);
    }
}

public sealed class ReenviarCodigo(IPersistenciaRegistro datos, DesafiosCorreo desafios)
{
    public Task<Guid> Ejecutar(SolicitudReenvio entrada, CancellationToken ct) => datos.EnTransaccion(async () =>
    {
        var usuario = await datos.PorCorreoBloqueado(CorreoRegistro.Normalizar(entrada.Correo), ct);
        if (usuario?.Estado == EstadoUsuario.PendienteCorreo)
        {
            if (entrada.DesafioId is not Guid anterior ||
                await datos.Desafio(usuario.Id, anterior, ct) is not { UsadoEn: null })
                return await desafios.Emitir(null, ct);
        }
        return await desafios.Emitir(usuario, ct);
    }, ct);
}

public sealed class DesafiosCorreo(IPersistenciaRegistro datos, IColaRegistro cola, TimeProvider reloj)
{
    internal async Task<Guid> Emitir(Usuario? usuario, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        if (usuario?.Estado == EstadoUsuario.PendienteCorreo && usuario.SujetoGoogle is null)
        {
            await datos.InvalidarAnteriores(usuario.Id, reloj, ct);
            datos.Agregar(new TokenAcceso(usuario.Id, TipoToken.VerificarCorreo, $"pendiente:{id:N}",
                reloj.GetUtcNow().AddMinutes(10), reloj, id: id));
            cola.Codigo(usuario.Id, id);
        }
        else
            // Mantener un encolado también para las solicitudes que no deben enviar correo.
            cola.Aviso(usuario?.Id ?? Guid.NewGuid());
        return id;
    }
}
