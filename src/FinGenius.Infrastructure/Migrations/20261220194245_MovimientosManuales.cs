using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinGenius.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MovimientosManuales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_historial_objeto",
                table: "registro_historial");

            migrationBuilder.AddColumn<Guid>(
                name: "transaccion_id",
                table: "registro_historial",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "transaccion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: true),
                    monto = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    tipo = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    origen = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    comercio = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    duplicado_de_id = table.Column<Guid>(type: "uuid", nullable: true),
                    confirmada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    motivo_anulacion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transaccion", x => x.id);
                    table.CheckConstraint("ck_transaccion_anulacion", "(estado = 'anulada') = (motivo_anulacion IS NOT NULL)");
                    table.CheckConstraint("ck_transaccion_estado", "estado IN ('confirmada','por_revisar','anulada')");
                    table.CheckConstraint("ck_transaccion_monto", "monto > 0");
                    table.CheckConstraint("ck_transaccion_origen", "origen = 'manual'");
                    table.CheckConstraint("ck_transaccion_tipo", "tipo IN ('ingreso', 'gasto')");
                    table.ForeignKey(
                        name: "fk_transaccion_categoria_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categoria",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transaccion_cuenta_financiera_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuenta_financiera",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transaccion_transaccion_duplicado_de_id",
                        column: x => x.duplicado_de_id,
                        principalTable: "transaccion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "parte_transaccion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaccion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_parte_transaccion", x => x.id);
                    table.CheckConstraint("ck_parte_monto", "monto > 0");
                    table.ForeignKey(
                        name: "fk_parte_transaccion_categoria_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categoria",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_parte_transaccion_transaccion_transaccion_id",
                        column: x => x.transaccion_id,
                        principalTable: "transaccion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transaccion_etiqueta",
                columns: table => new
                {
                    transaccion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    etiqueta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transaccion_etiqueta", x => new { x.transaccion_id, x.etiqueta_id });
                    table.ForeignKey(
                        name: "fk_transaccion_etiqueta_etiqueta_etiqueta_id",
                        column: x => x.etiqueta_id,
                        principalTable: "etiqueta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transaccion_etiqueta_transaccion_transaccion_id",
                        column: x => x.transaccion_id,
                        principalTable: "transaccion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_registro_historial_transaccion_id",
                table: "registro_historial",
                column: "transaccion_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_historial_objeto",
                table: "registro_historial",
                sql: "num_nonnulls(cuenta_id, categoria_id, etiqueta_id, transaccion_id) = 1");

            migrationBuilder.CreateIndex(
                name: "ix_parte_transaccion_categoria_id",
                table: "parte_transaccion",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_parte_transaccion_transaccion_id",
                table: "parte_transaccion",
                column: "transaccion_id");

            migrationBuilder.CreateIndex(
                name: "ix_transaccion_categoria_id",
                table: "transaccion",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_transaccion_cuenta_id_fecha_id",
                table: "transaccion",
                columns: new[] { "cuenta_id", "fecha", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_transaccion_cuenta_id_monto_fecha",
                table: "transaccion",
                columns: new[] { "cuenta_id", "monto", "fecha" });

            migrationBuilder.CreateIndex(
                name: "ix_transaccion_duplicado_de_id",
                table: "transaccion",
                column: "duplicado_de_id");

            migrationBuilder.CreateIndex(
                name: "ix_transaccion_etiqueta_etiqueta_id",
                table: "transaccion_etiqueta",
                column: "etiqueta_id");

            migrationBuilder.AddForeignKey(
                name: "fk_registro_historial_transaccion_transaccion_id",
                table: "registro_historial",
                column: "transaccion_id",
                principalTable: "transaccion",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                GRANT SELECT, INSERT, UPDATE ON public.transaccion, public.parte_transaccion,
                    public.transaccion_etiqueta TO fingenius_app;

                CREATE VIEW public.historial_transaccion AS
                    SELECT id, transaccion_id, autor_id, fecha, accion, cambio
                    FROM public.registro_historial WHERE transaccion_id IS NOT NULL;
                GRANT SELECT ON public.historial_transaccion TO fingenius_app;

                CREATE FUNCTION public.validar_partidas() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE movimiento uuid;
                BEGIN
                    IF TG_TABLE_NAME = 'transaccion' THEN
                        movimiento := NEW.id;
                    ELSE
                        movimiento := NEW.transaccion_id;
                        IF TG_OP = 'UPDATE' AND OLD.transaccion_id <> movimiento THEN
                            RAISE EXCEPTION 'Una partida no puede cambiar de movimiento';
                        END IF;
                    END IF;
                    IF (SELECT sum(monto) FROM public.parte_transaccion
                        WHERE transaccion_id = movimiento AND activa)
                        <> (SELECT monto FROM public.transaccion WHERE id = movimiento) THEN
                        RAISE EXCEPTION 'Las partidas no suman el monto de la transacción' USING ERRCODE = '23514';
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER validar_total_transaccion AFTER INSERT OR UPDATE ON public.transaccion
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.validar_partidas();
                CREATE CONSTRAINT TRIGGER validar_total_partidas AFTER INSERT OR UPDATE ON public.parte_transaccion
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.validar_partidas();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT FROM public.transaccion) THEN
                        RAISE EXCEPTION 'No se puede revertir HU07 con transacciones registradas.';
                    END IF;
                END $$;
                DROP VIEW public.historial_transaccion;
                DROP TRIGGER validar_total_transaccion ON public.transaccion;
                DROP TRIGGER validar_total_partidas ON public.parte_transaccion;
                DROP FUNCTION public.validar_partidas();
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_registro_historial_transaccion_transaccion_id",
                table: "registro_historial");

            migrationBuilder.DropTable(
                name: "parte_transaccion");

            migrationBuilder.DropTable(
                name: "transaccion_etiqueta");

            migrationBuilder.DropTable(
                name: "transaccion");

            migrationBuilder.DropIndex(
                name: "ix_registro_historial_transaccion_id",
                table: "registro_historial");

            migrationBuilder.DropCheckConstraint(
                name: "ck_historial_objeto",
                table: "registro_historial");

            migrationBuilder.DropColumn(
                name: "transaccion_id",
                table: "registro_historial");

            migrationBuilder.AddCheckConstraint(
                name: "ck_historial_objeto",
                table: "registro_historial",
                sql: "num_nonnulls(cuenta_id, categoria_id, etiqueta_id) = 1");
        }
    }
}
