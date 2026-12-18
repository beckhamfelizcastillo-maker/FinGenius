using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinGenius.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class IdentidadInicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "usuario",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    idioma = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    terminos_version = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    hash_contrasena = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    sujeto_google = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    foto_ref = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    tema = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    plan = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    estado = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    acepto_terminos_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    verificado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    bloqueado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    intentos_fallidos = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuario", x => x.id);
                    table.CheckConstraint("ck_usuario_correo", "correo = lower(correo)");
                    table.CheckConstraint("ck_usuario_credencial", "hash_contrasena IS NOT NULL OR sujeto_google IS NOT NULL");
                    table.CheckConstraint("ck_usuario_estado", "estado IN ('pendiente_correo', 'pendiente_mfa', 'activo', 'desactivado')");
                    table.CheckConstraint("ck_usuario_intentos_fallidos", "intentos_fallidos >= 0");
                    table.CheckConstraint("ck_usuario_plan", "plan IN ('gratuito', 'profesional')");
                    table.CheckConstraint("ck_usuario_tema", "tema IN ('claro', 'oscuro', 'sistema')");
                });

            migrationBuilder.CreateTable(
                name: "auditoria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    administrador_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    usuario_afectado_id = table.Column<Guid>(type: "uuid", nullable: true),
                    accion = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    objeto = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    referencia_objeto = table.Column<string>(type: "character varying(90)", maxLength: 90, nullable: true),
                    motivo = table.Column<string>(type: "text", nullable: true),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auditoria", x => x.id);
                    table.ForeignKey(
                        name: "fk_auditoria_usuarios_actor_usuario_id",
                        column: x => x.actor_usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_auditoria_usuarios_usuario_afectado_id",
                        column: x => x.usuario_afectado_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "configuracion_seguridad",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    metodo_mfa = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    secreto_mfa_cifrado = table.Column<byte[]>(type: "bytea", nullable: true),
                    respaldo_cifrado = table.Column<byte[]>(type: "bytea", nullable: true),
                    verificado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version_credencial = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_configuracion_seguridad", x => x.id);
                    table.CheckConstraint("ck_configuracion_seguridad_metodo_mfa", "metodo_mfa IN ('totp')");
                    table.ForeignKey(
                        name: "fk_configuracion_seguridad_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sesion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    dispositivo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    navegador = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    ubicacion = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    inicio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ultima_actividad = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    confiable_hasta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revocada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sesion", x => x.id);
                    table.ForeignKey(
                        name: "fk_sesion_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "token_acceso",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    vence_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ip_solicitud = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_token_acceso", x => x.id);
                    table.CheckConstraint("ck_token_acceso_tipo", "tipo IN ('verificar_correo', 'mfa_alta', 'mfa_login', 'recuperacion', 'totp_usado', 'correo_fallo')");
                    table.ForeignKey(
                        name: "fk_token_acceso_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_actor_usuario_id",
                table: "auditoria",
                column: "actor_usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_usuario_afectado_id",
                table: "auditoria",
                column: "usuario_afectado_id");

            migrationBuilder.CreateIndex(
                name: "ix_configuracion_seguridad_usuario_id",
                table: "configuracion_seguridad",
                column: "usuario_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sesion_token_hash",
                table: "sesion",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sesion_usuario_id",
                table: "sesion",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_token_acceso_token_hash",
                table: "token_acceso",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_token_acceso_usuario_id",
                table: "token_acceso",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_usuario_correo",
                table: "usuario",
                column: "correo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_usuario_sujeto_google",
                table: "usuario",
                column: "sujeto_google",
                unique: true);

            migrationBuilder.Sql("""
                CREATE FUNCTION public.rechazar_cambio_auditoria() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'La auditoria solo permite inserciones';
                END;
                $$;

                CREATE TRIGGER auditoria_solo_insercion
                    BEFORE UPDATE OR DELETE OR TRUNCATE ON public.auditoria
                    FOR EACH STATEMENT EXECUTE FUNCTION public.rechazar_cambio_auditoria();

                GRANT SELECT, INSERT, UPDATE ON public.usuario, public.sesion,
                    public.token_acceso, public.configuracion_seguridad TO fingenius_app;
                GRANT SELECT, INSERT ON public.auditoria TO fingenius_app;
                REVOKE ALL ON public.historial_migraciones FROM fingenius_app;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auditoria");

            migrationBuilder.Sql("DROP FUNCTION public.rechazar_cambio_auditoria();");

            migrationBuilder.DropTable(
                name: "configuracion_seguridad");

            migrationBuilder.DropTable(
                name: "sesion");

            migrationBuilder.DropTable(
                name: "token_acceso");

            migrationBuilder.DropTable(
                name: "usuario");
        }
    }
}
