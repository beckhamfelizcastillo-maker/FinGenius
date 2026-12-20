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
    public void Editar_la_descripcion_no_confirma_un_posible_duplicado()
    {
        var duplicado = Guid.NewGuid();
        var movimiento = new Transaccion(_datos, duplicado, _reloj);
        movimiento.Editar(_datos with { Descripcion = "Taxi" }, null, _reloj);
        Assert.Equal("por_revisar", movimiento.Estado);
        Assert.Null(movimiento.ConfirmadaEn);
        Assert.Equal(duplicado, movimiento.DuplicadoDeId);
        movimiento.Confirmar(_reloj);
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
