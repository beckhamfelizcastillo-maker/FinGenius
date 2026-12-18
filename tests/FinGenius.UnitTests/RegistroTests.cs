using System.Security.Cryptography;
using FinGenius.Application;
using FinGenius.Domain;
using FinGenius.Infrastructure;
using Microsoft.Extensions.Options;
using Xunit;

namespace FinGenius.UnitTests;

public class RegistroTests
{
    [Fact]
    public void Politica_aplica_ambos_limites_numero_y_especial()
    {
        var politica = new PoliticaContrasena(14);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PoliticaContrasena(7));
        Assert.True(politica.Cumple(new string('a', 12) + "9!"));
        Assert.True(politica.Cumple(new string('a', 126) + "9!"));
        Assert.False(politica.Cumple(new string('a', 127) + "9!"));
        Assert.False(politica.Cumple(new string('a', 11) + "9!"));
        Assert.False(politica.Cumple(new string('a', 14) + "9"));
        Assert.False(politica.Cumple(new string('a', 14) + "!"));
        Assert.False(politica.Cumple("🪙🪙🪙🪙🪙🪙9!"));
    }

    [Fact]
    public void Hash_versionado_verifica_y_usa_sal_independiente()
    {
        var hashes = new HashContrasena();
        var clave = Guid.NewGuid().ToString();
        var primero = hashes.Crear(clave);
        var segundo = hashes.Crear(clave);
        Assert.NotEqual(primero.Split('$')[3], segundo.Split('$')[3]);
        Assert.True(hashes.Verificar(clave, primero));
        Assert.False(hashes.Verificar(clave + "x", primero));
        Assert.False(hashes.Verificar(clave, "formato desconocido"));
    }

    [Fact]
    public void Hash_ilegible_tambien_realiza_el_trabajo_lento()
    {
        var hashes = new HashContrasena();
        TimeSpan Medir(string? hash)
        {
            var inicio = System.Diagnostics.Stopwatch.GetTimestamp();
            Assert.False(hashes.Verificar("incorrecta", hash));
            return System.Diagnostics.Stopwatch.GetElapsedTime(inicio);
        }

        // Compara con la misma máquina y descarta el calentamiento. Solo detecta la omisión completa del PBKDF2.
        Medir(null);
        var referencia = Enumerable.Range(0, 3).Select(_ => Medir(null)).Min();
        Assert.True(Medir("formato desconocido") > referencia / 10);
        Assert.True(Medir("v1$pbkdf2-sha256$600000$?$?") > referencia / 10);
    }

    [Fact]
    public void Hmac_liga_el_codigo_a_usuario_desafio_y_clave()
    {
        static CodigosCorreo Crear() => new(Options.Create(new OpcionesIdentidad
        {
            ClaveCodigos = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        }));
        var codigos = Crear();
        var usuario = Guid.NewGuid();
        var desafio = Guid.NewGuid();
        var codigo = codigos.Generar();
        Assert.Matches("^[0-9]{6}$", codigo);
        var hash = codigos.Calcular(usuario, desafio, codigo);
        Assert.Equal(hash, codigos.Calcular(usuario, desafio, codigo));
        Assert.NotEqual(hash, codigos.Calcular(Guid.NewGuid(), desafio, codigo));
        Assert.NotEqual(hash, codigos.Calcular(usuario, Guid.NewGuid(), codigo));
        Assert.NotEqual(hash, Crear().Calcular(usuario, desafio, codigo));
        var otroTipo = new TokenAcceso(usuario, TipoToken.CorreoFallo, hash, TimeProvider.System.GetUtcNow().AddMinutes(1),
            TimeProvider.System, id: desafio);
        Assert.False(codigos.Coincide(otroTipo, codigo));
    }

    [Fact]
    public void Validadores_informan_los_campos_y_normalizan_el_correo()
    {
        var errores = new ValidadorRegistro(new PoliticaContrasena()).Validate(new SolicitudRegistro { Confirmacion = "otra" });
        Assert.Equal(6, errores.Errors.Select(e => e.PropertyName).Distinct().Count());
        var reenvio = new ValidadorReenvio();
        Assert.True(reenvio.Validate(new SolicitudReenvio("  ALTA@Example.ORG ")).IsValid);
        Assert.Equal("alta@example.org", CorreoRegistro.Normalizar("  ALTA@Example.ORG "));
        Assert.False(reenvio.Validate(new SolicitudReenvio("Persona <alta@example.org>")).IsValid);
        Assert.False(new ValidadorVerificacion().Validate(new SolicitudVerificacion { DesafioId = Guid.NewGuid(), Codigo = "１２３４５６" }).IsValid);
    }

    [Fact]
    public void Verificacion_cierra_registro_y_desafio()
    {
        var reloj = TimeProvider.System;
        var usuario = new Usuario("a@b.co", "Ana", "hash", null, "es", Tema.Sistema, PlanUsuario.Gratuito, EstadoUsuario.PendienteCorreo, "v1", reloj);
        usuario.ReemplazarRegistro("Luisa", "otro", "v2", reloj);
        Assert.Equal(("Luisa", "otro", "v2"), (usuario.Nombre, usuario.HashContrasena, usuario.TerminosVersion));
        usuario.VerificarCorreo(reloj);
        Assert.Equal(EstadoUsuario.PendienteMfa, usuario.Estado);
        Assert.NotNull(usuario.VerificadoEn);
        Assert.Throws<InvalidOperationException>(() => usuario.VerificarCorreo(reloj));
        Assert.Throws<InvalidOperationException>(() => usuario.ReemplazarRegistro("X", "hash", "v1", reloj));

        var id = Guid.NewGuid();
        var t = new TokenAcceso(usuario.Id, TipoToken.VerificarCorreo, "pendiente", reloj.GetUtcNow().AddMinutes(10), reloj, id: id);
        Assert.Equal(id, t.Id);
        t.ActualizarCodigo("nuevo", reloj);
        t.ConsumirCodigo(reloj);
        Assert.False(t.Vigente(reloj));
        Assert.False(t.ActualizarCodigo("otro", reloj));
        Assert.False(t.ConsumirCodigo(reloj));
    }
}
