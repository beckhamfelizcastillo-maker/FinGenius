using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinGenius.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CuentasFinancieras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cuenta_financiera",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    cuotas_pactadas = table.Column<short>(type: "smallint", nullable: true),
                    dia_corte = table.Column<short>(type: "smallint", nullable: true),
                    dia_pago = table.Column<short>(type: "smallint", nullable: true),
                    fecha_apertura = table.Column<DateOnly>(type: "date", nullable: false),
                    institucion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    limite_credito = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    moneda = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    pago_minimo = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    saldo_inicial = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ultimos_cuatro = table.Column<string>(type: "character(4)", fixedLength: true, maxLength: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cuenta_financiera", x => x.id);
                    table.CheckConstraint("ck_cuenta_credito", "cuotas_pactadas > 0 AND pago_minimo >= 0 AND limite_credito >= 0");
                    table.CheckConstraint("ck_cuenta_dias", "dia_corte BETWEEN 1 AND 31 AND dia_pago BETWEEN 1 AND 31");
                    table.CheckConstraint("ck_cuenta_digitos", "ultimos_cuatro ~ '^[0-9]{4}$'");
                    table.CheckConstraint("ck_cuenta_estado", "estado IN ('activa','archivada')");
                    table.CheckConstraint("ck_cuenta_moneda", "moneda IN ('DOP','USD')");
                    table.CheckConstraint("ck_cuenta_tipo", "tipo IN ('ahorro','corriente','efectivo','billetera_digital','tarjeta_credito','prestamo')");
                    table.ForeignKey(
                        name: "fk_cuenta_financiera_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "registro_historial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    accion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    cambio = table.Column<string>(type: "text", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_registro_historial", x => x.id);
                    table.ForeignKey(
                        name: "fk_registro_historial_cuenta_financiera_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuenta_financiera",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_registro_historial_usuarios_autor_id",
                        column: x => x.autor_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cuenta_financiera_usuario_id",
                table: "cuenta_financiera",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_historial_autor_id",
                table: "registro_historial",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_historial_cuenta_id",
                table: "registro_historial",
                column: "cuenta_id");

            migrationBuilder.Sql("""
                CREATE TRIGGER historial_solo_insercion
                    BEFORE UPDATE OR DELETE OR TRUNCATE ON public.registro_historial
                    FOR EACH STATEMENT EXECUTE FUNCTION public.rechazar_cambio_auditoria();

                GRANT SELECT, INSERT, UPDATE ON public.cuenta_financiera TO fingenius_app;
                GRANT INSERT ON public.registro_historial TO fingenius_app;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "registro_historial");

            migrationBuilder.DropTable(
                name: "cuenta_financiera");
        }
    }
}
