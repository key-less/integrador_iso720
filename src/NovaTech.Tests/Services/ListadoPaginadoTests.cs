using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class ListadoPaginadoTests
{
    private static Cliente NuevoCliente(int indice, string? nombre = null) => new()
    {
        TipoDocumento = TipoDocumento.Pasaporte,
        NumeroDocumento = $"PAS{indice:D5}",
        NombreCompleto = nombre ?? $"Cliente {indice:D2}",
        Email = $"cliente{indice}@test.com",
        Telefono = "809-555-0100"
    };

    private static async Task AgregarClientesAsync(ApplicationDbContext context, int cantidad)
    {
        context.Clientes.AddRange(Enumerable.Range(1, cantidad).Select(i => NuevoCliente(i)));
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task ClientesListarAsync_PrimeraPagina_RetornaTamanoPorDefectoOrdenadoPorNombre()
    {
        using var context = TestDbContextFactory.Create();
        await AgregarClientesAsync(context, 12);
        var sut = new ClienteService(context);

        var resultado = await sut.ListarAsync(new ConsultaListado());

        resultado.TotalRegistros.Should().Be(12);
        resultado.TotalPaginas.Should().Be(2);
        resultado.PaginaActual.Should().Be(1);
        resultado.TamanoPagina.Should().Be(ConsultaListado.TamanoPaginaPorDefecto);
        resultado.Items.Select(c => c.NombreCompleto).Should().HaveCount(10).And.BeInAscendingOrder();
    }

    [Fact]
    public async Task ClientesListarAsync_SegundaPagina_RetornaRestantes()
    {
        using var context = TestDbContextFactory.Create();
        await AgregarClientesAsync(context, 12);
        var sut = new ClienteService(context);

        var resultado = await sut.ListarAsync(new ConsultaListado { Pagina = 2 });

        resultado.Items.Select(c => c.NombreCompleto).Should().Equal("Cliente 11", "Cliente 12");
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(99, 2)]
    public async Task ClientesListarAsync_PaginaFueraDeRango_SeAjustaAlRangoValido(int pagina, int esperada)
    {
        using var context = TestDbContextFactory.Create();
        await AgregarClientesAsync(context, 12);
        var sut = new ClienteService(context);

        var resultado = await sut.ListarAsync(new ConsultaListado { Pagina = pagina });

        resultado.PaginaActual.Should().Be(esperada);
        resultado.Items.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(0, ConsultaListado.TamanoPaginaPorDefecto)]
    [InlineData(5, 5)]
    [InlineData(1000, ConsultaListado.TamanoPaginaMaximo)]
    public async Task ClientesListarAsync_TamanoPagina_SeLimita(int solicitado, int esperado)
    {
        using var context = TestDbContextFactory.Create();
        await AgregarClientesAsync(context, 3);
        var sut = new ClienteService(context);

        var resultado = await sut.ListarAsync(new ConsultaListado { TamanoPagina = solicitado });

        resultado.TamanoPagina.Should().Be(esperado);
    }

    [Fact]
    public async Task ClientesListarAsync_SinRegistros_RetornaPaginaUnoVacia()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new ClienteService(context);

        var resultado = await sut.ListarAsync(new ConsultaListado { Pagina = 4 });

        resultado.Items.Should().BeEmpty();
        resultado.TotalPaginas.Should().Be(0);
        resultado.PaginaActual.Should().Be(1);
    }

    [Theory]
    [InlineData("pas00007")]
    [InlineData("CLIENTE 07")]
    [InlineData("cliente7@TEST.com")]
    [InlineData("  Cliente 07  ")]
    public async Task ClientesListarAsync_Busqueda_CoincideDocumentoNombreOEmailSinDistinguirMayusculas(string busqueda)
    {
        using var context = TestDbContextFactory.Create();
        await AgregarClientesAsync(context, 12);
        var sut = new ClienteService(context);

        var resultado = await sut.ListarAsync(new ConsultaListado { Busqueda = busqueda });

        resultado.Items.Should().ContainSingle().Which.NumeroDocumento.Should().Be("PAS00007");
    }

    [Fact]
    public async Task ClientesListarAsync_Busqueda_CoincideRazonSocial()
    {
        using var context = TestDbContextFactory.Create();
        var cliente = NuevoCliente(1);
        cliente.RazonSocial = "Comercial Hispaniola SRL";
        context.Clientes.AddRange(cliente, NuevoCliente(2));
        await context.SaveChangesAsync();
        var sut = new ClienteService(context);

        var resultado = await sut.ListarAsync(new ConsultaListado { Busqueda = "hispaniola" });

        resultado.Items.Should().ContainSingle().Which.Id.Should().Be(cliente.Id);
    }

    [Fact]
    public async Task ClientesListarAsync_FiltroEstado_SeparaActivosEInactivos()
    {
        using var context = TestDbContextFactory.Create();
        var inactivo = NuevoCliente(1);
        context.Clientes.AddRange(inactivo, NuevoCliente(2));
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new ClienteService(context);

        (await sut.ListarAsync(new ConsultaListado())).Items.Should().ContainSingle().Which.IsActive.Should().BeTrue();
        (await sut.ListarAsync(new ConsultaListado { Estado = FiltroEstado.Inactivos })).Items.Should().ContainSingle().Which.Id.Should().Be(inactivo.Id);
        (await sut.ListarAsync(new ConsultaListado { Estado = FiltroEstado.Todos })).Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task CategoriasListarAsync_BusquedaYEstado_FiltraYCuentaProductosActivos()
    {
        using var context = TestDbContextFactory.Create();
        var redes = await TestData.AgregarCategoriaAsync(context, "Redes");
        var inactiva = await TestData.AgregarCategoriaAsync(context, "Redes Legacy");
        await TestData.AgregarCategoriaAsync(context, "Laptops");
        context.Productos.Add(new Producto { CodigoSKU = "SKU-R1", Nombre = "Switch", CategoriaId = redes.Id, PrecioUnitario = 10, CostoUnitario = 5 });
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, inactiva);
        var sut = new CategoriaService(context);

        var todas = await sut.ListarAsync(new ConsultaListado { Busqueda = "redes", Estado = FiltroEstado.Todos });
        var activas = await sut.ListarAsync(new ConsultaListado { Busqueda = "redes" });

        todas.Items.Select(c => c.Nombre).Should().Equal("Redes", "Redes Legacy");
        activas.Items.Should().ContainSingle().Which.CantidadProductos.Should().Be(1);
    }

    [Fact]
    public async Task CategoriasListarAsync_Busqueda_CoincideDescripcion()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Perifericos");
        categoria.Descripcion = "Teclados y ratones";
        await context.SaveChangesAsync();
        await TestData.AgregarCategoriaAsync(context, "Laptops");
        var sut = new CategoriaService(context);

        var resultado = await sut.ListarAsync(new ConsultaListado { Busqueda = "RATONES" });

        resultado.Items.Should().ContainSingle().Which.Nombre.Should().Be("Perifericos");
    }

    [Fact]
    public async Task UsuariosListarAsync_Busqueda_CoincideNombreEmailORol()
    {
        using var context = TestDbContextFactory.Create();
        var vendedor = await TestData.AgregarRolAsync(context, "Vendedor");
        var almacen = await TestData.AgregarRolAsync(context, "Almacen");
        await TestData.AgregarUsuarioAsync(context, vendedor, "ana@test.com");
        await TestData.AgregarUsuarioAsync(context, almacen, "luis@test.com");
        var sut = new UsuarioService(context, new PasswordHasher());

        (await sut.ListarAsync(new ConsultaListado { Busqueda = "almacen" })).Items
            .Should().ContainSingle().Which.Email.Should().Be("luis@test.com");
        (await sut.ListarAsync(new ConsultaListado { Busqueda = "ANA@" })).Items
            .Should().ContainSingle().Which.RolNombre.Should().Be("Vendedor");
    }

    [Fact]
    public async Task UsuariosListarAsync_FiltroEstado_IncluyeInactivosSoloCuandoSePide()
    {
        using var context = TestDbContextFactory.Create();
        var rol = await TestData.AgregarRolAsync(context, "Vendedor");
        var inactivo = await TestData.AgregarUsuarioAsync(context, rol, "a@test.com");
        await TestData.AgregarUsuarioAsync(context, rol, "b@test.com");
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new UsuarioService(context, new PasswordHasher());

        (await sut.ListarAsync(new ConsultaListado())).Items
            .Should().ContainSingle().Which.Email.Should().Be("b@test.com");
        (await sut.ListarAsync(new ConsultaListado { Estado = FiltroEstado.Todos })).Items.Should().HaveCount(2);
    }
}
