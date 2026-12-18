using FinGenius.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinGenius.Infrastructure.Configuraciones;

internal sealed class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("usuario", tabla =>
        {
            tabla.HasCheckConstraint("ck_usuario_credencial", "hash_contrasena IS NOT NULL OR sujeto_google IS NOT NULL");
            tabla.HasCheckConstraint("ck_usuario_correo", "correo = lower(correo)");
            tabla.HasCheckConstraint("ck_usuario_intentos_fallidos", "intentos_fallidos >= 0");
            tabla.HasCheckConstraint("ck_usuario_tema", "tema IN ('claro', 'oscuro', 'sistema')");
            tabla.HasCheckConstraint("ck_usuario_plan", "plan IN ('gratuito', 'profesional')");
            tabla.HasCheckConstraint("ck_usuario_estado", "estado IN ('pendiente_correo', 'pendiente_mfa', 'activo', 'desactivado')");
        });
        b.Property(x => x.Correo).HasMaxLength(254);
        b.Property(x => x.Nombre).HasMaxLength(120);
        b.Property(x => x.HashContrasena).HasMaxLength(255);
        b.Property(x => x.SujetoGoogle).HasMaxLength(255);
        b.Property(x => x.FotoRef).HasMaxLength(255);
        b.Property(x => x.Idioma).HasMaxLength(5);
        b.Property(x => x.Tema).HasConversion<ConversorCatalogo<Tema>>().HasMaxLength(15);
        b.Property(x => x.Plan).HasConversion<ConversorCatalogo<PlanUsuario>>().HasMaxLength(20);
        b.Property(x => x.Estado).HasConversion<ConversorCatalogo<EstadoUsuario>>().HasMaxLength(24);
        b.Property(x => x.TerminosVersion).HasMaxLength(24);
        b.HasIndex(x => x.Correo).IsUnique();
        b.HasIndex(x => x.SujetoGoogle).IsUnique();
    }
}
