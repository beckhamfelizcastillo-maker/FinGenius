using System.Xml.Linq;
using Xunit;

namespace FinGenius.UnitTests;

public class DependenciasTests
{
    [Theory]
    [InlineData("Domain", "")]
    [InlineData("Application", "Domain")]
    [InlineData("Infrastructure", "Application")]
    [InlineData("Api", "Application,Infrastructure")]
    [InlineData("Worker", "Application,Infrastructure")]
    public void Proyecto_declara_las_referencias_de_su_capa(string capa, string dependencias)
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz != null && !File.Exists(Path.Combine(raiz.FullName, "FinGenius.slnx")))
        {
            raiz = raiz.Parent;
        }

        Assert.NotNull(raiz);
        var src = Path.Combine(raiz.FullName, "src");
        var directorio = Path.Combine(src, $"FinGenius.{capa}");
        var proyecto = XDocument.Load(Path.Combine(directorio, $"FinGenius.{capa}.csproj"));
        var referencias = proyecto.Descendants("ProjectReference")
            .Select(r => Path.GetFullPath((string)r.Attribute("Include")!, directorio))
            .Order(StringComparer.Ordinal);
        var esperadas = dependencias.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(d => Path.Combine(src, $"FinGenius.{d}", $"FinGenius.{d}.csproj"))
            .Order(StringComparer.Ordinal);

        Assert.Equal(esperadas, referencias);
        if (capa == "Domain")
        {
            Assert.Equal("Microsoft.NET.Sdk", (string?)proyecto.Root?.Attribute("Sdk"));
            Assert.Empty(proyecto.Descendants("PackageReference"));
            Assert.Empty(proyecto.Descendants("FrameworkReference"));
        }
    }
}
