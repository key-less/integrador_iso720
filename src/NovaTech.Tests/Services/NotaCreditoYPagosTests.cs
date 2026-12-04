using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Ecf;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

/// <summary>
/// Nota de crédito parcial y registro de cobros. La nota total (anulación) se prueba en
/// <see cref="InventarioYAnulacionTests"/>.
/// </summary>
public class NotaCreditoYPagosTests
{
    private static async Task<ResultadoNota> DevolverAsync(EscenarioFacturacion e, int facturaId, params (int ProductoId, int Cantidad)[] devoluciones)
    {
        var detalles = await e.Context.DetallesVenta.AsNoTracking().Where(d => d.Venta.Factura!.Id == facturaId).ToListAsync();
        var r = await e.Notas.EmitirAsync(new NotaCreditoViewModel
        {
            FacturaId = facturaId,
            Motivo = "Devolución de mercancía",
            EsTotal = false,
            Lineas = devoluciones.Select(d => new LineaNotaCreditoViewModel { DetalleVentaId = detalles.Single(x => x.ProductoId == d.ProductoId).Id, Cantidad = d.Cantidad }).ToList()
        });
        e.Context.ChangeTracker.Clear();
        return r;
    }

    // ---- Nota de crédito parcial ---------------------------------------------------------------------------

