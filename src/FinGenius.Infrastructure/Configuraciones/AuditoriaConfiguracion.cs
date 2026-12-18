using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinGenius.Infrastructure.Configuraciones;

internal sealed class AuditoriaConfiguracion : IEntityTypeConfiguration<Auditoria>
{
    public void Configure(EntityTypeBuilder<Auditoria> b)
    {
        b.ToTable("auditoria");
        b.Property(x => x.Accion).HasMaxLength(50);
        b.Property(x => x.Objeto).HasMaxLength(80);
        b.Property(x => x.ReferenciaObjeto).HasMaxLength(90);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ActorUsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioAfectadoId).OnDelete(DeleteBehavior.Restrict);
    }
}
