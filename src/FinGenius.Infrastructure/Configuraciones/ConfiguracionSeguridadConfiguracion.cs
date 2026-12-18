using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinGenius.Infrastructure.Configuraciones;

internal sealed class ConfiguracionSeguridadConfiguracion : IEntityTypeConfiguration<ConfiguracionSeguridad>
{
    public void Configure(EntityTypeBuilder<ConfiguracionSeguridad> b)
    {
        b.ToTable("configuracion_seguridad", tabla =>
        {
            tabla.HasCheckConstraint("ck_configuracion_seguridad_metodo_mfa", "metodo_mfa IN ('totp')");
        });
        b.Property(x => x.MetodoMfa).HasConversion<ConversorCatalogo<MetodoMfa>>().HasMaxLength(24);
        b.HasIndex(x => x.UsuarioId).IsUnique();
        b.HasOne<Usuario>().WithOne().HasForeignKey<ConfiguracionSeguridad>(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
