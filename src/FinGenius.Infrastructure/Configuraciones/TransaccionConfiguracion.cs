using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinGenius.Infrastructure.Configuraciones;

internal sealed class TransaccionConfiguracion : IEntityTypeConfiguration<Transaccion>
{
    public void Configure(EntityTypeBuilder<Transaccion> b)
    {
        b.ToTable("transaccion", t =>
        {
            t.HasCheckConstraint("ck_transaccion_tipo", "tipo IN ('ingreso', 'gasto')");
            t.HasCheckConstraint("ck_transaccion_estado", "estado IN ('confirmada','por_revisar','anulada')");
            t.HasCheckConstraint("ck_transaccion_monto", "monto > 0");
            t.HasCheckConstraint("ck_transaccion_anulacion", "(estado = 'anulada') = (motivo_anulacion IS NOT NULL)");
            t.HasCheckConstraint("ck_transaccion_origen", "origen = 'manual'");
        });
        b.HasQueryFilter(t => t.Estado != "anulada");
        b.Property(t => t.Monto).HasPrecision(19, 4);
        b.Property(t => t.Tipo).HasMaxLength(12);
        b.Property(t => t.Estado).HasMaxLength(20);
        b.Property(t => t.Origen).HasMaxLength(16);
        b.Property(t => t.Descripcion).HasMaxLength(255);
        b.Property(t => t.Comercio).HasMaxLength(150);
        b.Property(t => t.MotivoAnulacion).HasMaxLength(500);
        b.HasIndex(t => new { t.CuentaId, t.Fecha, t.Id });
        b.HasIndex(t => new { t.CuentaId, t.Monto, t.Fecha });
        b.HasOne<CuentaFinanciera>().WithMany().HasForeignKey(t => t.CuentaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Categoria>().WithMany().HasForeignKey(t => t.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Transaccion>().WithMany().HasForeignKey(t => t.DuplicadoDeId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(t => t.Partes).WithOne().HasForeignKey(p => p.TransaccionId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(t => t.Etiquetas).WithOne().HasForeignKey(e => e.TransaccionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ParteConfiguracion : IEntityTypeConfiguration<ParteTransaccion>
{
    public void Configure(EntityTypeBuilder<ParteTransaccion> b)
    {
        b.ToTable("parte_transaccion", t => t.HasCheckConstraint("ck_parte_monto", "monto > 0"));
        b.Property(p => p.Id).ValueGeneratedNever();
        b.Property(p => p.Monto).HasPrecision(19, 4);
        b.HasOne<Categoria>().WithMany().HasForeignKey(p => p.CategoriaId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EnlaceConfiguracion : IEntityTypeConfiguration<TransaccionEtiqueta>
{
    public void Configure(EntityTypeBuilder<TransaccionEtiqueta> b)
    {
        b.ToTable("transaccion_etiqueta");
        b.HasKey(e => new { e.TransaccionId, e.EtiquetaId });
        b.HasOne<Etiqueta>().WithMany().HasForeignKey(e => e.EtiquetaId).OnDelete(DeleteBehavior.Restrict);
    }
}
