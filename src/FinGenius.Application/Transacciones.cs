using System.Text.Json;
using FinGenius.Domain;
using FluentValidation;

namespace FinGenius.Application;

public sealed class ValidadorTransaccion : AbstractValidator<DatosTransaccion>
{
    public ValidadorTransaccion(TimeProvider reloj) =>
        RuleFor(x => x).Custom((datos, contexto) =>
        {
            if (datos.Error(reloj) is { } error)
                contexto.AddFailure("transaccion", error);
        });
}

public sealed record Anulacion(string Motivo);

public sealed class ValidadorAnulacion : AbstractValidator<Anulacion>
{
    public ValidadorAnulacion() =>
        RuleFor(x => x.Motivo).Must(m => !string.IsNullOrWhiteSpace(m) && m.Length <= 500 && !m.Contains('\0'))
            .WithMessage("Indica un motivo de anulación de hasta 500 caracteres.");
}

public sealed record FiltrosTransaccion(DateOnly? Desde, DateOnly? Hasta, Guid? CuentaId, Guid? CategoriaId,
    Guid? EtiquetaId, string? Tipo, string? Estado, string? Buscar, int? Pagina, int? Tamano)
{
    public bool Validos() => !(Desde > Hasta) && Pagina is not <= 0 && Tamano is not (< 1 or > 100)
        && ((Pagina ?? 1) - 1L) * (Tamano ?? 25) <= int.MaxValue
        && (Tipo == null || Categoria.TipoValido(Tipo))
        && Estado is null or "confirmada" or "por_revisar" or "anulada" or "todos"
        && Buscar is not { Length: > 255 } && Buscar?.Contains('\0') != true;
}

public sealed record VistaTransaccion(Guid Id, Guid CuentaId, string Cuenta, string Moneda, string Tipo,
    decimal Monto, DateOnly Fecha, string? Descripcion, string? Comercio, Guid? CategoriaId,
    Guid[] EtiquetaIds, Partida[] Partes, string Estado, string Origen, Guid? DuplicadoDeId,
    DateTimeOffset? ConfirmadaEn, string? MotivoAnulacion)
{
    public static VistaTransaccion De(Transaccion t, CuentaFinanciera cuenta) =>
        new(t.Id, t.CuentaId, cuenta.Datos.Nombre, cuenta.Datos.Moneda, t.Tipo, t.Monto, t.Fecha,
            t.Descripcion, t.Comercio, t.CategoriaId,
            [.. t.Etiquetas.Where(e => e.Activa).Select(e => e.EtiquetaId).Order()],
            [.. t.Partes.Where(p => p.Activa).OrderBy(p => p.CategoriaId).ThenBy(p => p.Monto)
                .Select(p => new Partida(p.CategoriaId, p.Monto))],
            t.Estado, t.Origen, t.DuplicadoDeId, t.ConfirmadaEn, t.MotivoAnulacion);
}

public sealed record PaginaTransacciones(VistaTransaccion[] Elementos, int Total, int Pagina, int Tamano);
public sealed record CambioTransaccion(Guid AutorId, DateTimeOffset Fecha, string Accion, JsonElement Cambio);
public sealed record Movimiento(Transaccion Transaccion, CuentaFinanciera Cuenta)
{
    public VistaTransaccion Vista() => VistaTransaccion.De(Transaccion, Cuenta);
}

public sealed class ConflictoTransaccionException(string mensaje) : Exception(mensaje);
public sealed class FechaAnteriorAperturaException() : Exception("La fecha no puede ser anterior a la apertura de la cuenta.");

public interface IRepositorioTransacciones
{
    Task<T> Escribir<T>(Guid titular, Func<Task<T>> operacion, CancellationToken ct);
    Task<Movimiento?> Obtener(Guid titular, Guid id, CancellationToken ct);
    Task<PaginaTransacciones> Listar(Guid titular, FiltrosTransaccion filtros, CancellationToken ct);
    Task<CambioTransaccion[]> Historial(Guid titular, Guid id, CancellationToken ct);
    Task<CuentaFinanciera?> CuentaActiva(Guid titular, Guid id, CancellationToken ct);
    Task ValidarCatalogo(Guid titular, DatosTransaccion datos, VistaTransaccion? anterior, CancellationToken ct);
    Task<Guid?> PosibleDuplicado(DatosTransaccion datos, Guid? excluir, CancellationToken ct);
    void Registrar(Movimiento movimiento, VistaTransaccion? anterior, string accion);
}

public sealed class ConsultarTransacciones(IRepositorioTransacciones repo)
{
    public Task<PaginaTransacciones> Listar(Guid titular, FiltrosTransaccion filtros, CancellationToken ct) =>
        repo.Listar(titular, filtros, ct);

