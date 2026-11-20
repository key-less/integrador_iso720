using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NovaTech.Application.Ecf;
using NovaTech.Application.Seed;
using NovaTech.Application.Services;
using NovaTech.Application.Validation;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Seed;

public class DatosDemoSeederTests
{
    private static readonly DatosDemoOptions Opciones = new() { Habilitar = true, PasswordUsuarios = "NovaTech#2026", CantidadVentas = 25, DiasHistorial = 60 };

    private static async Task<(ApplicationDbContext Context, DatosDemoSeeder Sut, ListLogger<DatosDemoSeeder> Logger)> PrepararAsync()
    {
        var context = TestDbContextFactory.Create();
        await DbInitializer.SeedAsync(context);
        var logger = new ListLogger<DatosDemoSeeder>();
        var sut = new DatosDemoSeeder(context, new PasswordHasher(), ServiciosPrueba.OpcionesFacturacion(),
            Microsoft.Extensions.Options.Options.Create(ServiciosPrueba.OpcionesEcf()), ServiciosPrueba.Firmador(), ServiciosPrueba.Emisor(), logger);
        return (context, sut, logger);
    }

    [Fact]
    public async Task SeedAsync_Deshabilitado_NoCreaNada()
    {
        var (context, sut, _) = await PrepararAsync();
        using var _c = context;

        await sut.SeedAsync(new DatosDemoOptions { Habilitar = false, PasswordUsuarios = Opciones.PasswordUsuarios });

        (await context.Usuarios.AnyAsync()).Should().BeFalse();
        (await context.Ventas.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task SeedAsync_GeneraElCicloCompleto_FacturasElectronicasCobrosNotasYPrefacturas()
    {
        var (context, sut, logger) = await PrepararAsync();
        using var _c = context;

        await sut.SeedAsync(Opciones);

        logger.Entries.Should().Contain(e => e.Level == LogLevel.Information);

        var facturas = await context.Facturas.IgnoreQueryFilters().AsNoTracking().Include(f => f.Comprobantes).ToListAsync();
        facturas.Should().NotBeEmpty();
        facturas.Should().AllSatisfy(f =>
        {
            f.NCF.Should().MatchRegex("^E3[12][0-9]{10}$");
            f.Comprobantes.Should().ContainSingle().Which.EstadoDgii.Should().Be(EstadoDgii.Aceptado);
        });
        facturas.Select(f => f.NCF).Should().OnlyHaveUniqueItems();
        facturas.Select(f => f.NCF![..3]).Distinct().Should().BeEquivalentTo(["E31", "E32"], "hay clientes con RNC y consumidores finales");

        (await context.Pagos.CountAsync()).Should().BeGreaterThan(0);

        var notas = await context.NotasCredito.IgnoreQueryFilters().AsNoTracking().Include(n => n.Comprobantes).ToListAsync();
        notas.Select(n => n.EsTotal).Should().BeEquivalentTo([false, true]);
        notas.Should().AllSatisfy(n =>
        {
            n.NCF.Should().StartWith("E34");
            FirmadorXml.Verificar(n.Comprobantes.Single().XmlFirmado).Should().BeTrue();
        });

        var prefacturas = await context.Ventas.IgnoreQueryFilters().AsNoTracking().Where(v => v.EstadoVenta == EstadoVenta.Pendiente).ToListAsync();
        prefacturas.Should().HaveCountGreaterThanOrEqualTo(2);
        prefacturas.Select(v => v.UsuarioId).Should().OnlyHaveUniqueItems("cada vendedor tiene su propio borrador");
        (await context.Facturas.IgnoreQueryFilters().CountAsync(f => prefacturas.Select(p => p.Id).Contains(f.VentaId))).Should().Be(0);
    }

    [Fact]
    public async Task SeedAsync_ClientesDeDemostracion_TienenDocumentoValidoYDireccion()
    {
        var (context, sut, _) = await PrepararAsync();
        using var _c = context;

        await sut.SeedAsync(Opciones);

        var clientes = await context.Clientes.AsNoTracking().ToListAsync();
        clientes.Should().HaveCountGreaterThanOrEqualTo(12);
        clientes.Should().AllSatisfy(c =>
        {
            DocumentoIdentidadValidator.Validar(c.TipoDocumento, c.NumeroDocumento).Should().BeNull($"{c.NumeroDocumento} debe ser válido");
            c.Direccion.Should().NotBeNullOrWhiteSpace();
        });
        clientes.Select(c => c.Email).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task SeedAsync_EjecutadoDosVeces_NoDuplicaNada()
    {
        var (context, sut, _) = await PrepararAsync();
        using var _c = context;
        await sut.SeedAsync(Opciones);
        var antes = (await context.Usuarios.CountAsync(), await context.Clientes.CountAsync(), await context.Ventas.IgnoreQueryFilters().CountAsync(),
            await context.NotasCredito.CountAsync(), await context.Pagos.CountAsync());

        await sut.SeedAsync(Opciones);

        (await context.Usuarios.CountAsync(), await context.Clientes.CountAsync(), await context.Ventas.IgnoreQueryFilters().CountAsync(),
            await context.NotasCredito.CountAsync(), await context.Pagos.CountAsync()).Should().Be(antes);
    }
}
