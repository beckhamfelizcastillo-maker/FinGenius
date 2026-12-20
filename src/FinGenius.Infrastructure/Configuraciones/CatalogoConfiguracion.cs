using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinGenius.Infrastructure.Configuraciones;

internal sealed class CategoriaConfiguracion : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> b)
    {
        b.ToTable("categoria", t =>
        {
            t.HasCheckConstraint("ck_categoria_tipo", "tipo IN ('ingreso', 'gasto')");
            t.HasCheckConstraint("ck_categoria_padre", "categoria_padre_id <> id");
            t.HasCheckConstraint("ck_categoria_destino", "reasignar_a_id IS NULL OR (NOT activa AND reasignar_a_id <> id)");
            t.HasCheckConstraint("ck_categoria_nombre", "btrim(nombre) <> ''");
        });
        b.Property(c => c.Nombre).HasMaxLength(80);
        b.Property(c => c.Tipo).HasMaxLength(12);
        b.HasOne<Usuario>().WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Categoria>().WithMany().HasForeignKey(c => c.CategoriaPadreId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Categoria>().WithMany().HasForeignKey(c => c.ReasignarAId).OnDelete(DeleteBehavior.Restrict);
        b.HasQueryFilter(c => c.Activa);
    }
}

internal sealed class EtiquetaConfiguracion : IEntityTypeConfiguration<Etiqueta>
{
    public void Configure(EntityTypeBuilder<Etiqueta> b)
    {
        b.ToTable("etiqueta", t => t.HasCheckConstraint("ck_etiqueta_nombre", "btrim(nombre) <> ''"));
        b.Property(e => e.Nombre).HasMaxLength(80);
        b.HasOne<Usuario>().WithMany().HasForeignKey(e => e.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(e => new { e.UsuarioId, e.Nombre }).IsUnique();
        b.HasQueryFilter(e => e.Activa);
    }
}
