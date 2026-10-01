using Microsoft.EntityFrameworkCore;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Data;

public class SoftDeleteQueryFilterTests
{
    [Theory]
    [InlineData(typeof(Cliente))]
    [InlineData(typeof(Producto))]
    [InlineData(typeof(Categoria))]
    [InlineData(typeof(Usuario))]
    [InlineData(typeof(Rol))]
    public void EntidadesMaestras_TienenFiltroGlobalIsActive(Type entidad)
    {
        using var context = TestDbContextFactory.Create();

        context.Model.FindEntityType(entidad)!.GetDeclaredQueryFilters().Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(typeof(Inventario))]
    [InlineData(typeof(Venta))]
    [InlineData(typeof(DetalleVenta))]
    [InlineData(typeof(Factura))]
    [InlineData(typeof(CuentaPorCobrar))]
    public void TablasFinancierasYDeInventario_NoTienenFiltroGlobal(Type entidad)
    {
        using var context = TestDbContextFactory.Create();

        context.Model.FindEntityType(entidad)!.GetDeclaredQueryFilters().Should().BeEmpty();
    }

    [Fact]
    public async Task VentaInactiva_SigueVisibleEnConsultasRegulares()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = new Producto { CodigoSKU = "SKU-NET-01", Nombre = "Switch", PrecioUnitario = 100m, CostoUnitario = 50m, Categoria = categoria };
        context.Productos.Add(producto);
        var venta = await TestData.AgregarVentaAsync(context, producto, EstadoVenta.Anulada);
        await TestData.DesactivarAsync(context, venta);

        (await context.Ventas.CountAsync()).Should().Be(1);
        (await context.DetallesVenta.CountAsync()).Should().Be(1);
    }
}
