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
    public async Task SeedAsync_ProductosSemilla_CumplenPrecioMayorOIgualQueCostoYTienenInventario()
    {
        using var context = TestDbContextFactory.Create();

        await DbInitializer.SeedAsync(context);

        var productos = await context.Productos.Include(p => p.Inventario).ToListAsync();
        productos.Should().AllSatisfy(p =>
        {
            p.PrecioUnitario.Should().BeGreaterThanOrEqualTo(p.CostoUnitario);
            p.Inventario.Should().NotBeNull();
            p.Inventario!.CantidadDisponible.Should().Be(p.Inventario.CantidadStock - p.Inventario.CantidadReservada);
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
