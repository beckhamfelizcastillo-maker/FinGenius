using FinGenius.Domain;
using Xunit;

namespace FinGenius.UnitTests;

public sealed class CatalogoTests
{
    [Fact]
    public void Desactivar_conserva_nombre_y_destino_y_bloquea_edicion()
    {
        var categoria = new Categoria(Guid.NewGuid(), " Sueldo ", "ingreso");
        var destino = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => categoria.Desactivar(categoria.Id));
        categoria.Desactivar(destino);
        Assert.Throws<InvalidOperationException>(() => categoria.Actualizar("Nuevo", "ingreso", null));
        Assert.Equal("Sueldo", categoria.Nombre);
        Assert.Equal(destino, categoria.ReasignarAId);
    }

    [Fact]
    public void Etiqueta_archivada_conserva_el_nombre()
    {
        var etiqueta = new Etiqueta(Guid.NewGuid(), " Casa ");
        etiqueta.Archivar();
        Assert.Throws<InvalidOperationException>(() => etiqueta.Renombrar("Otra"));
        Assert.Equal("Casa", etiqueta.Nombre);
    }

    [Fact]
    public void Valida_el_limite_de_caracteres_de_postgres()
    {
        Assert.True(NombreCatalogo.EsValido(new string('a', 79) + "𠮷"));
        Assert.False(NombreCatalogo.EsValido(new string('a', 81)));
        Assert.False(NombreCatalogo.EsValido("a\0b"));
    }
}
