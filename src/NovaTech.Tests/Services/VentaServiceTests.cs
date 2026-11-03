using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Options;
using NovaTech.Application.Services;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public sealed class UsuarioActualFalso : IUsuarioActual
{
    public int? Id { get; init; }
    public string? Nombre { get; init; } = "Tester";
    public string? Rol { get; init; } = RolesSistema.Vendedor;
    public string? DireccionIp => "127.0.0.1";
}

public class VentaServiceTests
{
    private sealed record Escenario(ApplicationDbContext Context, VentaService Servicio, Cliente Cliente, Producto A, Producto B, Usuario Vendedor);

    private static async Task<Escenario> CrearAsync(string rol = RolesSistema.Vendedor, int stockA = 10, int stockB = 3, decimal limiteCredito = 100_000m)
    {
        var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var rolEntidad = await TestData.AgregarRolAsync(context, rol);
        var vendedor = await TestData.AgregarUsuarioAsync(context, rolEntidad, "v@test.com");

        var a = new Producto { CategoriaId = categoria.Id, CodigoSKU = "A-1", Nombre = "Producto A", PrecioUnitario = 100m, CostoUnitario = 60m, Inventario = new Inventario { CantidadStock = stockA } };
        var b = new Producto { CategoriaId = categoria.Id, CodigoSKU = "B-1", Nombre = "Producto B", PrecioUnitario = 50m, CostoUnitario = 30m, Inventario = new Inventario { CantidadStock = stockB } };
        var cliente = new Cliente { NumeroDocumento = "130000001", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Cliente Uno", Email = "c@test.com", Telefono = "809-555-0001", LimiteCredito = limiteCredito };
        context.AddRange(a, b, cliente);
        await context.SaveChangesAsync();

        var actor = new UsuarioActualFalso { Id = vendedor.Id, Rol = rol };
        var servicio = new VentaService(context, actor, Microsoft.Extensions.Options.Options.Create(new FacturacionOptions()));
        return new Escenario(context, servicio, cliente, a, b, vendedor);
    }

    private static VentaCreateViewModel Venta(Escenario e, MetodoPago pago, params (int ProductoId, int Cantidad, decimal Descuento)[] lineas) => new()
    {
        ClienteId = e.Cliente.Id,
        MetodoPago = pago,
        Lineas = lineas.Select(l => new VentaLineaViewModel { ProductoId = l.ProductoId, Cantidad = l.Cantidad, DescuentoPorcentaje = l.Descuento }).ToList()
    };

    [Fact]
    public async Task VentaContado_DescuentaInventario_EmiteFacturaPagada_SinCuentaPorCobrar()
    {
        var e = await CrearAsync();

        var r = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 2, 0)));

        r.Exito.Should().BeTrue(r.Mensaje);
        (await e.Context.Inventarios.AsNoTracking().SingleAsync(i => i.ProductoId == e.A.Id)).CantidadStock.Should().Be(8);
        var venta = await e.Context.Ventas.Include(v => v.Factura).SingleAsync();
        venta.SubTotal.Should().Be(200m);
        venta.ImpuestoTotal.Should().Be(36m);
        venta.TotalGeneral.Should().Be(236m);
        venta.Factura!.EstadoFactura.Should().Be(EstadoFactura.Pagada);
        venta.Factura.NCF.Should().StartWith("B01");
        (await e.Context.CuentasPorCobrar.CountAsync()).Should().Be(0);
        (await e.Context.RegistrosAuditoria.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task VentaCredito_CreaCuentaPorCobrarLigadaALaFactura()
    {
        var e = await CrearAsync();

        var model = Venta(e, MetodoPago.Credito, (e.A.Id, 1, 0));
        model.DiasCredito = 45;
        var r = await e.Servicio.RegistrarAsync(model);

        r.Exito.Should().BeTrue(r.Mensaje);
        var cuenta = await e.Context.CuentasPorCobrar.Include(c => c.Factura).SingleAsync();
        cuenta.MontoOriginal.Should().Be(118m);
        cuenta.SaldoPendiente.Should().Be(118m);
        cuenta.ClienteId.Should().Be(e.Cliente.Id);
        cuenta.EstadoCuenta.Should().Be(EstadoCuenta.AlDia);
        cuenta.Factura.EstadoFactura.Should().Be(EstadoFactura.Emitida);
        (cuenta.FechaVencimiento - HoraDominicana.Hoy()).Days.Should().Be(45);
    }

    [Fact]
    public async Task ExistenciaInsuficiente_RechazaLaVenta()
    {
        var e = await CrearAsync(stockA: 2);

        var r = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 3, 0)));

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("Existencia insuficiente");
        (await e.Context.Ventas.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task FalloEnSegundaLinea_RevierteElDescuentoDeLaPrimera()
    {
        // Producto A (id menor) se descuenta primero; B no alcanza. La transacción debe devolver A a su estado original.
        var e = await CrearAsync(stockA: 10, stockB: 1);

        var r = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 4, 0), (e.B.Id, 5, 0)));

        r.Exito.Should().BeFalse();
        (await e.Context.Inventarios.AsNoTracking().SingleAsync(i => i.ProductoId == e.A.Id)).CantidadStock.Should().Be(10);
        (await e.Context.Inventarios.AsNoTracking().SingleAsync(i => i.ProductoId == e.B.Id)).CantidadStock.Should().Be(1);
        (await e.Context.Ventas.CountAsync()).Should().Be(0);
        (await e.Context.Facturas.CountAsync()).Should().Be(0);
        (await e.Context.RegistrosAuditoria.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task MismaClaveDeOperacion_NoDuplicaLaVenta()
    {
        var e = await CrearAsync();
        var model = Venta(e, MetodoPago.Credito, (e.A.Id, 1, 0));

        var primera = await e.Servicio.RegistrarAsync(model);
        var segunda = await e.Servicio.RegistrarAsync(model);

        primera.EsReintento.Should().BeFalse();
        segunda.Exito.Should().BeTrue();
        segunda.EsReintento.Should().BeTrue();
        segunda.VentaId.Should().Be(primera.VentaId);
        (await e.Context.Ventas.CountAsync()).Should().Be(1);
        (await e.Context.CuentasPorCobrar.CountAsync()).Should().Be(1);
        (await e.Context.Inventarios.AsNoTracking().SingleAsync(i => i.ProductoId == e.A.Id)).CantidadStock.Should().Be(9);
    }

    [Fact]
    public async Task UltimaUnidad_SoloLaPrimeraVentaGana()
    {
        var e = await CrearAsync(stockA: 1);

        var primera = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 1, 0)));
        var segunda = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 1, 0)));

        primera.Exito.Should().BeTrue();
        segunda.Exito.Should().BeFalse();
        (await e.Context.Inventarios.AsNoTracking().SingleAsync(i => i.ProductoId == e.A.Id)).CantidadStock.Should().Be(0);
    }

    [Fact]
    public async Task CreditoQueExcedeElLimite_EsRechazadoSinTocarInventario()
    {
        var e = await CrearAsync(limiteCredito: 100m);

        var r = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Credito, (e.A.Id, 1, 0))); // total 118 > 100

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("crédito");
        (await e.Context.Inventarios.AsNoTracking().SingleAsync(i => i.ProductoId == e.A.Id)).CantidadStock.Should().Be(10);
    }

    [Fact]
    public async Task ClienteConCuentaVencida_NoRecibeMasCredito()
    {
        var e = await CrearAsync();
        var primera = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Credito, (e.A.Id, 1, 0)));
        var ayer = HoraDominicana.Hoy().AddDays(-5);
        await e.Context.CuentasPorCobrar.ExecuteUpdateAsync(s => s.SetProperty(c => c.FechaVencimiento, ayer));

        var r = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Credito, (e.B.Id, 1, 0)));

        primera.Exito.Should().BeTrue();
        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("vencidas");
    }

    [Theory]
    [InlineData(RolesSistema.Vendedor, 11, false)]
    [InlineData(RolesSistema.Vendedor, 10, true)]
    [InlineData(RolesSistema.Supervisor, 20, true)]
    [InlineData(RolesSistema.Supervisor, 21, false)]
    public async Task DescuentoMaximoDependeDelRol(string rol, decimal descuento, bool permitido)
    {
        var e = await CrearAsync(rol);

        var r = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 1, descuento)));

        r.Exito.Should().Be(permitido, r.Mensaje);
    }

    [Fact]
    public async Task ElPrecioSiempreSaleDeLaBaseDeDatos()
    {
        var e = await CrearAsync();
        await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 1, 10)));

        var detalle = await e.Context.DetallesVenta.SingleAsync();
        detalle.PrecioUnitario.Should().Be(100m);
        detalle.Descuento.Should().Be(10m);
        detalle.SubTotalLinea.Should().Be(90m);
    }

    [Fact]
    public async Task NumerosConsecutivos_NoSeRepiten()
    {
        var e = await CrearAsync();
        var r1 = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 1, 0)));
        var r2 = await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 1, 0)));

        r1.NumeroFactura.Should().NotBe(r2.NumeroFactura);
        r2.NumeroVenta.Should().EndWith("000002");
    }

    [Fact]
    public async Task VendedorSoloVeSusPropiasVentas()
    {
        var e = await CrearAsync();
        await e.Servicio.RegistrarAsync(Venta(e, MetodoPago.Efectivo, (e.A.Id, 1, 0)));
        var otro = new VentaService(e.Context, new UsuarioActualFalso { Id = 9999, Rol = RolesSistema.Vendedor }, Microsoft.Extensions.Options.Options.Create(new FacturacionOptions()));
        var supervisor = new VentaService(e.Context, new UsuarioActualFalso { Id = 9998, Rol = RolesSistema.Supervisor }, Microsoft.Extensions.Options.Options.Create(new FacturacionOptions()));

        (await otro.ListarAsync(new VentaFiltroViewModel())).TotalRegistros.Should().Be(0);
        (await supervisor.ListarAsync(new VentaFiltroViewModel())).TotalRegistros.Should().Be(1);
        (await otro.ObtenerDetalleAsync(1)).Should().BeNull();
    }
}
