using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class ClienteServiceTests
{
    private const string RncValido = "131234569";
    private const string CedulaValida = "00113918205";

    private static ClienteCreateViewModel NuevoClienteRnc(string numeroDocumento = RncValido) => new()
    {
        TipoDocumento = TipoDocumento.RNC,
        NumeroDocumento = numeroDocumento,
        NombreCompleto = "Empresa Gamma SRL",
        RazonSocial = "Empresa Gamma SRL",
        Email = $"contacto{numeroDocumento}@gamma.com.do",
        Telefono = "809-555-0100",
        LimiteCredito = 5000m
    };

    private static Cliente ClienteExistente(string numeroDocumento, string email) => new()
    {
        TipoDocumento = TipoDocumento.Cedula,
        NumeroDocumento = numeroDocumento,
        NombreCompleto = "Cliente Existente",
        Email = email,
        Telefono = "809-555-0001"
    };

    private static ClienteEditViewModel EdicionDe(Cliente cliente) => new()
    {
        Id = cliente.Id,
        TipoDocumento = cliente.TipoDocumento,
        NumeroDocumento = cliente.NumeroDocumento,
        NombreCompleto = cliente.NombreCompleto,
        Email = cliente.Email,
        Telefono = cliente.Telefono,
        LimiteCredito = cliente.LimiteCredito,
        RowVersion = cliente.RowVersion
    };

    [Fact]
    public async Task TC01_CreateAsync_ClienteConRncValido_PersisteClienteActivo()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new ClienteService(context);

        var result = await sut.CreateAsync(NuevoClienteRnc());

        result.Success.Should().BeTrue();
        var clienteDb = await context.Clientes.SingleAsync();
        clienteDb.TipoDocumento.Should().Be(TipoDocumento.RNC);
        clienteDb.NumeroDocumento.Should().Be(RncValido);
        clienteDb.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task CreateAsync_SinTipoDocumento_RetornaErrorYNoPersiste()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new ClienteService(context);
        var model = NuevoClienteRnc();
        model.TipoDocumento = null;

        var result = await sut.CreateAsync(model);

        result.Success.Should().BeFalse();
        result.Message.Should().NotBeNullOrWhiteSpace();
        (await context.Clientes.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task CreateAsync_RncConDigitoVerificadorInvalido_RetornaErrorYNoPersiste()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new ClienteService(context);

        var result = await sut.CreateAsync(NuevoClienteRnc("131234567"));

        result.Success.Should().BeFalse();
        result.Message.Should().Be(DocumentoIdentidadValidator.RncInvalido);
        (await context.Clientes.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task CreateAsync_CedulaInvalida_RetornaErrorYNoPersiste()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new ClienteService(context);
        var model = NuevoClienteRnc();
        model.TipoDocumento = TipoDocumento.Cedula;
        model.NumeroDocumento = "00100000001";

        var result = await sut.CreateAsync(model);

        result.Success.Should().BeFalse();
        result.Message.Should().Be(DocumentoIdentidadValidator.CedulaInvalida);
        (await context.Clientes.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task CreateAsync_CedulaValida_PersisteCliente()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new ClienteService(context);
        var model = NuevoClienteRnc();
        model.TipoDocumento = TipoDocumento.Cedula;
        model.NumeroDocumento = CedulaValida;

        var result = await sut.CreateAsync(model);

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task TC02_CreateAsync_DocumentoDuplicado_RetornaMensajeDeLaMatriz()
    {
        using var context = TestDbContextFactory.Create();
        context.Clientes.Add(ClienteExistente(RncValido, "existente@test.com"));
        await context.SaveChangesAsync();
        var sut = new ClienteService(context);

        var result = await sut.CreateAsync(NuevoClienteRnc());

        result.Success.Should().BeFalse();
        result.Message.Should().Be("El número de documento ya se encuentra registrado");
        (await context.Clientes.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task TC02_CreateAsync_DocumentoDeClienteInactivo_RetornaErrorSinExcepcionDeBd()
    {
        using var context = TestDbContextFactory.Create();
        var inactivo = ClienteExistente(RncValido, "inactivo@test.com");
        context.Clientes.Add(inactivo);
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new ClienteService(context);

        var result = await sut.CreateAsync(NuevoClienteRnc());

        result.Success.Should().BeFalse();
        result.Message.Should().Be(MensajesNegocio.DocumentoDuplicado);
        (await context.Clientes.IgnoreQueryFilters().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_EmailDeClienteInactivo_RetornaError()
    {
        using var context = TestDbContextFactory.Create();
        var inactivo = ClienteExistente(CedulaValida, "repetido@test.com");
        context.Clientes.Add(inactivo);
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new ClienteService(context);
        var model = NuevoClienteRnc();
        model.Email = "repetido@test.com";

        var result = await sut.CreateAsync(model);

        result.Success.Should().BeFalse();
        (await context.Clientes.IgnoreQueryFilters().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task TC03_CreateAsync_LimiteCreditoNegativo_RetornaMensajeDeLaMatrizYNoPersiste()
    {
        using var context = TestDbContextFactory.Create();
        var sut = new ClienteService(context);
        var model = NuevoClienteRnc();
        model.LimiteCredito = -5000m;

        var result = await sut.CreateAsync(model);

        result.Success.Should().BeFalse();
        result.Message.Should().Be("El límite de crédito debe ser ≥ 0");
        (await context.Clientes.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TC03_UpdateAsync_LimiteCreditoNegativo_RetornaErrorYNoModifica()
    {
        using var context = TestDbContextFactory.Create();
        var cliente = ClienteExistente(CedulaValida, "juan@test.com");
        cliente.LimiteCredito = 1000m;
        context.Clientes.Add(cliente);
        await context.SaveChangesAsync();
        var sut = new ClienteService(context);
        var model = EdicionDe(cliente);
        model.LimiteCredito = -1m;

        var result = await sut.UpdateAsync(cliente.Id, model);

        result.Success.Should().BeFalse();
        result.Message.Should().Be(MensajesNegocio.LimiteCreditoNegativo);
        context.ChangeTracker.Clear();
        (await context.Clientes.SingleAsync()).LimiteCredito.Should().Be(1000m);
    }

    [Fact]
    public async Task TC04_ToggleStatusAsync_ClienteActivo_DesactivaSinBorrarYLoExcluyeDelListado()
    {
        using var context = TestDbContextFactory.Create();
        var cliente = ClienteExistente(CedulaValida, "juan@test.com");
        context.Clientes.Add(cliente);
        await context.SaveChangesAsync();
        var sut = new ClienteService(context);

        var result = await sut.ToggleStatusAsync(cliente.Id);

        result.Success.Should().BeTrue();
        var clienteDb = await context.Clientes.IgnoreQueryFilters().SingleAsync(c => c.Id == cliente.Id);
        clienteDb.IsActive.Should().BeFalse();
        (await sut.ListarAsync(new ConsultaListado())).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task ToggleStatusAsync_ClienteInactivo_LoReactiva()
    {
        using var context = TestDbContextFactory.Create();
        var cliente = ClienteExistente(CedulaValida, "juan@test.com");
        context.Clientes.Add(cliente);
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, cliente);
        context.ChangeTracker.Clear();
        var sut = new ClienteService(context);

        var result = await sut.ToggleStatusAsync(cliente.Id);

        result.Success.Should().BeTrue();
        (await context.Clientes.SingleAsync()).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task ListarAsync_SinFiltroEstado_RetornaSoloActivosYTodosIncluyeInactivos()
    {
        using var context = TestDbContextFactory.Create();
        var inactivo = ClienteExistente("111", "a@test.com");
        context.Clientes.AddRange(inactivo, ClienteExistente("222", "b@test.com"));
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, inactivo);
        var sut = new ClienteService(context);

        var todos = (await sut.ListarAsync(new ConsultaListado { Estado = FiltroEstado.Todos })).Items.ToList();
        var activos = (await sut.ListarAsync(new ConsultaListado())).Items.ToList();

        todos.Should().HaveCount(2).And.Contain(c => !c.IsActive);
        activos.Should().ContainSingle().Which.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetByIdAsync_ClienteInactivo_RetornaCliente()
    {
        using var context = TestDbContextFactory.Create();
        var cliente = ClienteExistente(CedulaValida, "juan@test.com");
        context.Clientes.Add(cliente);
        await context.SaveChangesAsync();
        await TestData.DesactivarAsync(context, cliente);
        context.ChangeTracker.Clear();
        var sut = new ClienteService(context);

        var result = await sut.GetByIdAsync(cliente.Id);

        result.Should().NotBeNull();
    }

    [Fact]
    public async Task ListarAsync_ClientesActivos_RetornaTodosConSusDatos()
    {
        using var context = TestDbContextFactory.Create();
        context.Clientes.AddRange(
            ClienteExistente("111", "a@test.com"),
            ClienteExistente("222", "b@test.com"),
            ClienteExistente("333", "c@test.com"));
        await context.SaveChangesAsync();
        var sut = new ClienteService(context);

        var result = (await sut.ListarAsync(new ConsultaListado())).Items.ToList();

        result.Should().HaveCount(3);
        result.Should().OnlyContain(c => c.IsActive && c.TipoDocumento == TipoDocumento.Cedula);
    }

    [Fact]
    public async Task UpdateAsync_ConRowVersionObsoleta_RetornaConflictoYNoModifica()
    {
        using var context = TestDbContextFactory.Create();
        var cliente = ClienteExistente(CedulaValida, "juan@test.com");
        context.Clientes.Add(cliente);
        await context.SaveChangesAsync();
        var model = EdicionDe(cliente);
        cliente.Telefono = "809-555-9999";
        await context.SaveChangesAsync();
        var sut = new ClienteService(context);
        model.NombreCompleto = "Nombre Pisado";

        var result = await sut.UpdateAsync(cliente.Id, model);

        result.Success.Should().BeFalse();
        result.Message.Should().Be(MensajesNegocio.ConflictoConcurrencia);
        (await context.Clientes.AsNoTracking().SingleAsync()).NombreCompleto.Should().Be("Cliente Existente");
    }
}
