using Microsoft.EntityFrameworkCore;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Seed;

public class DbInitializerTests
{
    private const string CategoriaRedes = "Redes y Telecomunicaciones";

    [Fact]
    public async Task SeedAsync_ClientesSemilla_PasanLosValidadoresDeDocumento()
    {
        using var context = TestDbContextFactory.Create();

        await DbInitializer.SeedAsync(context);

        var clientes = await context.Clientes.ToListAsync();
        clientes.Should().NotBeEmpty();
        clientes.Should().AllSatisfy(c =>
            DocumentoIdentidadValidator.Validar(c.TipoDocumento, c.NumeroDocumento)
                .Should().BeNull($"{c.TipoDocumento} {c.NumeroDocumento} debe ser válido"));
    }

    [Fact]
    public async Task TC07_SeedAsync_IncluyeElServidorSkuSrv01()
    {
        using var context = TestDbContextFactory.Create();

        await DbInitializer.SeedAsync(context);

        var servidor = await context.Productos.Include(p => p.Categoria).SingleAsync(p => p.CodigoSKU == "SKU-SRV-01");
        servidor.Categoria.Nombre.Should().Be("Servidores y Almacenamiento");
    }

    [Fact]
    public async Task TC08_SeedAsync_IncluyeProductosDeRedesDentroYFueraDelRango500a3000()
    {
        using var context = TestDbContextFactory.Create();

        await DbInitializer.SeedAsync(context);

        var preciosRedes = await context.Productos
            .Where(p => p.Categoria.Nombre == CategoriaRedes)
            .Select(p => p.PrecioUnitario)
            .ToListAsync();
        preciosRedes.Count(p => p is >= 500m and <= 3000m).Should().BeGreaterThanOrEqualTo(2);
        preciosRedes.Should().Contain(p => p < 500m || p > 3000m);
    }

    [Fact]
    public async Task TC08_SeedAsync_EnRedesSoloTresSkuQuedanEntre500Y3000Pesos()
    {
        using var context = TestDbContextFactory.Create();

        await DbInitializer.SeedAsync(context);

        var enRango = await context.Productos
            .Where(p => p.Categoria.Nombre == CategoriaRedes && p.PrecioUnitario >= 500m && p.PrecioUnitario <= 3000m)
            .Select(p => p.CodigoSKU)
            .ToListAsync();
        enRango.Should().BeEquivalentTo(["SKU-NET-001", "SKU-NET-003", "SKU-NET-004"], "es el resultado documentado de TC-08");
    }

    [Fact]
    public async Task SeedAsync_CatalogoDeElectronicos_CubreSeisCategoriasConSkuUnicos()
    {
        using var context = TestDbContextFactory.Create();

        await DbInitializer.SeedAsync(context);

        var productos = await context.Productos.Include(p => p.Categoria).ToListAsync();
        productos.Select(p => p.CodigoSKU).Should().OnlyHaveUniqueItems();
        productos.Select(p => p.Categoria.Nombre).Distinct().Should().HaveCount(6);
        productos.Should().Contain(p => p.Categoria.Nombre == "Celulares y Tablets");
        productos.Should().AllSatisfy(p => p.Descripcion.Should().NotBeNullOrWhiteSpace());
    }

    [Fact]
    public async Task SeedAsync_BaseConCatalogoPrevio_AgregaLosSkuQueFaltanSinTocarLosExistentes()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, CategoriaRedes);
        context.Productos.Add(new NovaTech.Domain.Entities.Producto
        {
            CategoriaId = categoria.Id,
            CodigoSKU = "SKU-NET-001",
            Nombre = "Nombre editado por el usuario",
            PrecioUnitario = 1234m,
            CostoUnitario = 1000m,
            Inventario = new NovaTech.Domain.Entities.Inventario { CantidadStock = 3 }
        });
        await context.SaveChangesAsync();

        await DbInitializer.SeedAsync(context);

        var existente = await context.Productos.Include(p => p.Inventario).SingleAsync(p => p.CodigoSKU == "SKU-NET-001");
        existente.Nombre.Should().Be("Nombre editado por el usuario");
        existente.PrecioUnitario.Should().Be(1234m);
        existente.Inventario!.CantidadStock.Should().Be(3);
        (await context.Categorias.CountAsync(c => c.Nombre == CategoriaRedes)).Should().Be(1);
        (await context.Productos.AnyAsync(p => p.CodigoSKU == "SKU-CEL-001")).Should().BeTrue();
    }

    [Fact]
    public async Task SeedAsync_ProductosSemilla_CumplenPrecioMayorOIgualQueCostoYTienenInventario()
    {
        using var context = TestDbContextFactory.Create();

        await DbInitializer.SeedAsync(context);

        var productos = await context.Productos.Include(p => p.Inventario).ToListAsync();
        productos.Should().AllSatisfy(p =>
        {
            p.PrecioUnitario.Should().BeGreaterThanOrEqualTo(p.CostoUnitario);
            p.Inventario.Should().NotBeNull();
            p.Inventario!.CantidadStock.Should().BeGreaterThan(0);
        });
    }

    [Fact]
    public async Task SeedAsync_CreaRolesDelSistemaSinUsuarios()
    {
        using var context = TestDbContextFactory.Create();

        await DbInitializer.SeedAsync(context);

        (await context.Roles.Select(r => r.Nombre).ToListAsync()).Should().Contain(RolesSistema.Administrador);
        (await context.Usuarios.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task SeedAsync_EjecutadoDosVeces_NoDuplicaDatos()
    {
        using var context = TestDbContextFactory.Create();

        await DbInitializer.SeedAsync(context);
        var conteos = (await context.Roles.CountAsync(), await context.Categorias.CountAsync(), await context.Productos.CountAsync(), await context.Clientes.CountAsync());
        await DbInitializer.SeedAsync(context);

        (await context.Roles.CountAsync(), await context.Categorias.CountAsync(), await context.Productos.CountAsync(), await context.Clientes.CountAsync())
            .Should().Be(conteos);
    }
}
