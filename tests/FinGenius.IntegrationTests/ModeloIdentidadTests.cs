using FinGenius.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FinGenius.IntegrationTests;

public sealed class ModeloIdentidadTests
{
    [Fact]
    public void El_modelo_coincide_con_el_snapshot_de_migraciones()
    {
        var opciones = new DbContextOptionsBuilder<FinGeniusDbContext>();
        FinGeniusDbContext.Configurar(opciones, "Host=127.0.0.1;Database=fingenius");
        using var db = new FinGeniusDbContext(opciones.Options);
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
