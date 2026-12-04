using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaTech.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class V33_AutorizacionVentas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FechaRevision",
                table: "Ventas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoRechazo",
                table: "Ventas",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RevisadaPorId",
                table: "Ventas",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ventas_RevisadaPorId",
                table: "Ventas",
                column: "RevisadaPorId");

            migrationBuilder.AddForeignKey(
                name: "FK_Ventas_Usuarios_RevisadaPorId",
                table: "Ventas",
                column: "RevisadaPorId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Ventas_Usuarios_RevisadaPorId",
                table: "Ventas");

            migrationBuilder.DropIndex(
                name: "IX_Ventas_RevisadaPorId",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "FechaRevision",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "MotivoRechazo",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "RevisadaPorId",
                table: "Ventas");
        }
    }
}
