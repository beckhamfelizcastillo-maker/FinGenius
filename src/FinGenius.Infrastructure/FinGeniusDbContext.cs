using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;

namespace FinGenius.Infrastructure;

public sealed class FinGeniusDbContext(DbContextOptions<FinGeniusDbContext> opciones) : DbContext(opciones)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Sesion> Sesiones => Set<Sesion>();
    public DbSet<TokenAcceso> TokensAcceso => Set<TokenAcceso>();
    public DbSet<ConfiguracionSeguridad> ConfiguracionesSeguridad => Set<ConfiguracionSeguridad>();
    public DbSet<Auditoria> Auditorias => Set<Auditoria>();

    public static void Configurar(DbContextOptionsBuilder opciones, string conexion) =>
        opciones.UseNpgsql(conexion, pg => pg.MigrationsHistoryTable("historial_migraciones"))
            .UseSnakeCaseNamingConvention();

    protected override void OnModelCreating(ModelBuilder modelo) =>
        modelo.ApplyConfigurationsFromAssembly(typeof(FinGeniusDbContext).Assembly);
}
