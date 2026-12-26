using FinGenius.Domain;
using Xunit;

namespace FinGenius.UnitTests;

public sealed class TransaccionTests
{
    private sealed class RelojFijo(DateTimeOffset fecha) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => fecha;
    }

    private readonly RelojFijo _reloj = new(new(2026, 12, 20, 3, 59, 59, TimeSpan.Zero));
    private readonly DatosTransaccion _datos = new(Guid.NewGuid(), "gasto", 35.1234m, new(2026, 12, 19));

    [Fact]
    public void La_fecha_limite_es_la_de_Santo_Domingo()
    {
        var siguiente = _datos with { Fecha = _datos.Fecha.AddDays(1) };
        Assert.NotNull(siguiente.Error(_reloj));
        var medianoche = new RelojFijo(_reloj.GetUtcNow().AddSeconds(1));
        Assert.Null(siguiente.Error(medianoche));
    }

    [Fact]
    public void Valida_precision_montos_tipos_y_etiquetas()
    {
        var etiqueta = Guid.NewGuid();
        DatosTransaccion[] invalidos =
        [
            _datos with { CuentaId = Guid.Empty }, _datos with { Tipo = "transferencia" },
            _datos with { Monto = -1 }, _datos with { Monto = 0 }, _datos with { Monto = 0.00001m },
            _datos with { Monto = 1000000000000000m }, _datos with { EtiquetaIds = [etiqueta, etiqueta] },
            _datos with { Partes = [new(etiqueta, -1), new(etiqueta, _datos.Monto + 1)] }
        ];
        foreach (var datos in invalidos)
            Assert.Throws<ArgumentException>(() => new Transaccion(datos, null, _reloj));
    }

    [Fact]
    public void Un_duplicado_manual_se_confirma_y_conserva_la_confirmacion_al_editar()
    {
        var duplicado = Guid.NewGuid();
        var movimiento = new Transaccion(_datos, duplicado, _reloj);
        Assert.Equal("confirmada", movimiento.Estado);
        Assert.Equal(_reloj.GetUtcNow(), movimiento.ConfirmadaEn);
        var posterior = new RelojFijo(_reloj.GetUtcNow().AddMinutes(1));
        movimiento.Editar(_datos with { Descripcion = "Taxi" }, null, posterior);
        Assert.Equal(duplicado, movimiento.DuplicadoDeId);
        movimiento.Editar(_datos with { Monto = 50 }, null, posterior);
        Assert.Null(movimiento.DuplicadoDeId);
        Assert.Equal("confirmada", movimiento.Estado);
        Assert.Equal(_reloj.GetUtcNow(), movimiento.ConfirmadaEn);
    }

    [Fact]
    public void Una_anulacion_es_definitiva_y_conserva_el_primer_motivo()
    {
        var movimiento = new Transaccion(_datos, null, _reloj);
        movimiento.Anular("Duplicado");
        movimiento.Anular("Otro");
        Assert.Equal("Duplicado", movimiento.MotivoAnulacion);
        Assert.Throws<InvalidOperationException>(() => movimiento.Confirmar(_reloj));
        Assert.Throws<InvalidOperationException>(() => movimiento.Editar(_datos, null, _reloj));
    }
}
