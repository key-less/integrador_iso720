using NovaTech.Application.Services;
using NovaTech.Domain.Entities;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class DetalleYCatalogosServiceTests
{
    [Fact]
    public async Task CategoriaGetDetalleAsync_CategoriaInactiva_RetornaDatosYConteoDeProductosActivos()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        categoria.Descripcion = "Equipos de red";
        var inactivo = new Producto { CodigoSKU = "SKU-2", Nombre = "Hub", Categoria = categoria, PrecioUnitario = 5, CostoUnitario = 1 };
        context.Productos.AddRange(
            new Producto { CodigoSKU = "SKU-1", Nombre = "Switch", Categoria = categoria, PrecioUnitario = 10, CostoUnitario = 5 },
            inactivo);
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, inactivo);
        await TestData.DesactivarAsync(context, categoria);
        context.ChangeTracker.Clear();
        var sut = new CategoriaService(context);

        var detalle = await sut.GetDetalleAsync(categoria.Id);

        detalle.Should().NotBeNull();
        detalle!.Nombre.Should().Be("Redes");
        detalle.Descripcion.Should().Be("Equipos de red");
        detalle.CantidadProductos.Should().Be(1);
        detalle.IsActive.Should().BeFalse();
        detalle.ModifiedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task CategoriaGetDetalleAsync_Inexistente_RetornaNull()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new CategoriaService(context);

        (await sut.GetDetalleAsync(99999)).Should().BeNull();
    }

    [Fact]
    public async Task UsuarioGetDetalleAsync_UsuarioConRolInactivo_RetornaDatosSinHash()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Auditor");
        var usuario = await TestData.AgregarUsuarioAsync(context, rol, "auditor@test.com");
        usuario.Telefono = "809-555-0101";
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, rol);
        context.ChangeTracker.Clear();
        var sut = new UsuarioService(context, new PasswordHasher());

        var detalle = await sut.GetDetalleAsync(usuario.Id);

        detalle.Should().NotBeNull();
        detalle!.Email.Should().Be("auditor@test.com");
        detalle.Telefono.Should().Be("809-555-0101");
        detalle.RolNombre.Should().Be("Auditor");
        detalle.IsActive.Should().BeTrue();
        detalle.GetType().GetProperties().Should().NotContain(p => p.Name.Contains("Password"));
    }

    [Fact]
    public async Task UsuarioGetDetalleAsync_Inexistente_RetornaNull()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new UsuarioService(context, new PasswordHasher());

        (await sut.GetDetalleAsync(99999)).Should().BeNull();
    }

    [Fact]
    public async Task RolGetActivosAsync_RetornaSoloActivosOrdenadosPorNombre()
    {
        using var context = TestDbContextFactory.Create();
        await TestData.AgregarRolAsync(context, "Vendedor");
        await TestData.AgregarRolAsync(context, "Administrador");
        var inactivo = await TestData.AgregarRolAsync(context, "Temporal");
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new RolService(context);

        var roles = await sut.GetActivosAsync();

        roles.Select(r => r.Nombre).Should().Equal("Administrador", "Vendedor");
    }

    [Fact]
    public async Task DashboardObtenerResumenAsync_CuentaActivosYListaBajoStock()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var inactiva = await TestData.AgregarCategoriaAsync(context, "Obsoleta");
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        await TestData.AgregarUsuarioAsync(context, rol, "a@test.com");
        var usuarioInactivo = await TestData.AgregarUsuarioAsync(context, rol, "b@test.com");
        var bajoStock = new Producto
        {
            CodigoSKU = "SKU-BAJO",
            Nombre = "Router",
            Categoria = categoria,
            PrecioUnitario = 10,
            CostoUnitario = 5,
            StockMinimo = 5,
            Inventario = new Inventario { CantidadStock = 2 }
        };
        var conStock = new Producto
        {
            CodigoSKU = "SKU-OK",
            Nombre = "Switch",
            Categoria = categoria,
            PrecioUnitario = 10,
            CostoUnitario = 5,
            StockMinimo = 5,
            Inventario = new Inventario { CantidadStock = 50 }
        };
        var inactivoBajoStock = new Producto
        {
            CodigoSKU = "SKU-OFF",
            Nombre = "Hub",
            Categoria = categoria,
            PrecioUnitario = 10,
            CostoUnitario = 5,
            StockMinimo = 5,
            Inventario = new Inventario { CantidadStock = 0 }
        };
        context.Productos.AddRange(bajoStock, conStock, inactivoBajoStock);
        context.Clientes.Add(new Cliente
        {
            TipoDocumento = Domain.Enums.TipoDocumento.Pasaporte,
            NumeroDocumento = "P1",
            NombreCompleto = "Cliente",
            Email = "c@test.com",
            Telefono = "809"
        });
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, inactiva);
        await TestData.DesactivarAsync(context, usuarioInactivo);
        await TestData.DesactivarAsync(context, inactivoBajoStock);
        var sut = new DashboardService(context, new UsuarioActualFalso { Rol = NovaTech.Domain.Constants.RolesSistema.Administrador });

        var resumen = await sut.ObtenerResumenAsync();

        resumen.TotalClientes.Should().Be(1);
        resumen.TotalProductos.Should().Be(2);
        resumen.TotalCategorias.Should().Be(1);
        resumen.TotalUsuarios.Should().Be(1);
        resumen.ProductosBajoStock.Should().ContainSingle().Which.CodigoSKU.Should().Be("SKU-BAJO");
    }
}