    public async Task<VistaTransaccion?> Obtener(Guid titular, Guid id, CancellationToken ct) =>
        (await repo.Obtener(titular, id, ct))?.Vista();

    public async Task<CambioTransaccion[]?> Historial(Guid titular, Guid id, CancellationToken ct) =>
        await repo.Obtener(titular, id, ct) is null ? null : await repo.Historial(titular, id, ct);
}

public sealed class RegistrarTransaccion(IRepositorioTransacciones repo, TimeProvider reloj)
{
    public Task<VistaTransaccion?> Ejecutar(Guid titular, DatosTransaccion datos, CancellationToken ct) =>
        repo.Escribir<VistaTransaccion?>(titular, async () =>
        {
            var cuenta = await repo.CuentaActiva(titular, datos.CuentaId, ct);
            if (cuenta is null)
                return null;
            if (datos.Fecha < cuenta.Datos.FechaApertura)
                throw new FechaAnteriorAperturaException();
            await repo.ValidarCatalogo(titular, datos, null, ct);
            var duplicado = await repo.PosibleDuplicado(datos, null, ct);
            var movimiento = new Movimiento(new Transaccion(datos, duplicado, reloj), cuenta);
            repo.Registrar(movimiento, null, "crear");
            return movimiento.Vista();
        }, ct);
}

public sealed class EditarTransaccion(IRepositorioTransacciones repo, TimeProvider reloj)
{
    public Task<VistaTransaccion?> Ejecutar(Guid titular, Guid id, DatosTransaccion datos, CancellationToken ct) =>
        repo.Escribir<VistaTransaccion?>(titular, async () =>
        {
            var original = await repo.Obtener(titular, id, ct);
            if (original is null)
                return null;
            var t = original.Transaccion;
            if (t.Estado == "anulada" || original.Cuenta.Estado != "activa")
                throw new ConflictoTransaccionException("No puedes editar una transacción anulada o de una cuenta archivada.");
            var cuenta = await repo.CuentaActiva(titular, datos.CuentaId, ct);
            if (cuenta is null)
                return null;
            var cambiaFechaOCuenta = t.Fecha != datos.Fecha || t.CuentaId != datos.CuentaId;
            if (cambiaFechaOCuenta && datos.Fecha < cuenta.Datos.FechaApertura)
                throw new FechaAnteriorAperturaException();
            var anterior = original.Vista();
            await repo.ValidarCatalogo(titular, datos, anterior, ct);
            var duplicado = cambiaFechaOCuenta || t.Monto != datos.Monto
                ? await repo.PosibleDuplicado(datos, id, ct) : t.DuplicadoDeId;
            t.Editar(datos, duplicado, reloj);
            var movimiento = new Movimiento(t, cuenta);
            var actual = movimiento.Vista();
            if (anterior with { EtiquetaIds = actual.EtiquetaIds, Partes = actual.Partes } != actual ||
                !anterior.EtiquetaIds.SequenceEqual(actual.EtiquetaIds) || !anterior.Partes.SequenceEqual(actual.Partes))
                repo.Registrar(movimiento, anterior, "editar");
            return actual;
        }, ct);
}

public sealed class ConfirmarTransaccion(IRepositorioTransacciones repo, TimeProvider reloj)
{
    public Task<VistaTransaccion?> Ejecutar(Guid titular, Guid id, CancellationToken ct) =>
        repo.Escribir<VistaTransaccion?>(titular, async () =>
        {
            var movimiento = await repo.Obtener(titular, id, ct);
            if (movimiento is null)
                return null;
            var anterior = movimiento.Vista();
            if (anterior.Estado == "anulada" || movimiento.Cuenta.Estado != "activa")
                throw new ConflictoTransaccionException("El movimiento no admite confirmación.");
            if (anterior.Estado == "por_revisar")
            {
                movimiento.Transaccion.Confirmar(reloj);
                repo.Registrar(movimiento, anterior, "confirmar");
            }
            return movimiento.Vista();
        }, ct);
}

public sealed class AnularTransaccion(IRepositorioTransacciones repo)
{
    public Task<bool> Ejecutar(Guid titular, Guid id, string motivo, CancellationToken ct) =>
        repo.Escribir(titular, async () =>
        {
            var movimiento = await repo.Obtener(titular, id, ct);
            if (movimiento is null)
                return false;
            if (movimiento.Cuenta.Estado != "activa")
                throw new ConflictoTransaccionException("No puedes anular una transacción de una cuenta archivada.");
            var anterior = movimiento.Vista();
            if (anterior.Estado != "anulada")
            {
                movimiento.Transaccion.Anular(motivo);
                repo.Registrar(movimiento, anterior, "anular");
            }
            return true;
        }, ct);
}
