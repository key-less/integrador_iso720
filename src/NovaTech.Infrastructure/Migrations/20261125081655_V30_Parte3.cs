using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaTech.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class V30_Parte3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClaveOperacion",
                table: "Pagos",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumeroRecibo",
                table: "Pagos",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SaldoAnterior",
                table: "Pagos",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MensajesProcesados",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ProcesadoEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Consumidor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MensajesProcesados", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MensajesSalida",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ClaveEnrutamiento = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Contenido = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PublicadoEn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Intentos = table.Column<int>(type: "int", nullable: false),
                    UltimoError = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MensajesSalida", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NotificacionesVenta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VentaId = table.Column<int>(type: "int", nullable: false),
                    ClienteEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Asunto = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RutaArchivo = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    CreadaEn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificacionesVenta", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResumenesVentasDiarios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Fecha = table.Column<DateTime>(type: "date", nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ActualizadoEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResumenesVentasDiarios", x => x.Id);
                    table.CheckConstraint("CK_ResumenesVentasDiarios_Cantidad", "[Cantidad] >= 0");
                });

            migrationBuilder.InsertData(
                table: "Secuencias",
                columns: new[] { "Id", "Clave", "FechaVencimiento", "Hasta", "Siguiente" },
                values: new object[] { 8, "REC", null, null, 1L });

            migrationBuilder.CreateIndex(
                name: "IX_Pagos_ClaveOperacion",
                table: "Pagos",
                column: "ClaveOperacion",
                unique: true,
                filter: "[ClaveOperacion] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Pagos_Fecha",
                table: "Pagos",
                column: "Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_Pagos_NumeroRecibo",
                table: "Pagos",
                column: "NumeroRecibo",
                unique: true,
                filter: "[NumeroRecibo] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MensajesProcesados_EventoId",
                table: "MensajesProcesados",
                column: "EventoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MensajesProcesados_ProcesadoEn",
                table: "MensajesProcesados",
                column: "ProcesadoEn");

            migrationBuilder.CreateIndex(
                name: "IX_MensajesSalida_EventoId",
                table: "MensajesSalida",
                column: "EventoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MensajesSalida_Pendientes",
                table: "MensajesSalida",
                column: "Id",
                filter: "[PublicadoEn] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotificacionesVenta_EventoId",
                table: "NotificacionesVenta",
                column: "EventoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificacionesVenta_VentaId",
                table: "NotificacionesVenta",
                column: "VentaId");

            migrationBuilder.CreateIndex(
                name: "IX_ResumenesVentasDiarios_Fecha",
                table: "ResumenesVentasDiarios",
                column: "Fecha",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MensajesProcesados");

            migrationBuilder.DropTable(
                name: "MensajesSalida");

            migrationBuilder.DropTable(
                name: "NotificacionesVenta");

            migrationBuilder.DropTable(
                name: "ResumenesVentasDiarios");

            migrationBuilder.DropIndex(
                name: "IX_Pagos_ClaveOperacion",
                table: "Pagos");

            migrationBuilder.DropIndex(
                name: "IX_Pagos_Fecha",
                table: "Pagos");

            migrationBuilder.DropIndex(
                name: "IX_Pagos_NumeroRecibo",
                table: "Pagos");

            migrationBuilder.DeleteData(
                table: "Secuencias",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DropColumn(
                name: "ClaveOperacion",
                table: "Pagos");

            migrationBuilder.DropColumn(
                name: "NumeroRecibo",
                table: "Pagos");

            migrationBuilder.DropColumn(
                name: "SaldoAnterior",
                table: "Pagos");
        }
    }
}
