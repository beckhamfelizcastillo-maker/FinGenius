using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinGenius.Infrastructure.Configuraciones;

internal sealed class CuentaConfiguracion : IEntityTypeConfiguration<CuentaFinanciera>
{
    public void Configure(EntityTypeBuilder<CuentaFinanciera> b)
    {
        b.ToTable("cuenta_financiera", t =>
        {
            t.HasCheckConstraint("ck_cuenta_estado", "estado IN ('activa','archivada')");
            t.HasCheckConstraint("ck_cuenta_moneda", "moneda IN ('DOP','USD')");
            t.HasCheckConstraint("ck_cuenta_tipo", "tipo IN ('ahorro','corriente','efectivo','billetera_digital','tarjeta_credito','prestamo')");
            t.HasCheckConstraint("ck_cuenta_dias", "dia_corte BETWEEN 1 AND 31 AND dia_pago BETWEEN 1 AND 31");
            t.HasCheckConstraint("ck_cuenta_credito", "cuotas_pactadas > 0 AND pago_minimo >= 0 AND limite_credito >= 0");
            t.HasCheckConstraint("ck_cuenta_digitos", "ultimos_cuatro ~ '^[0-9]{4}$'");
        });
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.HasQueryFilter(x => x.Estado == "activa");
        b.Property(x => x.Estado).HasMaxLength(16);
        b.Property<uint>("xmin").IsRowVersion();
        b.ComplexProperty(x => x.Datos, d =>
        {
            d.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(100);
            d.Property(x => x.Institucion).HasColumnName("institucion").HasMaxLength(100);
            d.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(20);
            d.Property(x => x.Moneda).HasColumnName("moneda").HasMaxLength(3).IsFixedLength();
            d.Property(x => x.SaldoInicial).HasColumnName("saldo_inicial").HasPrecision(19, 4);
            d.Property(x => x.FechaApertura).HasColumnName("fecha_apertura");
            d.Property(x => x.UltimosCuatro).HasColumnName("ultimos_cuatro").HasMaxLength(4).IsFixedLength();
            d.Property(x => x.DiaCorte).HasColumnName("dia_corte");
            d.Property(x => x.DiaPago).HasColumnName("dia_pago");
            d.Property(x => x.PagoMinimo).HasColumnName("pago_minimo").HasPrecision(19, 4);
            d.Property(x => x.LimiteCredito).HasColumnName("limite_credito").HasPrecision(19, 4);
            d.Property(x => x.CuotasPactadas).HasColumnName("cuotas_pactadas");
        });
    }
}

internal sealed class HistorialConfiguracion : IEntityTypeConfiguration<RegistroHistorial>
{
    public void Configure(EntityTypeBuilder<RegistroHistorial> b)
    {
        b.ToTable("registro_historial", t => t.HasCheckConstraint("ck_historial_objeto",
            "num_nonnulls(cuenta_id, categoria_id, etiqueta_id, transaccion_id) = 1"));
        b.HasOne<Transaccion>().WithMany().HasForeignKey(x => x.TransaccionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Categoria>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Etiqueta>().WithMany().HasForeignKey(x => x.EtiquetaId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Accion).HasMaxLength(30);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.AutorId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CuentaFinanciera>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
    }
}
