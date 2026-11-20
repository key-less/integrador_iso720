using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;

namespace NovaTech.Tests.Integracion;

/// <summary>
/// La interfaz no debe ofrecer enlaces que terminan en "Acceso denegado": cada rol ve en el menú, el
/// dashboard y los listados solo lo que su permiso autoriza (el servidor lo vuelve a exigir igualmente).
/// </summary>
public class MenuPorRolTests : IClassFixture<NovaTechWebFactory>
{
    private readonly NovaTechWebFactory _factory;

    public MenuPorRolTests(NovaTechWebFactory factory)
    {
        _factory = factory;
    }

    private Task SembrarClienteAsync() => _factory.EnContextoAsync(async ctx =>
    {
        ctx.Clientes.Add(new Cliente { NumeroDocumento = "MENU-" + Guid.NewGuid().ToString("N")[..8], TipoDocumento = TipoDocumento.Pasaporte, NombreCompleto = "Cliente Menu", Email = "menu@t.com", Telefono = "1" });
        return await ctx.SaveChangesAsync();
    });

    [Fact]
    public async Task Almacen_NoVeClientesNiVentas_PeroSiInventario()
    {
        await _factory.AgregarRolConUsuarioAsync(RolesSistema.Almacen, "almacen.menu@test.com");
        var cliente = await _factory.CrearClienteAutenticadoAsync("almacen.menu@test.com");

        var html = await cliente.GetStringAsync("/");

        html.Should().Contain("href=\"/Inventario\"");
        html.Should().NotContain("href=\"/Clientes\"");
        html.Should().NotContain("href=\"/Clientes/Create\"");
        html.Should().NotContain("href=\"/Productos/Create\"");
        html.Should().NotContain("href=\"/Facturacion/Nueva\"");
    }

    [Fact]
    public async Task Vendedor_EnListadosNoVeEditarNiDesactivarNiAltaDeProducto()
    {
        await SembrarClienteAsync();
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.VendedorEmail);

        var clientes = await cliente.GetStringAsync("/Clientes");
        var productos = await cliente.GetStringAsync("/Productos");

        clientes.Should().Contain("href=\"/Clientes/Create\"", "el vendedor sí puede registrar clientes");
        clientes.Should().NotContain("href=\"/Clientes/Edit/");
        clientes.Should().NotContain("data-bs-target=\"#toggleStatusModal-");
        productos.Should().NotContain("href=\"/Productos/Create\"");
    }

    [Fact]
    public async Task Administrador_VeLasAccionesDeEdicion()
    {
        await SembrarClienteAsync();
        var cliente = await _factory.CrearClienteAutenticadoAsync(NovaTechWebFactory.AdminEmail);

        var clientes = await cliente.GetStringAsync("/Clientes");

        clientes.Should().Contain("href=\"/Clientes/Edit/");
        clientes.Should().Contain("data-bs-target=\"#toggleStatusModal-");
    }
}
