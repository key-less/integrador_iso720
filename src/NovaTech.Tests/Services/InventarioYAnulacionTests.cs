using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Options;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class InventarioYAnulacionTests
{
    private sealed record Escenario(ApplicationDbContext Context, InventarioService Inventario, VentaService Ventas, FacturacionService Facturacion, NotaCreditoService Notas, Cliente Cliente, Producto Producto);

    private static async Task<Escenario> CrearAsync(int stock = 10)
    {
        var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var rol = await TestData.AgregarRolAsync(context, RolesSistema.Supervisor);
        var usuario = await TestData.AgregarUsuarioAsync(context, rol, "s@test.com");

        var producto = new Producto { CategoriaId = categoria.Id, CodigoSKU = "A-1", Nombre = "Producto A", PrecioUnitario = 100m, CostoUnitario = 60m, Inventario = new Inventario { CantidadStock = stock } };
        var cliente = new Cliente { NumeroDocumento = "130000001", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Cliente Uno", Email = "c@test.com", Telefono = "809-555-0001", LimiteCredito = 100_000m };
        context.AddRange(producto, cliente);
        await context.SaveChangesAsync();

        var actor = new UsuarioActualFalso { Id = usuario.Id, Rol = RolesSistema.Supervisor };
        return new Escenario(
            context,
            new InventarioService(context, actor),
            ServiciosPrueba.Ventas(context, actor),
            ServiciosPrueba.Facturacion(context, actor),
            ServiciosPrueba.NotasCredito(context, actor),
            cliente,
            producto);
    }

    private static Task<int> ExistenciaAsync(Escenario e) =>
        e.Context.Inventarios.AsNoTracking().Where(i => i.ProductoId == e.Producto.Id).Select(i => i.CantidadStock).SingleAsync();

    private static async Task<int> VenderAsync(Escenario e, MetodoPago pago, int cantidad = 2)
    {
        var r = await e.Ventas.RegistrarAsync(new VentaCreateViewModel
        {
            ClienteId = e.Cliente.Id,
            MetodoPago = pago,
            Lineas = [new VentaLineaViewModel { ProductoId = e.Producto.Id, Cantidad = cantidad }]
        });
        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        return r.VentaId!.Value;
    }

    [Fact]
    public async Task TC47_Entrada_AumentaExistenciaYQuedaAuditada()
    {
        var e = await CrearAsync(stock: 0);

        var r = await e.Inventario.RegistrarMovimientoAsync(new MovimientoInventarioViewModel { ProductoId = e.Producto.Id, Tipo = TipoMovimientoInventario.Entrada, Cantidad = 25, Motivo = "Compra 123" });

        r.Exito.Should().BeTrue(r.Mensaje);
        (await ExistenciaAsync(e)).Should().Be(25);
        var auditoria = await e.Context.RegistrosAuditoria.SingleAsync();
        auditoria.Accion.Should().Be("EntradaInventario");
        auditoria.Detalle.Should().Contain("Compra 123").And.Contain("25");
    }

    [Fact]
    public async Task TC47_ProductoNuevoConEntrada_SePuedeVender()
    {
        var e = await CrearAsync(stock: 0);
        await e.Inventario.RegistrarMovimientoAsync(new MovimientoInventarioViewModel { ProductoId = e.Producto.Id, Cantidad = 5, Motivo = "Inicial" });

        await VenderAsync(e, MetodoPago.Efectivo, cantidad: 5);

        (await ExistenciaAsync(e)).Should().Be(0);
    }

    [Fact]
    public async Task TC48_Salida_DescuentaExistencia()
    {
        var e = await CrearAsync(stock: 10);

        var r = await e.Inventario.RegistrarMovimientoAsync(new MovimientoInventarioViewModel { ProductoId = e.Producto.Id, Tipo = TipoMovimientoInventario.Salida, Cantidad = 4, Motivo = "Merma" });

        r.Exito.Should().BeTrue(r.Mensaje);
        (await ExistenciaAsync(e)).Should().Be(6);
    }

    [Fact]
    public async Task TC48_SalidaMayorALaDisponible_SeRechazaSinCambios()
    {
        var e = await CrearAsync(stock: 3);

        var r = await e.Inventario.RegistrarMovimientoAsync(new MovimientoInventarioViewModel { ProductoId = e.Producto.Id, Tipo = TipoMovimientoInventario.Salida, Cantidad = 4, Motivo = "Merma" });

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("insuficiente");
        (await ExistenciaAsync(e)).Should().Be(3);
        (await e.Context.RegistrosAuditoria.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task TC48_CantidadNoPositiva_SeRechaza(int cantidad)
    {
        var e = await CrearAsync(stock: 3);

        var r = await e.Inventario.RegistrarMovimientoAsync(new MovimientoInventarioViewModel { ProductoId = e.Producto.Id, Cantidad = cantidad, Motivo = "x" });

        r.Exito.Should().BeFalse();
        (await ExistenciaAsync(e)).Should().Be(3);
    }

    [Fact]
    public async Task Movimiento_ProductoInexistente_SeRechaza()
    {
        var e = await CrearAsync();

        var r = await e.Inventario.RegistrarMovimientoAsync(new MovimientoInventarioViewModel { ProductoId = 9999, Cantidad = 1, Motivo = "x" });

        r.Exito.Should().BeFalse();
    }

    [Fact]
    public async Task ListarMovimientos_MuestraEntradasYVentasDelMasRecienteAlMasAntiguo()
    {
        var e = await CrearAsync();
        await e.Inventario.RegistrarMovimientoAsync(new MovimientoInventarioViewModel { ProductoId = e.Producto.Id, Cantidad = 1, Motivo = "Primera" });
        await VenderAsync(e, MetodoPago.Efectivo);

        var pagina = await e.Inventario.ListarMovimientosAsync(1);

        pagina.Items.Select(m => m.Accion).Should().Equal("VentaRegistrada", "EntradaInventario");
    }

    [Fact]
    public async Task ObtenerPorProducto_DevuelveExistenciaActual()
    {
        var e = await CrearAsync(stock: 7);

        var dto = await e.Inventario.ObtenerPorProductoAsync(e.Producto.Id);

        dto!.CantidadStock.Should().Be(7);
        dto.CodigoSKU.Should().Be("A-1");
    }

    private static async Task<ResultadoNota> AnularAsync(Escenario e, int ventaId, string motivo)
    {
        var facturaId = await e.Context.Facturas.AsNoTracking().Where(f => f.VentaId == ventaId).Select(f => f.Id).SingleAsync();
        var r = await e.Notas.EmitirAsync(new NotaCreditoViewModel { FacturaId = facturaId, Motivo = motivo, EsTotal = true });
        e.Context.ChangeTracker.Clear();
        return r;
    }

    // Desde la v2.5 una factura emitida no se "anula" cambiándole el estado: se le emite una nota de crédito (e-CF 34).

    [Fact]
    public async Task TC49_NotaTotalContado_DevuelveInventarioYAnulaVentaYFactura()
    {
        var e = await CrearAsync(stock: 10);
        var ventaId = await VenderAsync(e, MetodoPago.Efectivo, cantidad: 3);

        var r = await AnularAsync(e, ventaId, "Error de digitación");

        r.Exito.Should().BeTrue(r.Mensaje);
        (await ExistenciaAsync(e)).Should().Be(10);
        var venta = await e.Context.Ventas.AsNoTracking().Include(v => v.Factura).SingleAsync();
        venta.EstadoVenta.Should().Be(EstadoVenta.Anulada);
        venta.Factura!.EstadoFactura.Should().Be(EstadoFactura.Anulada);
        (await e.Context.RegistrosAuditoria.AnyAsync(a => a.Accion == "NotaCreditoEmitida" && a.Detalle!.Contains("Error de digitación"))).Should().BeTrue();
    }

    [Fact]
    public async Task TC49_NotaTotalCredito_LiberaElSaldoDelCliente()
    {
        var e = await CrearAsync();
        var ventaId = await VenderAsync(e, MetodoPago.Credito);

        var r = await AnularAsync(e, ventaId, "Cliente desistió");

        r.Exito.Should().BeTrue(r.Mensaje);
        r.SaldoAFavor.Should().Be(0m);
        var cuenta = await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync();
        cuenta.SaldoPendiente.Should().Be(0m);
        cuenta.EstadoCuenta.Should().Be(EstadoCuenta.Saldada);
    }

    [Fact]
    public async Task TC50_SegundaNotaTotal_NoDevuelveInventarioDosVeces()
    {
        var e = await CrearAsync(stock: 10);
        var ventaId = await VenderAsync(e, MetodoPago.Efectivo, cantidad: 3);
        await AnularAsync(e, ventaId, "Primera");

        var r = await AnularAsync(e, ventaId, "Segunda");

        r.Exito.Should().BeFalse();
        (await ExistenciaAsync(e)).Should().Be(10);
        (await e.Context.NotasCredito.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task TC51_FacturaConCobros_SeAcreditaYLoPagadoQuedaAFavorDelCliente()
    {
        // Antes una venta con cobros no se podía anular. La nota de crédito lo resuelve: lo ya cobrado queda a favor.
        var e = await CrearAsync(stock: 10);
        var ventaId = await VenderAsync(e, MetodoPago.Credito, cantidad: 2); // total 236
        var cuentaId = await e.Context.CuentasPorCobrar.Select(c => c.Id).SingleAsync();
        (await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = cuentaId, Monto = 36m })).Exito.Should().BeTrue();

        var r = await AnularAsync(e, ventaId, "Devolución total");

        r.Exito.Should().BeTrue(r.Mensaje);
        r.SaldoAFavor.Should().Be(36m);
        (await ExistenciaAsync(e)).Should().Be(10);
        (await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync()).SaldoPendiente.Should().Be(0m);
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Anulada);
    }

    [Fact]
    public async Task NotaSinMotivo_SeRechaza()
    {
        var e = await CrearAsync();
        var ventaId = await VenderAsync(e, MetodoPago.Efectivo);

        var r = await AnularAsync(e, ventaId, "  ");

        r.Exito.Should().BeFalse();
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Facturada);
    }

    [Fact]
    public async Task FacturaAnuladaPorNota_NoApareceEnCuentasPorCobrar()
    {
        var e = await CrearAsync();
        var ventaId = await VenderAsync(e, MetodoPago.Credito);
        await AnularAsync(e, ventaId, "Motivo");

        var pagina = await e.Facturacion.ListarCuentasPorCobrarAsync(new CuentaPorCobrarFiltroViewModel());

        pagina.Items.Should().BeEmpty();
    }
}
