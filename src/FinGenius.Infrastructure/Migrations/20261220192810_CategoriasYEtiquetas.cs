using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinGenius.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CategoriasYEtiquetas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "cuenta_id",
                table: "registro_historial",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "categoria_id",
                table: "registro_historial",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "etiqueta_id",
                table: "registro_historial",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "categoria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    tipo = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    categoria_padre_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reasignar_a_id = table.Column<Guid>(type: "uuid", nullable: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categoria", x => x.id);
                    table.CheckConstraint("ck_categoria_destino", "reasignar_a_id IS NULL OR (NOT activa AND reasignar_a_id <> id)");
                    table.CheckConstraint("ck_categoria_nombre", "btrim(nombre) <> ''");
                    table.CheckConstraint("ck_categoria_padre", "categoria_padre_id <> id");
                    table.CheckConstraint("ck_categoria_tipo", "tipo IN ('ingreso', 'gasto')");
                    table.ForeignKey(
                        name: "fk_categoria_categoria_categoria_padre_id",
                        column: x => x.categoria_padre_id,
                        principalTable: "categoria",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_categoria_categoria_reasignar_a_id",
                        column: x => x.reasignar_a_id,
                        principalTable: "categoria",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_categoria_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "etiqueta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_etiqueta", x => x.id);
                    table.CheckConstraint("ck_etiqueta_nombre", "btrim(nombre) <> ''");
                    table.ForeignKey(
                        name: "fk_etiqueta_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_registro_historial_categoria_id",
                table: "registro_historial",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_historial_etiqueta_id",
                table: "registro_historial",
                column: "etiqueta_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_historial_objeto",
                table: "registro_historial",
                sql: "num_nonnulls(cuenta_id, categoria_id, etiqueta_id) = 1");

            migrationBuilder.CreateIndex(
                name: "ix_categoria_categoria_padre_id",
                table: "categoria",
                column: "categoria_padre_id");

            migrationBuilder.CreateIndex(
                name: "ix_categoria_reasignar_a_id",
                table: "categoria",
                column: "reasignar_a_id");

            migrationBuilder.CreateIndex(
                name: "ix_categoria_usuario_id",
                table: "categoria",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_etiqueta_usuario_id_nombre",
                table: "etiqueta",
                columns: new[] { "usuario_id", "nombre" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_registro_historial_categoria_categoria_id",
                table: "registro_historial",
                column: "categoria_id",
                principalTable: "categoria",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_registro_historial_etiqueta_etiqueta_id",
                table: "registro_historial",
                column: "etiqueta_id",
                principalTable: "etiqueta",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                INSERT INTO public.categoria (id, nombre, tipo, categoria_padre_id, activa) VALUES
                    ('17000000-0000-4000-8000-000000000001', 'Alimentación', 'gasto', NULL, true),
                    ('17000000-0000-4000-8000-000000000002', 'Hogar', 'gasto', NULL, true),
                    ('17000000-0000-4000-8000-000000000003', 'Servicios', 'gasto', NULL, true),
                    ('17000000-0000-4000-8000-000000000004', 'Transporte', 'gasto', NULL, true),
                    ('17000000-0000-4000-8000-000000000005', 'Salud', 'gasto', NULL, true),
                    ('17000000-0000-4000-8000-000000000006', 'Suscripciones', 'gasto', NULL, true),
                    ('17000000-0000-4000-8000-000000000007', 'Otros', 'gasto', NULL, true),
                    ('17000000-0000-4000-8000-000000000008', 'Salario', 'ingreso', NULL, true),
                    ('17000000-0000-4000-8000-000000000009', 'Ingresos adicionales', 'ingreso', NULL, true),
                    ('17000000-0000-4000-8000-000000000010', 'Supermercado', 'gasto', '17000000-0000-4000-8000-000000000001', true),
                    ('17000000-0000-4000-8000-000000000011', 'Restaurantes', 'gasto', '17000000-0000-4000-8000-000000000001', true),
                    ('17000000-0000-4000-8000-000000000012', 'Colmado', 'gasto', '17000000-0000-4000-8000-000000000001', true),
                    ('17000000-0000-4000-8000-000000000013', 'Alquiler', 'gasto', '17000000-0000-4000-8000-000000000002', true),
                    ('17000000-0000-4000-8000-000000000014', 'Limpieza', 'gasto', '17000000-0000-4000-8000-000000000002', true),
                    ('17000000-0000-4000-8000-000000000015', 'Mantenimiento', 'gasto', '17000000-0000-4000-8000-000000000002', true),
                    ('17000000-0000-4000-8000-000000000016', 'Luz', 'gasto', '17000000-0000-4000-8000-000000000003', true),
                    ('17000000-0000-4000-8000-000000000017', 'Agua', 'gasto', '17000000-0000-4000-8000-000000000003', true),
                    ('17000000-0000-4000-8000-000000000018', 'Internet', 'gasto', '17000000-0000-4000-8000-000000000003', true),
                    ('17000000-0000-4000-8000-000000000019', 'Teléfono', 'gasto', '17000000-0000-4000-8000-000000000003', true),
                    ('17000000-0000-4000-8000-000000000020', 'Combustible', 'gasto', '17000000-0000-4000-8000-000000000004', true),
                    ('17000000-0000-4000-8000-000000000021', 'Taxi', 'gasto', '17000000-0000-4000-8000-000000000004', true),
                    ('17000000-0000-4000-8000-000000000022', 'Peajes', 'gasto', '17000000-0000-4000-8000-000000000004', true),
                    ('17000000-0000-4000-8000-000000000023', 'Medicamentos', 'gasto', '17000000-0000-4000-8000-000000000005', true),
                    ('17000000-0000-4000-8000-000000000024', 'Consultas', 'gasto', '17000000-0000-4000-8000-000000000005', true),
                    ('17000000-0000-4000-8000-000000000025', 'Streaming', 'gasto', '17000000-0000-4000-8000-000000000006', true),
                    ('17000000-0000-4000-8000-000000000026', 'Software', 'gasto', '17000000-0000-4000-8000-000000000006', true),
                    ('17000000-0000-4000-8000-000000000027', 'Regalos', 'gasto', '17000000-0000-4000-8000-000000000007', true),
                    ('17000000-0000-4000-8000-000000000028', 'Varios', 'gasto', '17000000-0000-4000-8000-000000000007', true);

                GRANT SELECT, INSERT, UPDATE ON public.categoria, public.etiqueta TO fingenius_app;
                ALTER TABLE public.categoria ENABLE ROW LEVEL SECURITY;
                CREATE POLICY leer_categorias ON public.categoria FOR SELECT TO fingenius_app USING (true);
                CREATE POLICY crear_propias ON public.categoria FOR INSERT TO fingenius_app
                    WITH CHECK (usuario_id IS NOT NULL);
                CREATE POLICY editar_propias ON public.categoria FOR UPDATE TO fingenius_app
                    USING (usuario_id IS NOT NULL) WITH CHECK (usuario_id IS NOT NULL);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT FROM public.categoria WHERE usuario_id IS NOT NULL)
                        OR EXISTS (SELECT FROM public.etiqueta) THEN
                        RAISE EXCEPTION 'No se puede revertir HU17 con datos personales de catálogo.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_registro_historial_categoria_categoria_id",
                table: "registro_historial");

            migrationBuilder.DropForeignKey(
                name: "fk_registro_historial_etiqueta_etiqueta_id",
                table: "registro_historial");

            migrationBuilder.DropTable(
                name: "categoria");

            migrationBuilder.DropTable(
                name: "etiqueta");

            migrationBuilder.DropIndex(
                name: "ix_registro_historial_categoria_id",
                table: "registro_historial");

            migrationBuilder.DropIndex(
                name: "ix_registro_historial_etiqueta_id",
                table: "registro_historial");

            migrationBuilder.DropCheckConstraint(
                name: "ck_historial_objeto",
                table: "registro_historial");

            migrationBuilder.DropColumn(
                name: "categoria_id",
                table: "registro_historial");

            migrationBuilder.DropColumn(
                name: "etiqueta_id",
                table: "registro_historial");

            migrationBuilder.Sql("ALTER TABLE public.registro_historial ALTER COLUMN cuenta_id SET NOT NULL");
        }
    }
}
