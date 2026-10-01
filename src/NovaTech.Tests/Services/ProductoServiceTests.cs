using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class ProductoServiceTests
{
    private static Producto NuevoProducto(Categoria categoria, string sku, decimal precio, decimal costo, string? nombre = null, int stock = 0) => new()
    {
        CodigoSKU = sku,
        Nombre = nombre ?? $"Producto {sku}",
        PrecioUnitario = precio,
        CostoUnitario = costo,
        Categoria = categoria,
        Inventario = new Inventario { CantidadStock = stock }
    };

    private static ProductoCreateViewModel NuevoProductoViewModel(int categoriaId, string sku, decimal precio, decimal costo) => new()
    {
        CategoriaId = categoriaId,
        CodigoSKU = sku,
        Nombre = $"Producto {sku}",
        PrecioUnitario = precio,
        CostoUnitario = costo
    };

    [Fact]
    public async Task TC05_CreateAsync_SkuUnico_CreaProductoConInventarioEnCero()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Electronica");
        var sut = new ProductoService(context);

        var result = await sut.CreateAsync(NuevoProductoViewModel(categoria.Id, "SKU-001", 1000m, 800m));

        result.Success.Should().BeTrue();
        var producto = await context.Productos.Include(p => p.Inventario).SingleAsync();
        producto.CodigoSKU.Should().Be("SKU-001");
        producto.Inventario.Should().NotBeNull();
        producto.Inventario!.CantidadStock.Should().Be(0);
    }

    [Fact]
    public async Task CreateAsync_SkuDuplicado_RetornaError()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Electronica");
        context.Productos.Add(NuevoProducto(categoria, "SKU-001", 1000m, 800m));
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.CreateAsync(NuevoProductoViewModel(categoria.Id, "SKU-001", 1500m, 1200m));

        result.Success.Should().BeFalse();
        result.Message.Should().NotBeNullOrWhiteSpace();
        (await context.Productos.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_SkuDeProductoInactivo_RetornaErrorSinExcepcionDeBd()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Electronica");
        var inactivo = NuevoProducto(categoria, "SKU-001", 1000m, 800m);
        context.Productos.Add(inactivo);
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new ProductoService(context);

        var result = await sut.CreateAsync(NuevoProductoViewModel(categoria.Id, "SKU-001", 1500m, 1200m));

        result.Success.Should().BeFalse();
        (await context.Productos.IgnoreQueryFilters().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task TC06_CreateAsync_PrecioMenorQueCosto_RetornaMensajeDeLaMatrizYNoPersiste()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Electronica");
        var sut = new ProductoService(context);

        var result = await sut.CreateAsync(NuevoProductoViewModel(categoria.Id, "SKU-002", 100m, 150m));

        result.Success.Should().BeFalse();
        result.Message.Should().Be("El precio de venta no puede ser inferior al costo unitario");
        (await context.Productos.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TC07_BuscarAsync_SkuExacto_RetornaUnicamenteEseProducto()
    {
        using var context = TestDbContextFactory.Create();
        var servidores = await TestData.AgregarCategoriaAsync(context, "Servidores");
        context.Productos.AddRange(
            NuevoProducto(servidores, "SKU-SRV-01", 5000m, 3500m, "Dell PowerEdge R740"),
            NuevoProducto(servidores, "SKU-SRV-010", 6000m, 4000m, "HPE ProLiant DL380"),
            NuevoProducto(servidores, "XSKU-SRV-01", 700m, 450m, "Synology DS920+"));
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { TerminoBusqueda = " sku-srv-01 " });

        result.Resultados.Should().ContainSingle().Which.CodigoSKU.Should().Be("SKU-SRV-01");
    }

    [Fact]
    public async Task BuscarAsync_TerminoEnDescripcion_RetornaProducto()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var conDescripcion = NuevoProducto(categoria, "SKU-NET-01", 200m, 120m, "Ubiquiti UniFi");
        conDescripcion.Descripcion = "Access point WiFi 6 de doble banda";
        context.Productos.AddRange(conDescripcion, NuevoProducto(categoria, "SKU-NET-02", 2200m, 1500m, "Cisco Catalyst"));
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { TerminoBusqueda = "wifi 6" });

        result.Resultados.Should().ContainSingle().Which.CodigoSKU.Should().Be("SKU-NET-01");
    }

    [Fact]
    public async Task BuscarAsync_TerminoEnNombre_RetornaProducto()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        context.Productos.AddRange(
            NuevoProducto(categoria, "SKU-NET-01", 200m, 120m, "Ubiquiti UniFi"),
            NuevoProducto(categoria, "SKU-NET-02", 2200m, 1500m, "Cisco Catalyst"));
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { TerminoBusqueda = "catalyst" });

        result.Resultados.Should().ContainSingle().Which.CodigoSKU.Should().Be("SKU-NET-02");
    }

    [Fact]
    public async Task TC08_BuscarAsync_PorCategoria_RetornaSoloProductosDeEsaCategoria()
    {
        using var context = TestDbContextFactory.Create();
        var redes = await TestData.AgregarCategoriaAsync(context, "Redes");
        var computo = await TestData.AgregarCategoriaAsync(context, "Computo");
        context.Productos.AddRange(
            NuevoProducto(redes, "SKU-NET-01", 100m, 50m),
            NuevoProducto(computo, "SKU-PC-01", 100m, 50m));
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { CategoriaId = redes.Id });

        result.TotalRegistros.Should().Be(1);
        result.Resultados.Should().ContainSingle()
            .Which.CategoriaNombre.Should().Be("Redes");
    }

    [Fact]
    public async Task TC08_BuscarAsync_CategoriaYRangoDePrecio_FiltraCombinado()
    {
        using var context = TestDbContextFactory.Create();
        var redes = await TestData.AgregarCategoriaAsync(context, "Redes");
        var computo = await TestData.AgregarCategoriaAsync(context, "Computo");
        context.Productos.AddRange(
            NuevoProducto(redes, "NET-BARATO", 200m, 120m),
            NuevoProducto(redes, "NET-MEDIO", 2200m, 1500m),
            NuevoProducto(redes, "NET-CARO", 5000m, 3000m),
            NuevoProducto(computo, "PC-MEDIO", 1200m, 800m));
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { CategoriaId = redes.Id, PrecioMinimo = 500m, PrecioMaximo = 3000m });

        result.Resultados.Should().ContainSingle().Which.CodigoSKU.Should().Be("NET-MEDIO");
    }

    [Fact]
    public async Task TC08_BuscarAsync_PorRangoDePrecio_RetornaSoloProductosEnRango()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        context.Productos.AddRange(
            NuevoProducto(categoria, "P1", 50m, 20m),
            NuevoProducto(categoria, "P2", 150m, 100m),
            NuevoProducto(categoria, "P3", 300m, 200m));
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { PrecioMinimo = 100m, PrecioMaximo = 200m });

        result.Resultados.Should().ContainSingle()
            .Which.CodigoSKU.Should().Be("P2");
    }

    [Fact]
    public async Task BuscarAsync_SoloConStock_ExcluyeProductosSinExistencias()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        context.Productos.AddRange(
            NuevoProducto(categoria, "CON-STOCK", 100m, 50m, stock: 3),
            NuevoProducto(categoria, "SIN-STOCK", 100m, 50m, stock: 0));
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { SoloConStock = true });

        result.Resultados.Should().ContainSingle().Which.CodigoSKU.Should().Be("CON-STOCK");
    }

    [Fact]
    public async Task BuscarAsync_FiltroEstado_PorDefectoSoloActivos()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var inactivo = NuevoProducto(categoria, "INACTIVO", 100m, 50m);
        context.Productos.AddRange(inactivo, NuevoProducto(categoria, "ACTIVO", 100m, 50m));
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new ProductoService(context);

        var porDefecto = await sut.BuscarAsync(new ProductoFilterViewModel());
        var soloInactivos = await sut.BuscarAsync(new ProductoFilterViewModel { Estado = FiltroEstado.Inactivos });
        var todos = await sut.BuscarAsync(new ProductoFilterViewModel { Estado = FiltroEstado.Todos });

        porDefecto.Resultados.Should().ContainSingle().Which.CodigoSKU.Should().Be("ACTIVO");
        soloInactivos.Resultados.Should().ContainSingle().Which.CodigoSKU.Should().Be("INACTIVO");
        todos.TotalRegistros.Should().Be(2);
    }

    [Fact]
    public async Task BuscarAsync_Paginacion_OrdenaPorNombreYRetornaLaPaginaSolicitada()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        for (var i = 12; i >= 1; i--)
        {
            context.Productos.Add(NuevoProducto(categoria, $"SKU-{i:00}", 100m, 50m, $"Producto {i:00}"));
        }
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { PaginaActual = 2, TamanoPagina = 5 });

        result.TotalRegistros.Should().Be(12);
        result.TotalPaginas.Should().Be(3);
        result.Resultados.Select(p => p.Nombre).Should().Equal("Producto 06", "Producto 07", "Producto 08", "Producto 09", "Producto 10");
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(99, 3)]
    public async Task BuscarAsync_PaginaFueraDeRango_SeAjustaAUnaPaginaValida(int paginaSolicitada, int paginaEsperada)
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        for (var i = 1; i <= 25; i++)
        {
            context.Productos.Add(NuevoProducto(categoria, $"SKU-{i:00}", 100m, 50m));
        }
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { PaginaActual = paginaSolicitada });

        result.PaginaActual.Should().Be(paginaEsperada);
        result.Resultados.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(0, ProductoFilterViewModel.TamanoPaginaPorDefecto)]
    [InlineData(-5, ProductoFilterViewModel.TamanoPaginaPorDefecto)]
    [InlineData(1000, ProductoFilterViewModel.TamanoPaginaMaximo)]
    public async Task BuscarAsync_TamanoPaginaFueraDeRango_SeAjusta(int tamanoSolicitado, int tamanoEsperado)
    {
        using var context = TestDbContextFactory.Create();
        var sut = new ProductoService(context);

        var result = await sut.BuscarAsync(new ProductoFilterViewModel { TamanoPagina = tamanoSolicitado });

        result.TamanoPagina.Should().Be(tamanoEsperado);
        result.PaginaActual.Should().Be(1);
    }

    [Fact]
    public async Task ToggleStatusAsync_ProductoInactivo_LoReactiva()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = NuevoProducto(categoria, "SKU-001", 100m, 50m);
        context.Productos.Add(producto);
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, producto);
        context.ChangeTracker.Clear();
        var sut = new ProductoService(context);

        var result = await sut.ToggleStatusAsync(producto.Id);

        result.Success.Should().BeTrue();
        (await context.Productos.SingleAsync()).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task ToggleStatusAsync_ProductoConVentaPendiente_RetornaErrorYSigueActivo()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = NuevoProducto(categoria, "SKU-001", 100m, 50m);
        context.Productos.Add(producto);
        await TestData.AgregarVentaAsync(context, producto, EstadoVenta.Pendiente);
        var sut = new ProductoService(context);

        var result = await sut.ToggleStatusAsync(producto.Id);

        result.Success.Should().BeFalse();
        result.Message.Should().Be(MensajesNegocio.ProductoConVentasPendientes);
        context.ChangeTracker.Clear();
        (await context.Productos.SingleAsync()).IsActive.Should().BeTrue();
    }

    [Theory]
    [InlineData(EstadoVenta.Facturada)]
    [InlineData(EstadoVenta.Anulada)]
    public async Task ToggleStatusAsync_ProductoSoloConVentasCerradas_LoDesactiva(EstadoVenta estado)
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = NuevoProducto(categoria, "SKU-001", 100m, 50m);
        context.Productos.Add(producto);
        await TestData.AgregarVentaAsync(context, producto, estado);
        var sut = new ProductoService(context);

        var result = await sut.ToggleStatusAsync(producto.Id);

        result.Success.Should().BeTrue();
        context.ChangeTracker.Clear();
        (await context.Productos.IgnoreQueryFilters().SingleAsync()).IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAsync_GetByIdAsyncRetornaRowVersionVigente_ActualizaProducto()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = NuevoProducto(categoria, "SKU-NET-01", 1000m, 800m);
        context.Productos.Add(producto);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var sut = new ProductoService(context);
        var model = (await sut.GetByIdAsync(producto.Id))!;
        model.PrecioUnitario = 1100m;

        var result = await sut.UpdateAsync(producto.Id, model);

        result.Success.Should().BeTrue();
        (await context.Productos.AsNoTracking().SingleAsync()).PrecioUnitario.Should().Be(1100m);
    }

    [Fact]
    public async Task UpdateAsync_ConRowVersionObsoleta_RetornaConflictoYNoModifica()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var producto = NuevoProducto(categoria, "SKU-NET-01", 1000m, 800m);
        context.Productos.Add(producto);
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);
        var model = (await sut.GetByIdAsync(producto.Id))!;
        producto.Descripcion = "Editado por otro usuario";
        await context.SaveChangesAsync();
        model.PrecioUnitario = 1100m;

        var result = await sut.UpdateAsync(producto.Id, model);

        result.Success.Should().BeFalse();
        result.Message.Should().Be(MensajesNegocio.ConflictoConcurrencia);
        (await context.Productos.AsNoTracking().SingleAsync()).PrecioUnitario.Should().Be(1000m);
    }
}
