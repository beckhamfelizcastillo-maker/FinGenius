using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinGenius.Infrastructure.Configuraciones;

internal sealed class SesionConfiguracion : IEntityTypeConfiguration<Sesion>
{
    public void Configure(EntityTypeBuilder<Sesion> b)
    {
        b.ToTable("sesion");
        b.Property(x => x.TokenHash).HasMaxLength(128);
        b.Property(x => x.Dispositivo).HasMaxLength(120);
        b.Property(x => x.Navegador).HasMaxLength(80);
        b.Property(x => x.Ubicacion).HasMaxLength(160);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
