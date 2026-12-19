using FinGenius.Application;
using FinGenius.Infrastructure;
using Xunit;

namespace FinGenius.UnitTests;

public sealed class RecuperacionTests
{
    [Theory]
    [InlineData("https://app.example.test", false, "https://app.example.test")]
    [InlineData("https://app.example.test:8443/", false, "https://app.example.test:8443")]
    [InlineData("http://localhost:3000", true, "http://localhost:3000")]
    public void Origen_valido_queda_sin_barra_final(string valor, bool desarrollo, string esperado) =>
        Assert.Equal(esperado, RegistroRecuperacion.Origen(valor, desarrollo));

    [Theory]
    [InlineData(null, true)]
    [InlineData("app.example.test", false)]
    [InlineData("http://localhost:3000", false)]
    [InlineData("http://app.example.test", true)]
    [InlineData("https://app.example.test/ruta", false)]
    [InlineData("https://persona@app.example.test", false)]
    [InlineData("javascript:alert(1)", true)]
    public void Origen_invalido_impide_arrancar(string? valor, bool desarrollo) =>
        Assert.Throws<InvalidOperationException>(() => RegistroRecuperacion.Origen(valor, desarrollo));

    [Fact]
    public void Contrasena_nueva_cumple_las_reglas_del_registro()
    {
        var validador = new ValidadorNuevaContrasena(new PoliticaContrasena());
        Assert.True(validador.Validate(new SolicitudNuevaContrasena { Token = "t", Contrasena = "Ejemplo-largo-9", Confirmacion = "Ejemplo-largo-9" }).IsValid);
        Assert.Equal(["Confirmacion", "Contrasena", "Token"], validador.Validate(new SolicitudNuevaContrasena { Contrasena = "corta", Confirmacion = "otra" })
            .Errors.Select(e => e.PropertyName).Order());
    }
}
