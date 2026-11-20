using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NovaTech.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class V25_FacturacionElectronica : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Inventarios_CantidadReservada",
                table: "Inventarios");

            migrationBuilder.DropColumn(
                name: "CantidadDisponible",
                table: "Inventarios");

            migrationBuilder.DropColumn(
                name: "CantidadReservada",
                table: "Inventarios");

            migrationBuilder.AddColumn<int>(
                name: "DiasCredito",
                table: "Ventas",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "MetodoPago",
                table: "Ventas",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Efectivo");

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Ventas",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<decimal>(
                name: "DescuentoPorcentaje",
                table: "DetalleVentas",
                type: "decimal(5,2)",
                nullable: false,
                defaultValue: 0.00m);

            migrationBuilder.CreateTable(
                name: "NotasCredito",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FacturaId = table.Column<int>(type: "int", nullable: false),
                    NumeroNota = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NCF = table.Column<string>(type: "nvarchar(19)", maxLength: 19, nullable: true),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Motivo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MontoItbis = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    EsTotal = table.Column<bool>(type: "bit", nullable: false),
                    SaldoAFavor = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotasCredito", x => x.Id);
                    table.CheckConstraint("CK_NotasCredito_Monto", "[Monto] > 0");
                    table.CheckConstraint("CK_NotasCredito_MontoItbis", "[MontoItbis] >= 0");
                    table.CheckConstraint("CK_NotasCredito_SaldoAFavor", "[SaldoAFavor] >= 0 AND [SaldoAFavor] <= [Monto]");
                    table.ForeignKey(
                        name: "FK_NotasCredito_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NotasCredito_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Pagos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CuentaPorCobrarId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MetodoPago = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Referencia = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    UsuarioId = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pagos", x => x.Id);
                    table.CheckConstraint("CK_Pagos_Monto", "[Monto] > 0");
                    table.ForeignKey(
                        name: "FK_Pagos_CuentasPorCobrar_CuentaPorCobrarId",
                        column: x => x.CuentaPorCobrarId,
                        principalTable: "CuentasPorCobrar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Secuencias",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Clave = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Siguiente = table.Column<long>(type: "bigint", nullable: false),
                    Hasta = table.Column<long>(type: "bigint", nullable: true),
                    FechaVencimiento = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Secuencias", x => x.Id);
                    table.CheckConstraint("CK_Secuencias_Siguiente", "[Siguiente] >= 1");
                });

            migrationBuilder.CreateTable(
                name: "ComprobantesElectronicos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FacturaId = table.Column<int>(type: "int", nullable: true),
                    NotaCreditoId = table.Column<int>(type: "int", nullable: true),
                    TipoEcf = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ENcf = table.Column<string>(type: "nvarchar(13)", maxLength: 13, nullable: false),
                    FechaVencimientoSecuencia = table.Column<DateTime>(type: "datetime2", nullable: false),
                    XmlFirmado = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CodigoSeguridad = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: false),
                    FechaFirma = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EsResumen = table.Column<bool>(type: "bit", nullable: false),
                    EstadoDgii = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TrackId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    MensajeDgii = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FechaRespuesta = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComprobantesElectronicos", x => x.Id);
                    table.CheckConstraint("CK_ComprobantesElectronicos_Origen", "([FacturaId] IS NOT NULL AND [NotaCreditoId] IS NULL) OR ([FacturaId] IS NULL AND [NotaCreditoId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ComprobantesElectronicos_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ComprobantesElectronicos_NotasCredito_NotaCreditoId",
                        column: x => x.NotaCreditoId,
                        principalTable: "NotasCredito",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DetalleNotasCredito",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NotaCreditoId = table.Column<int>(type: "int", nullable: false),
                    DetalleVentaId = table.Column<int>(type: "int", nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DetalleNotasCredito", x => x.Id);
                    table.CheckConstraint("CK_DetalleNotasCredito_Cantidad", "[Cantidad] > 0");
                    table.CheckConstraint("CK_DetalleNotasCredito_Importe", "[Importe] >= 0");
                    table.ForeignKey(
                        name: "FK_DetalleNotasCredito_DetalleVentas_DetalleVentaId",
                        column: x => x.DetalleVentaId,
                        principalTable: "DetalleVentas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DetalleNotasCredito_NotasCredito_NotaCreditoId",
                        column: x => x.NotaCreditoId,
                        principalTable: "NotasCredito",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Secuencias",
                columns: new[] { "Id", "Clave", "FechaVencimiento", "Hasta", "Siguiente" },
                values: new object[,]
                {
                    { 1, "E31", new DateTime(2027, 12, 31, 0, 0, 0, 0, DateTimeKind.Unspecified), 5000L, 1L },
                    { 2, "E32", new DateTime(2027, 12, 31, 0, 0, 0, 0, DateTimeKind.Unspecified), 5000L, 1L },
                    { 3, "E34", new DateTime(2027, 12, 31, 0, 0, 0, 0, DateTimeKind.Unspecified), 5000L, 1L },
                    { 4, "P", null, null, 1L },
                    { 5, "V", null, null, 1L },
                    { 6, "F", null, null, 1L },
                    { 7, "NC", null, null, 1L }
                });

            // Datos existentes: la forma de pago vivía solo en la factura; la venta la necesita ahora para la prefactura.
            migrationBuilder.Sql("""
                UPDATE v
                SET v.MetodoPago = f.MetodoPago,
                    v.DiasCredito = CASE WHEN f.MetodoPago = 'Credito' THEN DATEDIFF(day, f.FechaEmision, f.FechaVencimiento) ELSE 0 END
                FROM Ventas v
                INNER JOIN Facturas f ON f.VentaId = v.Id;
                """);

            // Los contadores internos continúan después del último número ya usado (V-AAAA-000042 -> 43).
            migrationBuilder.Sql("""
                UPDATE Secuencias
                SET Siguiente = ISNULL((SELECT MAX(TRY_CAST(RIGHT(NumeroVenta, 6) AS bigint)) FROM Ventas WHERE NumeroVenta LIKE 'V-%'), 0) + 1
                WHERE Clave = 'V';

                UPDATE Secuencias
                SET Siguiente = ISNULL((SELECT MAX(TRY_CAST(RIGHT(NumeroFactura, 6) AS bigint)) FROM Facturas WHERE NumeroFactura LIKE 'F-%'), 0) + 1
                WHERE Clave = 'F';
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_DetalleVentas_DescuentoPorcentaje",
                table: "DetalleVentas",
                sql: "[DescuentoPorcentaje] >= 0 AND [DescuentoPorcentaje] <= 100");

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesElectronicos_ENcf",
                table: "ComprobantesElectronicos",
                column: "ENcf",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesElectronicos_FacturaId",
                table: "ComprobantesElectronicos",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesElectronicos_NotaCreditoId",
                table: "ComprobantesElectronicos",
                column: "NotaCreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_DetalleNotasCredito_DetalleVentaId",
                table: "DetalleNotasCredito",
                column: "DetalleVentaId");

            migrationBuilder.CreateIndex(
                name: "IX_DetalleNotasCredito_NotaCreditoId",
                table: "DetalleNotasCredito",
                column: "NotaCreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_NotasCredito_FacturaId",
                table: "NotasCredito",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_NotasCredito_NumeroNota",
                table: "NotasCredito",
                column: "NumeroNota",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotasCredito_UsuarioId",
                table: "NotasCredito",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Pagos_CuentaPorCobrarId",
                table: "Pagos",
                column: "CuentaPorCobrarId");

            migrationBuilder.CreateIndex(
                name: "IX_Secuencias_Clave",
                table: "Secuencias",
                column: "Clave",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ComprobantesElectronicos");

            migrationBuilder.DropTable(
                name: "DetalleNotasCredito");

            migrationBuilder.DropTable(
                name: "Pagos");

            migrationBuilder.DropTable(
                name: "Secuencias");

            migrationBuilder.DropTable(
                name: "NotasCredito");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DetalleVentas_DescuentoPorcentaje",
                table: "DetalleVentas");

            migrationBuilder.DropColumn(
                name: "DiasCredito",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "MetodoPago",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "DescuentoPorcentaje",
                table: "DetalleVentas");

            migrationBuilder.AddColumn<int>(
                name: "CantidadReservada",
                table: "Inventarios",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CantidadDisponible",
                table: "Inventarios",
                type: "int",
                nullable: false,
                computedColumnSql: "[CantidadStock] - [CantidadReservada]",
                stored: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Inventarios_CantidadReservada",
                table: "Inventarios",
                sql: "[CantidadReservada] >= 0");
        }
    }
}
