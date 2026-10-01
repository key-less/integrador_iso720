using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class CategoriaServiceTests
{
    private static Producto NuevoProducto(Categoria categoria, string sku) => new()
    {
        CodigoSKU = sku,
        Nombre = $"Producto {sku}",
        PrecioUnitario = 1000m,
        CostoUnitario = 800m,
        Categoria = categoria
    };

    [Fact]
    public async Task CreateAsync_NombreUnico_RetornaExito()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new CategoriaService(context);

        var result = await sut.CreateAsync(new CategoriaCreateViewModel { Nombre = "Laptops" });

        result.Success.Should().BeTrue();
        (await context.Categorias.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_NombreDuplicado_RetornaError()
    {
        using var context = TestDbContextFactory.Create();
        await TestData.AgregarCategoriaAsync(context, "Laptops");
        var sut = new CategoriaService(context);

        var result = await sut.CreateAsync(new CategoriaCreateViewModel { Nombre = "Laptops" });

        result.Success.Should().BeFalse();
        result.Message.Should().NotBeNullOrWhiteSpace();
        (await context.Categorias.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_NombreDeCategoriaInactiva_RetornaErrorSinExcepcionDeBd()
    {
        using var context = TestDbContextFactory.Create();
        var inactiva = await TestData.AgregarCategoriaAsync(context, "Laptops");
        await TestData.DesactivarAsync(context, inactiva);
        var sut = new CategoriaService(context);

        var result = await sut.CreateAsync(new CategoriaCreateViewModel { Nombre = "Laptops" });

        result.Success.Should().BeFalse();
        (await context.Categorias.IgnoreQueryFilters().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task UpdateAsync_NombreDeCategoriaInactiva_RetornaError()
    {
        using var context = TestDbContextFactory.Create();
        var inactiva = await TestData.AgregarCategoriaAsync(context, "Laptops");
        await TestData.DesactivarAsync(context, inactiva);
        var tablets = await TestData.AgregarCategoriaAsync(context, "Tablets");
        var sut = new CategoriaService(context);

        var result = await sut.UpdateAsync(tablets.Id, new CategoriaEditViewModel { Id = tablets.Id, Nombre = "Laptops", RowVersion = tablets.RowVersion });

        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task TC09_ToggleStatusAsync_CategoriaConProductosActivos_RetornaMensajeDeLaMatrizYNoDesactiva()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Laptops");
        context.Productos.Add(NuevoProducto(categoria, "SKU-001"));
        await context.SaveChangesAsync();
        var sut = new CategoriaService(context);

        var result = await sut.ToggleStatusAsync(categoria.Id);

        result.Success.Should().BeFalse();
        result.Message.Should().Be("No se puede desactivar una categoría con productos asignados");
        var categoriaDb = await context.Categorias.IgnoreQueryFilters().SingleAsync(c => c.Id == categoria.Id);
        categoriaDb.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task ToggleStatusAsync_CategoriaSinProductos_DesactivaCategoria()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Tablets");
        var sut = new CategoriaService(context);

        var result = await sut.ToggleStatusAsync(categoria.Id);

        result.Success.Should().BeTrue();
        var categoriaDb = await context.Categorias.IgnoreQueryFilters().SingleAsync(c => c.Id == categoria.Id);
        categoriaDb.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task ToggleStatusAsync_CategoriaInactiva_LaReactiva()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Tablets");
        await TestData.DesactivarAsync(context, categoria);
        context.ChangeTracker.Clear();
        var sut = new CategoriaService(context);

        var result = await sut.ToggleStatusAsync(categoria.Id);

        result.Success.Should().BeTrue();
        (await context.Categorias.SingleAsync()).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetAllAsync_IncludeInactive_RetornaActivasEInactivas()
    {
        using var context = TestDbContextFactory.Create();
        var inactiva = await TestData.AgregarCategoriaAsync(context, "Tablets");
        await TestData.DesactivarAsync(context, inactiva);
        await TestData.AgregarCategoriaAsync(context, "Laptops");
        var sut = new CategoriaService(context);

        (await sut.GetAllAsync(includeInactive: true)).Should().HaveCount(2);
        (await sut.GetAllAsync()).Should().ContainSingle().Which.Nombre.Should().Be("Laptops");
    }

    [Fact]
    public async Task GetByIdAsync_CategoriaInactiva_RetornaCategoria()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Tablets");
        await TestData.DesactivarAsync(context, categoria);
        context.ChangeTracker.Clear();
        var sut = new CategoriaService(context);

        (await sut.GetByIdAsync(categoria.Id)).Should().NotBeNull();
    }

    [Fact]
    public async Task UpdateAsync_GetByIdAsyncRetornaRowVersionVigente_ActualizaCategoria()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        context.ChangeTracker.Clear();
        var sut = new CategoriaService(context);
        var model = (await sut.GetByIdAsync(categoria.Id))!;
        model.Nombre = "Redes LAN";

        var result = await sut.UpdateAsync(categoria.Id, model);

        result.Success.Should().BeTrue();
        (await context.Categorias.AsNoTracking().SingleAsync()).Nombre.Should().Be("Redes LAN");
    }

    [Fact]
    public async Task UpdateAsync_ConRowVersionObsoleta_RetornaConflictoYNoModifica()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var versionObsoleta = categoria.RowVersion;
        categoria.Descripcion = "Editada por otro usuario";
        await context.SaveChangesAsync();
        var sut = new CategoriaService(context);

        var result = await sut.UpdateAsync(categoria.Id, new CategoriaEditViewModel { Id = categoria.Id, Nombre = "Redes LAN", RowVersion = versionObsoleta });

        result.Success.Should().BeFalse();
        result.Message.Should().Be(MensajesNegocio.ConflictoConcurrencia);
        (await context.Categorias.AsNoTracking().SingleAsync()).Nombre.Should().Be("Redes");
    }
}
