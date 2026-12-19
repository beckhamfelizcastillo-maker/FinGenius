using System.Text;
using FinGenius.Domain;

namespace FinGenius.Application;

/// <param name="Organizacion">Dominio de Google Workspace que administra la cuenta, si lo hay.</param>
public sealed record IdentidadGoogle(string Sujeto, string? Correo, bool CorreoVerificado, string? Nombre, string? Organizacion = null)
{
    /// <summary>Google solo responde por el dueño actual de un correo si es de Gmail o de Workspace. En otro proveedor,
    /// la verificación puede ser antigua y el buzón haber cambiado de manos.</summary>
    internal bool AcreditaCorreo => CorreoVerificado && Correo is not null &&
        (!string.IsNullOrEmpty(Organizacion) || Correo.Trim().EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase));
}

public enum EstadoGoogle
{
    Continuar,
    CorreoNoVerificado,
    CuentaExistente,
    TerminosRequeridos
}

public sealed record ResultadoGoogle(EstadoGoogle Estado, ResultadoLogin? Acceso = null);

public sealed class EntrarConGoogle(IPersistenciaAcceso datos, ContinuacionAcceso continuacion, TimeProvider reloj)
{
    /// <param name="versionTerminos">Null si la persona no aceptó los términos: puede entrar, pero no crear una cuenta.</param>
    public Task<ResultadoGoogle> Ejecutar(IdentidadGoogle identidad, string? versionTerminos, string? valorDispositivo,
        DatosDispositivo origen, CancellationToken ct) => datos.EnTransaccion(async () =>
    {
        // Primero por el identificador estable: el correo de una cuenta de Google puede cambiar.
        if (await datos.PorSujetoGoogleBloqueado(identidad.Sujeto, ct) is { } conocido)
        {
            return new(EstadoGoogle.Continuar, await continuacion.Ejecutar(conocido, valorDispositivo, origen, ct));
        }

        if (!identidad.AcreditaCorreo || !CorreoRegistro.Valido(identidad.Correo))
        {
            return new ResultadoGoogle(EstadoGoogle.CorreoNoVerificado);
        }

        var correo = CorreoRegistro.Normalizar(identidad.Correo!);
        var usuario = await datos.PorCorreoBloqueado(correo, ct);
        if (usuario is { SujetoGoogle: { } sujeto } && sujeto == identidad.Sujeto)
        {
            // Otra petición de la misma persona la creó mientras esta esperaba.
            return new(EstadoGoogle.Continuar, await continuacion.Ejecutar(usuario, valorDispositivo, origen, ct));
        }

        if (usuario is not null && usuario.Estado != EstadoUsuario.PendienteCorreo)
        {
            return new(EstadoGoogle.CuentaExistente);
        }

        if (versionTerminos is null)
        {
            return new(EstadoGoogle.TerminosRequeridos);
        }

        var nombre = Nombre(identidad.Nombre, correo);
        if (usuario is null)
        {
            usuario = Usuario.ConGoogle(correo, nombre, identidad.Sujeto, versionTerminos, reloj);
            datos.Agregar(usuario);
        }
        else
        {
            usuario.TomarConGoogle(nombre, identidad.Sujeto, versionTerminos, reloj);
            await datos.InvalidarAnteriores(usuario.Id, reloj, ct);
        }

        datos.Agregar(new Auditoria("registrar_google", "usuario", reloj, actorUsuarioId: usuario.Id, usuarioAfectadoId: usuario.Id));
        return new(EstadoGoogle.Continuar, await continuacion.Ejecutar(usuario, valorDispositivo, origen, ct));
    }, ct);

    private static string Nombre(string? nombre, string correo)
    {
        var limpio = string.Concat((nombre ?? "").EnumerateRunes().Where(r => !Rune.IsControl(r)).Take(120)).Trim();
        return limpio.Length > 0 ? limpio : string.Concat(correo.Split('@')[0].EnumerateRunes().Take(120));
    }
}
