using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaTech.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class V32_EmisorFactura : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UsuarioEmisorId",
                table: "Facturas",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_UsuarioEmisorId",
                table: "Facturas",
                column: "UsuarioEmisorId");

            migrationBuilder.AddForeignKey(
                name: "FK_Facturas_Usuarios_UsuarioEmisorId",
                table: "Facturas",
                column: "UsuarioEmisorId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Facturas_Usuarios_UsuarioEmisorId",
                table: "Facturas");

            migrationBuilder.DropIndex(
                name: "IX_Facturas_UsuarioEmisorId",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "UsuarioEmisorId",
                table: "Facturas");
        }
    }
}