    [Fact]
    public async Task NotaParcial_DevuelveSoloLoIndicadoYLaFacturaSigueVigente()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 4), (e.B, 1));

        var r = await DevolverAsync(e, facturaId, (e.A.Id, 1));

        r.Exito.Should().BeTrue(r.Mensaje);
        var nota = await e.Context.NotasCredito.AsNoTracking().Include(n => n.Detalles).SingleAsync();
        nota.Monto.Should().Be(118m);
        nota.MontoItbis.Should().Be(18m);
        nota.EsTotal.Should().BeFalse();
        nota.NCF.Should().Be("E340000000001");
        nota.Detalles.Should().ContainSingle().Which.Cantidad.Should().Be(1);
        (await e.ExistenciaAsync(e.A)).Should().Be(7);
        (await e.ExistenciaAsync(e.B)).Should().Be(2);
        var factura = await e.Context.Facturas.AsNoTracking().Include(f => f.Venta).SingleAsync();
        factura.EstadoFactura.Should().Be(EstadoFactura.Pagada);
        factura.Venta.EstadoVenta.Should().Be(EstadoVenta.Facturada);
    }

    [Fact]
    public async Task NotaParcial_XmlFirmadoReferenciaElENcfDeLaFactura()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 4));
        var nota = await DevolverAsync(e, facturaId, (e.A.Id, 1));

        var xml = await e.Notas.ObtenerXmlAsync(nota.NotaId!.Value);
        var detalle = await e.Notas.ObtenerAsync(nota.NotaId.Value);

        FirmadorXml.Verificar(xml!).Should().BeTrue();
        xml.Should().Contain("E310000000001", "la nota debe citar el comprobante que modifica");
        detalle!.Documento.ENcfModificado.Should().Be("E310000000001");
        detalle.Documento.Total.Should().Be(118m);
        detalle.Comprobante!.Estado.Should().Be(EstadoDgii.Aceptado);
    }

    [Fact]
    public async Task NotaParcial_NoPermiteDevolverMasDeLoFacturado()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 4));
        (await DevolverAsync(e, facturaId, (e.A.Id, 3))).Exito.Should().BeTrue();

        var r = await DevolverAsync(e, facturaId, (e.A.Id, 2));

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("solo quedan 1");
        (await e.ExistenciaAsync(e.A)).Should().Be(9, "solo la primera devolución volvió al inventario");
        (await e.Context.NotasCredito.CountAsync()).Should().Be(1);
        (await e.SiguienteAsync("E34")).Should().Be(2, "la nota rechazada no consume e-NCF");
    }

    [Fact]
    public async Task NotasParcialesSucesivas_SumanExactamenteElTotalYLaUltimaAnulaLaFactura()
    {
        // 3 x 33.33 = 99.99; ITBIS 18.00; total 117.99. Tres devoluciones de una unidad no deben dejar centavos sueltos.
        var e = await EscenarioFacturacion.CrearAsync();
        await e.Context.Productos.Where(p => p.Id == e.A.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.PrecioUnitario, 33.33m));
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 3));

        for (var i = 0; i < 3; i++) (await DevolverAsync(e, facturaId, (e.A.Id, 1))).Exito.Should().BeTrue();

        var notas = await e.Context.NotasCredito.AsNoTracking().OrderBy(n => n.Id).ToListAsync();
        notas.Sum(n => n.Monto).Should().Be(117.99m);
        notas.Sum(n => n.MontoItbis).Should().Be(18.00m);
        notas.Select(n => n.EsTotal).Should().Equal(false, false, true);
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
        (await e.Context.Facturas.AsNoTracking().SingleAsync()).EstadoFactura.Should().Be(EstadoFactura.Anulada);
        (await DevolverAsync(e, facturaId, (e.A.Id, 1))).Exito.Should().BeFalse("ya no queda nada por acreditar");
    }

    [Fact]
    public async Task NotaParcial_SinCantidadesOConLineaAjena_SeRechaza()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var otraFactura = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.B, 1));
        var lineaAjena = await e.Context.DetallesVenta.AsNoTracking().Where(d => d.Venta.Factura!.Id == otraFactura).Select(d => d.Id).SingleAsync();

        var vacia = await e.Notas.EmitirAsync(new NotaCreditoViewModel { FacturaId = facturaId, Motivo = "x", EsTotal = false });
        var ajena = await e.Notas.EmitirAsync(new NotaCreditoViewModel
        {
            FacturaId = facturaId,
            Motivo = "x",
            EsTotal = false,
            Lineas = [new LineaNotaCreditoViewModel { DetalleVentaId = lineaAjena, Cantidad = 1 }]
        });

        vacia.Exito.Should().BeFalse();
        ajena.Exito.Should().BeFalse();
        (await e.Context.NotasCredito.CountAsync()).Should().Be(0);
        (await e.ExistenciaAsync(e.A)).Should().Be(8);
        (await e.ExistenciaAsync(e.B)).Should().Be(2);
    }

    [Fact]
    public async Task NotaParcial_FacturaACredito_RebajaLaDeudaSinGenerarSaldoAFavor()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 4)); // total 472

        var r = await DevolverAsync(e, facturaId, (e.A.Id, 1));

        r.Exito.Should().BeTrue(r.Mensaje);
        r.SaldoAFavor.Should().Be(0m);
        var cuenta = await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync();
        cuenta.SaldoPendiente.Should().Be(354m);
        cuenta.EstadoCuenta.Should().Be(EstadoCuenta.AlDia);
        (await e.Context.Facturas.AsNoTracking().SingleAsync()).EstadoFactura.Should().Be(EstadoFactura.Emitida);
    }

    [Fact]
    public async Task Nota_SobreComprobanteRechazadoPorLaDgii_NoSeEmite()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var emitida = await ServiciosPrueba.Emision(e.Context, e.Autorizador, EscenarioFacturacion.ConRechazoForzado()).EmitirAsync(ventaId);
        e.Context.ChangeTracker.Clear();

        var r = await e.Notas.EmitirAsync(new NotaCreditoViewModel { FacturaId = emitida.FacturaId!.Value, Motivo = "Anular", EsTotal = true });

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("comprobante aceptado");
        (await e.ExistenciaAsync(e.A)).Should().Be(8);
    }

    [Fact]
    public async Task TC218_NotaRechazada_SeReemiteSinDuplicarInventarioNiCredito()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 2));
        var lineaId = await e.Context.DetallesVenta.Select(d => d.Id).SingleAsync();
        var emisorConRechazo = ServiciosPrueba.NotasCredito(e.Context, e.Actor, EscenarioFacturacion.ConRechazoForzado());

        var emitida = await emisorConRechazo.EmitirAsync(new NotaCreditoViewModel
        {
            FacturaId = facturaId,
            Motivo = "Devolución",
            EsTotal = false,
            Lineas = [new LineaNotaCreditoViewModel { DetalleVentaId = lineaId, Cantidad = 1 }]
        });

        emitida.Exito.Should().BeTrue("la nota y su reversión ya quedaron registradas aunque DGII la rechazó");
        e.Context.ChangeTracker.Clear();
        var notaId = emitida.NotaId!.Value;
        var anterior = await e.Context.ComprobantesElectronicos.AsNoTracking()
            .SingleAsync(c => c.NotaCreditoId == notaId);
        anterior.EstadoDgii.Should().Be(EstadoDgii.Rechazado);
        (await e.ExistenciaAsync(e.A)).Should().Be(9);
        (await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync()).SaldoPendiente.Should().Be(118m);

        var ajeno = ServiciosPrueba.NotasCredito(e.Context, await e.OtroUsuarioAsync(RolesSistema.Vendedor));
        (await ajeno.ReemitirAsync(notaId)).Exito.Should().BeFalse();
        (await e.Context.ComprobantesElectronicos.CountAsync(c => c.NotaCreditoId == notaId)).Should().Be(1);

        await e.Context.NotasCredito.Where(n => n.Id == notaId)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Fecha, DateTime.UtcNow.AddDays(-2)));
        e.Context.ChangeTracker.Clear();

        var recuperacion = await e.Notas.ReemitirAsync(notaId);

        recuperacion.Exito.Should().BeTrue(recuperacion.Mensaje);
        e.Context.ChangeTracker.Clear();
        var comprobantes = await e.Context.ComprobantesElectronicos.AsNoTracking()
            .Where(c => c.NotaCreditoId == notaId).OrderBy(c => c.Id).ToListAsync();
        comprobantes.Should().HaveCount(2);
        comprobantes[0].EstadoDgii.Should().Be(EstadoDgii.Rechazado);
        comprobantes[1].EstadoDgii.Should().Be(EstadoDgii.Aceptado);
        comprobantes[1].ENcf.Should().NotBe(comprobantes[0].ENcf);
        var notaActualizada = await e.Context.NotasCredito.AsNoTracking().SingleAsync();
        notaActualizada.NCF.Should().Be(comprobantes[1].ENcf);
        notaActualizada.Fecha.Should().BeAfter(DateTime.UtcNow.AddHours(-1));
        var fechaXml = XDocument.Parse(comprobantes[1].XmlFirmado).Root!
            .Element("Encabezado")!.Element("Emisor")!.Element("FechaEmision")!.Value;
        fechaXml.Should().Be(FormatoEcf.Texto(DateOnly.FromDateTime(HoraDominicana.DesdeUtc(notaActualizada.Fecha))));
        (await e.ExistenciaAsync(e.A)).Should().Be(9);
        (await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync()).SaldoPendiente.Should().Be(118m);
        (await e.Notas.ReemitirAsync(notaId)).Exito.Should().BeFalse("solo los comprobantes rechazados admiten reemisión");
    }

    [Fact]
    public async Task Vendedor_NoEmiteNiConsultaNotasSobreFacturasAjenas()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var nota = await e.Notas.EmitirAsync(new NotaCreditoViewModel { FacturaId = facturaId, Motivo = "Propia", EsTotal = false, Lineas = [new LineaNotaCreditoViewModel { DetalleVentaId = await e.Context.DetallesVenta.Select(d => d.Id).SingleAsync(), Cantidad = 1 }] });
        nota.Exito.Should().BeTrue(nota.Mensaje);
        e.Context.ChangeTracker.Clear();
        var ajeno = ServiciosPrueba.NotasCredito(e.Context, await e.OtroUsuarioAsync(RolesSistema.Vendedor));

        (await ajeno.EmitirAsync(new NotaCreditoViewModel { FacturaId = facturaId, Motivo = "Ajena", EsTotal = true })).Exito.Should().BeFalse();
        (await ajeno.ObtenerFormularioAsync(facturaId)).Should().BeNull();
        (await ajeno.ObtenerAsync(nota.NotaId!.Value)).Should().BeNull();
        (await ajeno.ObtenerXmlAsync(nota.NotaId.Value)).Should().BeNull();
        (await ajeno.ListarAsync(1)).Items.Should().BeEmpty();
        (await e.Notas.ListarAsync(1)).Items.Should().ContainSingle();
        (await e.ExistenciaAsync(e.A)).Should().Be(9);
    }

    // ---- Cobros -------------------------------------------------------------------------------------------

    private static async Task<(EscenarioFacturacion E, int FacturaId, int CuentaId)> ConCuentaAsync()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 2)); // total 236
        var cuentaId = await e.Context.CuentasPorCobrar.Select(c => c.Id).SingleAsync();
        return (e, facturaId, cuentaId);
    }

    [Fact]
    public async Task Pago_Parcial_QuedaRegistradoConMetodoReferenciaYUsuario()
    {
        var (e, facturaId, cuentaId) = await ConCuentaAsync();

        var r = await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = cuentaId, Monto = 100m, MetodoPago = MetodoPago.Transferencia, Referencia = "  TRX-778  " });

        r.Exito.Should().BeTrue(r.Mensaje);
        r.SaldoRestante.Should().Be(136m);
        var pago = await e.Context.Pagos.AsNoTracking().SingleAsync();
        pago.Monto.Should().Be(100m);
        pago.MetodoPago.Should().Be(MetodoPago.Transferencia);
        pago.Referencia.Should().Be("TRX-778");
        pago.UsuarioId.Should().Be(e.Actor.Id);
        (await e.Context.Facturas.AsNoTracking().SingleAsync()).EstadoFactura.Should().Be(EstadoFactura.Emitida);
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "PagoRegistrado" && a.Detalle!.Contains("TRX-778"))).Should().Be(1);

        e.Context.ChangeTracker.Clear();
        var detalle = await e.Facturacion.ObtenerFacturaAsync(facturaId);
        detalle!.Pagos.Should().ContainSingle().Which.Monto.Should().Be(100m);
        detalle.SaldoPendiente.Should().Be(136m);
    }

    [Fact]
    public async Task Pago_QueCompletaElSaldo_SaldaLaCuentaYMarcaLaFacturaPagada()
    {
        var (e, _, cuentaId) = await ConCuentaAsync();
        (await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = cuentaId, Monto = 100m })).Exito.Should().BeTrue();

        var r = await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = cuentaId, Monto = 136m, MetodoPago = MetodoPago.Tarjeta });

        r.Exito.Should().BeTrue(r.Mensaje);
        r.SaldoRestante.Should().Be(0m);
        e.Context.ChangeTracker.Clear();
        (await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync()).EstadoCuenta.Should().Be(EstadoCuenta.Saldada);
        (await e.Context.Facturas.AsNoTracking().SingleAsync()).EstadoFactura.Should().Be(EstadoFactura.Pagada);
        (await e.Context.Pagos.CountAsync()).Should().Be(2);
    }

    [Theory]
    [InlineData(236.01, MetodoPago.Efectivo, "excede")]
    [InlineData(0, MetodoPago.Efectivo, "mayor a 0")]
    [InlineData(50, MetodoPago.Credito, "Crédito")]
    public async Task Pago_Invalido_SeRechazaSinDejarRegistro(double monto, MetodoPago metodo, string mensaje)
    {
        var (e, _, cuentaId) = await ConCuentaAsync();

        var r = await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = cuentaId, Monto = (decimal)monto, MetodoPago = metodo });

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain(mensaje);
        (await e.Context.Pagos.CountAsync()).Should().Be(0);
        (await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync()).SaldoPendiente.Should().Be(236m);
    }

    [Fact]
    public async Task Pago_SobreCuentaYaSaldada_SeRechaza()
    {
        var (e, _, cuentaId) = await ConCuentaAsync();
        (await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = cuentaId, Monto = 236m })).Exito.Should().BeTrue();

        var r = await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = cuentaId, Monto = 1m });

        r.Exito.Should().BeFalse();
        (await e.Context.Pagos.CountAsync()).Should().Be(1);
    }
}
