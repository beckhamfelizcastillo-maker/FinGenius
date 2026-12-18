using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FinGenius.Infrastructure;

public sealed class FabricaDbContext : IDesignTimeDbContextFactory<FinGeniusDbContext>
{
    public FinGeniusDbContext CreateDbContext(string[] args)
    {
        var conexion = Environment.GetEnvironmentVariable("FINGENIUS_CONEXION_MIGRADOR");
        ArgumentException.ThrowIfNullOrWhiteSpace(conexion, "FINGENIUS_CONEXION_MIGRADOR");
        var opciones = new DbContextOptionsBuilder<FinGeniusDbContext>();
        FinGeniusDbContext.Configurar(opciones, conexion);
        return new FinGeniusDbContext(opciones.Options);
    }
}
