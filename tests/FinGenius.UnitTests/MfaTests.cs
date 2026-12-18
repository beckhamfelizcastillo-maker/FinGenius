using System.Security.Cryptography;
using FinGenius.Domain;
using FinGenius.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using OtpNet;
using Xunit;

namespace FinGenius.UnitTests;

public sealed class MfaTests
{
    private sealed class Reloj : TimeProvider
    {
        public DateTimeOffset Ahora { get; set; } = new(2026, 12, 18, 12, 0, 10, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Ahora;
    }

    private readonly Reloj _reloj = new();
    private readonly Guid _usuario = Guid.NewGuid();
    private readonly ServicioMfa _mfa;

    public MfaTests() => _mfa = new(new EphemeralDataProtectionProvider(), _reloj);

    private string Codigo(string base32, int segundos = 0) =>
        new Totp(Base32Encoding.ToBytes(base32)).ComputeTotp(_reloj.Ahora.AddSeconds(segundos).UtcDateTime);

    [Theory]
    [InlineData(-30, true)]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(-60, false)]
    [InlineData(60, false)]
    public void Totp_acepta_un_paso_a_cada_lado(int segundos, bool aceptado)
    {
        var secreto = _mfa.CrearSecreto(_usuario, "a@example.test");
        var paso = _mfa.ComprobarTotp(_usuario, secreto.Cifrado, Codigo(secreto.Base32, segundos));
        Assert.Equal(aceptado ? _reloj.Ahora.AddSeconds(segundos).ToUnixTimeSeconds() / 30 : null, paso);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12 456")]
    [InlineData("١٢٣٤٥٦")]
    public void Totp_rechaza_formatos_invalidos(string codigo)
    {
        var secreto = _mfa.CrearSecreto(_usuario, "a@example.test");
        Assert.Null(_mfa.ComprobarTotp(_usuario, secreto.Cifrado, codigo));
    }

    [Fact]
    public void Secreto_cifrado_no_sirve_en_otra_cuenta_ni_contiene_el_original()
    {
        var secreto = _mfa.CrearSecreto(_usuario, "a@example.test");
        Assert.Equal(20, Base32Encoding.ToBytes(secreto.Base32).Length);
        Assert.Equal(-1, secreto.Cifrado.AsSpan().IndexOf(Base32Encoding.ToBytes(secreto.Base32)));
        Assert.ThrowsAny<CryptographicException>(() =>
            _mfa.ComprobarTotp(Guid.NewGuid(), secreto.Cifrado, Codigo(secreto.Base32)));
    }

    [Fact]
    public void Cookie_ilegible_o_con_campos_invalidos_se_descarta()
    {
        var llavero = new EphemeralDataProtectionProvider();
        var dispositivos = new ProteccionDispositivo(llavero);
        var protector = llavero.CreateProtector("FinGenius.Dispositivo.v1");
        Assert.Null(dispositivos.Leer("!"));
        Assert.Null(dispositivos.Leer(protector.Protect("sin.guid.valido")));
        Assert.Null(dispositivos.Leer(protector.Protect($"{_usuario:N}.{Guid.NewGuid():N}.999999999999")));
    }

    [Fact]
    public void Uri_escapa_el_correo()
    {
        var secreto = _mfa.CrearSecreto(_usuario, "a+b&secret=x@example.test");
        Assert.StartsWith("otpauth://totp/FinGenius:a%2Bb%26secret%3Dx%40example.test?", secreto.Uri, StringComparison.Ordinal);
        Assert.Contains($"secret={secreto.Base32}&issuer=FinGenius", secreto.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void Respaldo_sirve_una_sola_vez_y_admite_minusculas_sin_guion()
    {
        var respaldo = _mfa.CrearRespaldo(_usuario);
        Assert.Equal(10, respaldo.Codigos.Distinct().Count());
        Assert.All(respaldo.Codigos, c => Assert.Matches("^[A-HJ-NP-Z2-9]{5}-[A-HJ-NP-Z2-9]{5}$", c));
        var cifrado = respaldo.Cifrado;
        foreach (var codigo in respaldo.Codigos)
        {
            var escrito = $" {codigo.Replace("-", "", StringComparison.Ordinal).ToLowerInvariant()} ";
            var siguiente = _mfa.UsarRespaldo(_usuario, cifrado, escrito);
            Assert.NotNull(siguiente);
            Assert.Null(_mfa.UsarRespaldo(_usuario, siguiente, escrito));
            cifrado = siguiente;
        }

        Assert.Null(_mfa.UsarRespaldo(_usuario, cifrado, ""));
    }

    [Fact]
    public void Configuracion_verificada_no_admite_otro_secreto()
    {
        var configuracion = new ConfiguracionSeguridad(_usuario, MetodoMfa.Totp, 0);
        Assert.Throws<InvalidOperationException>(() => configuracion.Verificar([1], _reloj));
        configuracion.PrepararTotp([1]);
        configuracion.PrepararTotp([2]);
        configuracion.Verificar([3], _reloj);
        Assert.Equal(_reloj.Ahora, configuracion.VerificadoEn);
        Assert.Throws<InvalidOperationException>(() => configuracion.PrepararTotp([4]));
        Assert.Throws<InvalidOperationException>(() => configuracion.Verificar([5], _reloj));
    }

    [Fact]
    public void Sesion_vence_por_inactividad_por_duracion_y_al_revocar()
    {
        var sesion = new Sesion(_usuario, "hash", "equipo", _reloj, confiableHasta: _reloj.Ahora.AddDays(30));
        var inicio = _reloj.Ahora;
        Assert.False(sesion.RegistrarActividad(inicio.AddSeconds(59)));
        Assert.True(sesion.RegistrarActividad(inicio.AddMinutes(10)));
        Assert.True(sesion.EstaVigente(inicio.AddMinutes(24)));
        Assert.False(sesion.EstaVigente(inicio.AddMinutes(25)));
        Assert.False(sesion.RegistrarActividad(inicio.AddMinutes(25)));
        for (var m = 20; m < 720; m += 10)
        {
            Assert.True(sesion.RegistrarActividad(inicio.AddMinutes(m)));
        }

        Assert.False(sesion.EstaVigente(inicio.AddHours(12)));
        sesion.Revocar(inicio.AddMinutes(711));
        Assert.False(sesion.EstaVigente(inicio.AddMinutes(711)));
        Assert.NotNull(sesion.ConfiableHasta);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("http://almacen.example.test/a", "https://boveda.example.test/b")]
    [InlineData("https://almacen.example.test/a", null)]
    public void Fuera_de_desarrollo_exige_llavero_compartido(string? blob, string? clave)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DataProtection:Blob"] = blob,
            ["DataProtection:Clave"] = clave
        }).Build();
        var entorno = new HostingEnvironment { EnvironmentName = Environments.Production };
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AgregarLlavero(configuracion, entorno));
    }
}
