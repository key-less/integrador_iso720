using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaTech.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class V34_CierresCaja : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CierresCaja",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    CajeroId = table.Column<int>(type: "int", nullable: false),
                    SistemaEfectivo = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SistemaTarjeta = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SistemaTransferencia = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SistemaDevoluciones = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    EfectivoDeclarado = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TarjetaDeclarado = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TransferenciaDeclarado = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Observacion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FechaEnvio = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevisadoPorId = table.Column<int>(type: "int", nullable: true),
                    FechaRevision = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MotivoRechazo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CierresCaja", x => x.Id);
                    table.CheckConstraint("CK_CierresCaja_Declarado", "[EfectivoDeclarado] >= 0 AND [TarjetaDeclarado] >= 0 AND [TransferenciaDeclarado] >= 0");
                    table.ForeignKey(
                        name: "FK_CierresCaja_Usuarios_CajeroId",
                        column: x => x.CajeroId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CierresCaja_Usuarios_RevisadoPorId",
                        column: x => x.RevisadoPorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CierresCaja_CajeroId_Fecha",
                table: "CierresCaja",
                columns: new[] { "CajeroId", "Fecha" },
                unique: true,
                filter: "[Estado] <> 'Rechazado'");

            migrationBuilder.CreateIndex(
                name: "IX_CierresCaja_RevisadoPorId",
                table: "CierresCaja",
                column: "RevisadoPorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CierresCaja");
        }
    }
}
