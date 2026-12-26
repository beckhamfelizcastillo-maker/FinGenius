using FinGenius.Domain;
using Xunit;

namespace FinGenius.UnitTests;

public sealed class CuentaFinancieraTests
{
    private static readonly DatosCuenta Datos = new("Viajes", "ahorro", "USD", 0m, new(2026, 1, 1));

    [Fact]
    public void Una_cuenta_archivada_conserva_sus_datos()
    {
        var cuenta = new CuentaFinanciera(Guid.NewGuid(), Datos);
        cuenta.Archivar();
        Assert.Throws<InvalidOperationException>(() => cuenta.Editar(Datos with { Nombre = "Otra" }));
        Assert.Equal(Datos, cuenta.Datos);
    }

    [Fact]
    public void Rechaza_datos_invalidos_sin_modificar_la_cuenta()
    {
        var cuenta = new CuentaFinanciera(Guid.NewGuid(), Datos);
        DatosCuenta[] invalidos =
        [
            Datos with { Nombre = "  " }, Datos with { Tipo = "otra" }, Datos with { Moneda = "EUR" },
            Datos with { SaldoInicial = 0.00001m }, Datos with { SaldoInicial = 1000000000000000m },
            Datos with { DiaPago = 32 }, Datos with { DiaCorte = 0 }, Datos with { UltimosCuatro = "12A4" },
            Datos with { CuotasPactadas = -1 }, Datos with { LimiteCredito = -1 }, Datos with { PagoMinimo = -1 }
        ];
        foreach (var datos in invalidos)
            Assert.Throws<ArgumentException>(() => cuenta.Editar(datos));
        Assert.Equal(Datos, cuenta.Datos);
    }

    [Fact]
    public void El_plan_profesional_admite_mas_de_quince_cuentas() =>
        Assert.True(CuentaFinanciera.PuedeCrear(PlanUsuario.Profesional, 15));
}
