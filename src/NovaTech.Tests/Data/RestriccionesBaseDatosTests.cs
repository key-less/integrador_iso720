using Microsoft.EntityFrameworkCore;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Data;

public class RestriccionesBaseDatosTests
{
    private static Producto ProductoCon(Categoria categoria, decimal precio, decimal costo) => new()
    {
        CodigoSKU = $"SKU-{Guid.NewGuid():N}"[..20],
        Nombre = "Producto",
        PrecioUnitario = precio,
        CostoUnitario = costo,
        Categoria = categoria
    };

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public async Task Producto_PrecioOCostoNegativo_LoRechazaLaBaseDeDatos(decimal precio, decimal costo)
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        context.Productos.Add(ProductoCon(categoria, precio, costo));

        var guardar = () => context.SaveChangesAsync();

        await guardar.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Cliente_LimiteCreditoNegativo_LoRechazaLaBaseDeDatos()
    {
        using var context = TestDbContextFactory.Create();
        context.Clientes.Add(new Cliente
        {
            TipoDocumento = TipoDocumento.Pasaporte,
            NumeroDocumento = "P123",
            NombreCompleto = "Cliente",
            Email = "c@test.com",
            Telefono = "809-555-0000",
            LimiteCredito = -5000m
        });

        var guardar = () => context.SaveChangesAsync();

        await guardar.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Inventario_StockNegativo_LoRechazaLaBaseDeDatos()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = ProductoCon(categoria, 10m, 5m);
        producto.Inventario = new Inventario { CantidadStock = -1 };
        context.Productos.Add(producto);

        var guardar = () => context.SaveChangesAsync();

        await guardar.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task DetalleVenta_CantidadCero_LoRechazaLaBaseDeDatos()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = ProductoCon(categoria, 10m, 5m);
        context.Productos.Add(producto);
        var venta = await TestData.AgregarVentaAsync(context, producto, EstadoVenta.Pendiente);
        venta.Detalles.Add(new DetalleVenta { Producto = producto, Cantidad = 0, PrecioUnitario = 10m, SubTotalLinea = 0m });

        var guardar = () => context.SaveChangesAsync();

        await guardar.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Inventario_CantidadDisponible_LaCalculaLaBaseDeDatos()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = ProductoCon(categoria, 10m, 5m);
        producto.Inventario = new Inventario { CantidadStock = 20, CantidadReservada = 7 };
        context.Productos.Add(producto);
        await context.SaveChangesAsync();

        producto.Inventario.CantidadDisponible.Should().Be(13);

        producto.Inventario.CantidadReservada = 2;
        await context.SaveChangesAsync();

        producto.Inventario.CantidadDisponible.Should().Be(18);
    }

    [Fact]
    public async Task Producto_StockMinimoCeroExplicito_SePersisteComoCero()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = ProductoCon(categoria, 10m, 5m);
        producto.StockMinimo = 0;
        context.Productos.Add(producto);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        (await context.Productos.SingleAsync()).StockMinimo.Should().Be(0);
    }

    [Fact]
    public async Task Categoria_EdicionConRowVersionObsoleta_LanzaExcepcionDeConcurrencia()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var versionObsoleta = categoria.RowVersion;
        categoria.Nombre = "Redes y Telecom";
        await context.SaveChangesAsync();

        categoria.Nombre = "Redes LAN";
        context.Entry(categoria).Property(c => c.RowVersion).OriginalValue = versionObsoleta;
        var guardar = () => context.SaveChangesAsync();

        await guardar.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }
}
