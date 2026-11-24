using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using NovaTech.Domain.Entities;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Data;

public class EsquemaSqlServerTests
{
    private static readonly IModel Modelo = TestDbContextFactory.CreateSqlServerModelOnly().GetService<IDesignTimeModel>().Model;

    private static IEntityType Entidad(Type tipo) => Modelo.FindEntityType(tipo)!;

    private static IEnumerable<string?> ChecksDe<T>() =>
        Entidad(typeof(T)).GetCheckConstraints().Select(c => c.Sql);

    [Fact]
    public void Productos_TieneChecksDePrecioCostoYStockMinimoNoNegativos()
    {
        ChecksDe<Producto>().Should().Contain(["[PrecioUnitario] >= 0", "[CostoUnitario] >= 0", "[StockMinimo] >= 0"]);
    }

    [Fact]
    public void Clientes_TieneCheckDeLimiteCreditoNoNegativo()
    {
        ChecksDe<Cliente>().Should().Contain("[LimiteCredito] >= 0");
    }

    [Fact]
    public void DetalleVentas_TieneChecksDeCantidadPositivaYMontosNoNegativos()
    {
        ChecksDe<DetalleVenta>().Should().Contain(["[Cantidad] > 0", "[PrecioUnitario] >= 0", "[Descuento] >= 0"]);
    }

    [Fact]
    public void Inventarios_TieneChecksDeStockNoNegativo()
    {
        ChecksDe<Inventario>().Should().Contain("[CantidadStock] >= 0");
    }

    [Fact]
    public void Inventarios_NoTieneColumnasDeReserva()
    {
        // "Reservado" nunca tuvo uso: la prefactura no aparta existencias, que se validan al emitir.
        Entidad(typeof(Inventario)).GetProperties().Select(p => p.Name)
            .Should().NotContain(["CantidadReservada", "CantidadDisponible"]);
    }

    [Fact]
    public void ComprobantesElectronicos_ENcfEsUnicoYDe13Caracteres()
    {
        var entidad = Entidad(typeof(ComprobanteElectronico));

        entidad.FindProperty(nameof(ComprobanteElectronico.ENcf))!.GetMaxLength().Should().Be(13);
        entidad.GetIndexes().Should().Contain(i => i.IsUnique && i.Properties.Single().Name == nameof(ComprobanteElectronico.ENcf));
        ChecksDe<ComprobanteElectronico>().Should().ContainSingle().Which.Should().Contain("[FacturaId] IS NOT NULL AND [NotaCreditoId] IS NULL");
    }

    [Fact]
    public void Secuencias_SiembraLosRangosFiscalesYLosContadoresInternos()
    {
        var claves = Entidad(typeof(Secuencia)).GetSeedData().Select(d => (string)d[nameof(Secuencia.Clave)]!);

        claves.Should().BeEquivalentTo(["E31", "E32", "E34", "P", "V", "F", "NC", "REC"]);
    }

    [Fact]
    public void PagosYNotasCredito_ExigenMontoPositivo()
    {
        ChecksDe<Pago>().Should().Contain("[Monto] > 0");
        ChecksDe<NotaCredito>().Should().Contain("[Monto] > 0");
        ChecksDe<DetalleNotaCredito>().Should().Contain("[Cantidad] > 0");
    }

    [Fact]
    public void TodasLasEntidades_TienenDefaultsDeAuditoria()
    {
        foreach (var entidad in Modelo.GetEntityTypes().Where(e => typeof(BaseEntity).IsAssignableFrom(e.ClrType)))
        {
            entidad.FindProperty(nameof(BaseEntity.CreatedAt))!.GetDefaultValueSql()
                .Should().Be("GETUTCDATE()", $"{entidad.ClrType.Name}.CreatedAt");
            entidad.FindProperty(nameof(BaseEntity.IsActive))!.GetDefaultValue()
                .Should().Be(true, $"{entidad.ClrType.Name}.IsActive");
        }
    }

    [Theory]
    [InlineData(typeof(Venta), nameof(Venta.FechaVenta))]
    [InlineData(typeof(Factura), nameof(Factura.FechaEmision))]
    [InlineData(typeof(Inventario), nameof(Inventario.UltimaActualizacion))]
    public void FechasDeNegocio_TienenDefaultGetUtcDate(Type tipo, string propiedad)
    {
        Entidad(tipo).FindProperty(propiedad)!.GetDefaultValueSql().Should().Be("GETUTCDATE()");
    }

    [Fact]
    public void Productos_StockMinimoTieneDefault5()
    {
        Entidad(typeof(Producto)).FindProperty(nameof(Producto.StockMinimo))!.GetDefaultValue().Should().Be(5);
    }

    [Theory]
    [InlineData(typeof(Cliente))]
    [InlineData(typeof(Producto))]
    [InlineData(typeof(Categoria))]
    [InlineData(typeof(Usuario))]
    [InlineData(typeof(Rol))]
    [InlineData(typeof(Inventario))]
    [InlineData(typeof(Venta))]
    public void EntidadesMutables_TienenRowVersion(Type tipo)
    {
        var propiedad = Entidad(tipo).FindProperty("RowVersion");

        propiedad.Should().NotBeNull();
        propiedad!.IsConcurrencyToken.Should().BeTrue();
        propiedad.ValueGenerated.Should().Be(ValueGenerated.OnAddOrUpdate);
        propiedad.GetColumnType().Should().Be("rowversion");
    }

    [Theory]
    [InlineData(typeof(Cliente), nameof(Cliente.TipoDocumento), 10)]
    [InlineData(typeof(Venta), nameof(Venta.EstadoVenta), 20)]
    [InlineData(typeof(Factura), nameof(Factura.EstadoFactura), 20)]
    [InlineData(typeof(Factura), nameof(Factura.MetodoPago), 30)]
    [InlineData(typeof(Venta), nameof(Venta.MetodoPago), 30)]
    [InlineData(typeof(Pago), nameof(Pago.MetodoPago), 30)]
    [InlineData(typeof(ComprobanteElectronico), nameof(ComprobanteElectronico.TipoEcf), 20)]
    [InlineData(typeof(ComprobanteElectronico), nameof(ComprobanteElectronico.EstadoDgii), 20)]
    [InlineData(typeof(CuentaPorCobrar), nameof(CuentaPorCobrar.EstadoCuenta), 20)]
    public void Enums_SeGuardanComoTextoConLongitudMaxima(Type tipo, string propiedad, int longitud)
    {
        var p = Entidad(tipo).FindProperty(propiedad)!;

        p.GetProviderClrType().Should().Be(typeof(string));
        p.GetMaxLength().Should().Be(longitud);
    }
}
