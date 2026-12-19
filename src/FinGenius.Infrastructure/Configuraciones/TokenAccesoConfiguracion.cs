using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinGenius.Infrastructure.Configuraciones;

internal sealed class TokenAccesoConfiguracion : IEntityTypeConfiguration<TokenAcceso>
{
    public void Configure(EntityTypeBuilder<TokenAcceso> b)
    {
        b.ToTable("token_acceso", tabla =>
        {
            tabla.HasCheckConstraint("ck_token_acceso_tipo", "tipo IN ('verificar_correo', 'mfa_alta', 'mfa_login', 'recuperacion', 'totp_usado', 'correo_fallo')");
        });
        b.Property(x => x.Tipo).HasConversion<ConversorCatalogo<TipoToken>>().HasMaxLength(24);
        b.Property(x => x.TokenHash).HasMaxLength(128);
        b.Property(x => x.IpSolicitud).HasMaxLength(45);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
