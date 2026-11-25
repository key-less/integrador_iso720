using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaTech.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class V31_PagoRegistrado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NotificacionesPago",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PagoId = table.Column<int>(type: "int", nullable: false),
                    NumeroRecibo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ClienteEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Asunto = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RutaArchivo = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    CreadaEn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificacionesPago", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificacionesPago_EventoId",
                table: "NotificacionesPago",
                column: "EventoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificacionesPago_PagoId",
                table: "NotificacionesPago",
                column: "PagoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NotificacionesPago");
        }
    }
}
