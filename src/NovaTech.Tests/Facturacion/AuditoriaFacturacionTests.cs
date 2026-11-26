using System.Globalization;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Facturacion;

/// <summary>
/// Fase A de la Parte 3: auditoría del flujo de facturación existente. Cada prueba fija una regla que un
/// software de facturación tiene que cumplir; las que fallaron en la primera corrida señalaron un defecto real,
/// que se corrigió (ver el reporte del stream).
/// </summary>
public class AuditoriaFacturacionTests
{
    private static XElement Totales(string xml) => XDocument.Parse(xml).Root!.Element("Encabezado")!.Element("Totales")!;

    private static decimal Valor(XElement padre, string nombre) => decimal.Parse(padre.Element(nombre)!.Value, CultureInfo.InvariantCulture);

    private static async Task<int> FacturarConDescuentoAsync(EscenarioFacturacion e, Cliente cliente, MetodoPago metodo, params (Producto P, int Cantidad, decimal Descuento)[] lineas)
    {
        var r = await e.Ventas.GuardarPrefacturaAsync(new VentaCreateViewModel
        {
            ClienteId = cliente.Id,
            MetodoPago = metodo,
            Lineas = lineas.Select(l => new VentaLineaViewModel { ProductoId = l.P.Id, Cantidad = l.Cantidad, DescuentoPorcentaje = l.Descuento }).ToList()
        });
        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        var emitida = await e.Emision.EmitirAsync(r.VentaId!.Value);
        emitida.Exito.Should().BeTrue(emitida.Mensaje);
        e.Context.ChangeTracker.Clear();
        return emitida.FacturaId!.Value;
    }

    // ---- ITBIS y redondeo ----------------------------------------------------------------------------------

    [Fact]
    public async Task TC123_ItbisEnLaMitad_SeRedondeaHaciaArribaIgualEnBaseDeDatosXmlYPdf()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var p = await e.ProductoAsync("MID-1", 12.25m); // 12.25 × 18 % = 2.205

        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (p, 1));

        var venta = await e.Context.Ventas.AsNoTracking().SingleAsync();
        venta.ImpuestoTotal.Should().Be(2.21m, "MidpointRounding.AwayFromZero: 2.205 sube a 2.21 (ToEven daría 2.20)");
        venta.TotalGeneral.Should().Be(14.46m);
        var xml = (await e.ComprobanteVigenteAsync(facturaId)).XmlFirmado;
        Valor(Totales(xml), "TotalITBIS").Should().Be(2.21m);
        Valor(Totales(xml), "MontoTotal").Should().Be(14.46m);
        var documento = (await e.Facturacion.ObtenerFacturaAsync(facturaId))!.Documento;
        documento.Itbis.Should().Be(2.21m);
        documento.Total.Should().Be(14.46m);
    }

    [Fact]
    public async Task TC124_ElDescuentoSeAplicaAntesDelImpuestoYSeRedondeaPorLinea()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var p = await e.ProductoAsync("DSC-1", 10.10m); // 5 % de 10.10 = 0.505

        var facturaId = await FacturarConDescuentoAsync(e, e.Empresa, MetodoPago.Efectivo, (p, 1, 5m));

        var linea = await e.Context.DetallesVenta.AsNoTracking().SingleAsync();
        linea.Descuento.Should().Be(0.51m);
        linea.SubTotalLinea.Should().Be(9.59m);
        var venta = await e.Context.Ventas.AsNoTracking().SingleAsync();
        venta.ImpuestoTotal.Should().Be(1.73m, "el ITBIS se calcula sobre el neto de descuento: 9.59 × 18 % = 1.7262");
        venta.TotalGeneral.Should().Be(11.32m);
        var item = XDocument.Parse((await e.ComprobanteVigenteAsync(facturaId)).XmlFirmado).Descendants("Item").Single();
        Valor(item, "DescuentoMonto").Should().Be(0.51m);
        Valor(item, "MontoItem").Should().Be(9.59m);
    }

    [Fact]
    public async Task TC125_LasLineasDeLaFacturaImpresa_SumanExactamenteElItbisTotal()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var p1 = await e.ProductoAsync("RND-1", 10.25m); // 10.25 × 18 % = 1.845 → 1.85 por línea
        var p2 = await e.ProductoAsync("RND-2", 10.25m);

        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (p1, 1), (p2, 1));

        var documento = (await e.Facturacion.ObtenerFacturaAsync(facturaId))!.Documento;
        documento.Itbis.Should().Be(3.69m, "el ITBIS se calcula sobre el total gravado (20.50 × 18 %)");
        documento.Lineas.Sum(l => l.Itbis).Should().Be(documento.Itbis, "una representación impresa cuyas líneas no suman el total no pasa una auditoría");
        documento.Lineas.Sum(l => l.Importe).Should().Be(documento.SubTotal);
    }

    [Fact]
    public async Task TC126_LasLineasDeLaNotaDeCreditoImpresa_SumanElItbisDeLaNota()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var p1 = await e.ProductoAsync("RND-3", 10.25m);
        var p2 = await e.ProductoAsync("RND-4", 10.25m);
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (p1, 1), (p2, 1));

        var nota = await e.Notas.EmitirAsync(new NotaCreditoViewModel { FacturaId = facturaId, Motivo = "Anulación", EsTotal = true });
        nota.Exito.Should().BeTrue(nota.Mensaje);
        e.Context.ChangeTracker.Clear();

        var documento = (await e.Notas.ObtenerAsync(nota.NotaId!.Value))!.Documento;
        documento.Itbis.Should().Be(3.69m);
        documento.Lineas.Sum(l => l.Itbis).Should().Be(documento.Itbis);
        (documento.SubTotal + documento.Itbis).Should().Be(documento.Total);
    }

    [Theory]
    [InlineData(33.33, 3, 0)]
    [InlineData(19.99, 7, 10)]
    [InlineData(1234.56, 2, 5)]
    [InlineData(0.99, 13, 7.5)]
    public async Task TC127_TotalDeFactura_IgualAlDeLaVentaALaCuentaPorCobrarYAlXml(double precio, int cantidad, double descuento)
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var p = await e.ProductoAsync("TOT-1", (decimal)precio);
        var otro = await e.ProductoAsync("TOT-2", 7.77m);

        var facturaId = await FacturarConDescuentoAsync(e, e.Empresa, MetodoPago.Credito, (p, cantidad, (decimal)descuento), (otro, 3, 0m));

        var factura = await e.Context.Facturas.AsNoTracking().Include(f => f.Venta).ThenInclude(v => v.Detalles).Include(f => f.CuentaPorCobrar).SingleAsync(f => f.Id == facturaId);
        var venta = factura.Venta;
        factura.MontoTotal.Should().Be(venta.TotalGeneral);
        factura.CuentaPorCobrar!.MontoOriginal.Should().Be(factura.MontoTotal);
        factura.CuentaPorCobrar.SaldoPendiente.Should().Be(factura.MontoTotal);
        venta.SubTotal.Should().Be(venta.Detalles.Sum(d => d.SubTotalLinea));
        (venta.SubTotal + venta.ImpuestoTotal).Should().Be(venta.TotalGeneral);

        var xml = XDocument.Parse((await e.ComprobanteVigenteAsync(facturaId)).XmlFirmado);
        var totales = Totales(xml.ToString());
        Valor(totales, "MontoTotal").Should().Be(factura.MontoTotal);
        Valor(totales, "MontoGravadoTotal").Should().Be(xml.Descendants("Item").Sum(i => Valor(i, "MontoItem")));
        (Valor(totales, "MontoGravadoTotal") + Valor(totales, "TotalITBIS")).Should().Be(Valor(totales, "MontoTotal"));
    }

    // ---- Tipo de comprobante y umbral del resumen ---------------------------------------------------------

    [Theory]
    [InlineData(TipoDocumento.RNC, "131000017", "E31")]
    [InlineData(TipoDocumento.Cedula, "00100000025", "E32")]
    [InlineData(TipoDocumento.Pasaporte, "PX998877", "E32")]
    public async Task TC128_TipoDeComprobante_DependeDelDocumentoDelCliente(TipoDocumento tipo, string documento, string prefijo)
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var cliente = await e.ClienteAsync(tipo, documento);

        var facturaId = await e.FacturarAsync(cliente, MetodoPago.Efectivo, (e.A, 1));

        (await e.Context.Facturas.AsNoTracking().SingleAsync(f => f.Id == facturaId)).NCF.Should().StartWith(prefijo);
    }

    [Theory]
    [InlineData(211_864.40, true)]   // total 249,999.99: bajo el umbral, se informa por resumen (RFCE)
    [InlineData(211_864.41, false)]  // total 250,000.00: en el umbral ya se envía el e-CF completo
    public async Task TC129_ConsumoEnElBordeDelUmbral_SoloBajoLos250MilVaPorResumen(double precio, bool esResumen)
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var p = await e.ProductoAsync("UMB-1", (decimal)precio);

        var facturaId = await e.FacturarAsync(e.Consumidor, MetodoPago.Transferencia, (p, 1));

        var comprobante = await e.ComprobanteVigenteAsync(facturaId);
        comprobante.ENcf.Should().StartWith("E32");
        comprobante.EsResumen.Should().Be(esResumen);
        comprobante.EstadoDgii.Should().Be(EstadoDgii.Aceptado);
    }

    [Fact]
    public async Task TC130_ClienteConPasaporte_SeIdentificaComoExtranjeroEnElECf()
    {
        var e = await EscenarioFacturacion.CrearAsync();

        var facturaId = await e.FacturarAsync(e.Consumidor, MetodoPago.Efectivo, (e.A, 1));

        var comprador = XDocument.Parse((await e.ComprobanteVigenteAsync(facturaId)).XmlFirmado).Descendants("Comprador").Single();
        comprador.Element("IdentificadorExtranjero")?.Value.Should().Be("PA123456");
        comprador.Element("RNCComprador").Should().BeNull("un pasaporte no es un RNC ni una cédula");
    }

    // ---- Notas de crédito -----------------------------------------------------------------------------------

    [Fact]
    public async Task TC131_NotasParcialesConRedondeo_SumanExactamenteElTotalFacturado()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var p = await e.ProductoAsync("NCR-1", 33.33m);
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (p, 3)); // 99.99 + 18.00 = 117.99
        var detalleId = await e.Context.DetallesVenta.Select(d => d.Id).SingleAsync();

        for (var i = 0; i < 3; i++)
        {
            var r = await e.Notas.EmitirAsync(new NotaCreditoViewModel { FacturaId = facturaId, Motivo = "Devolución", EsTotal = false, Lineas = [new LineaNotaCreditoViewModel { DetalleVentaId = detalleId, Cantidad = 1 }] });
            r.Exito.Should().BeTrue(r.Mensaje);
            e.Context.ChangeTracker.Clear();
        }

        var notas = await e.Context.NotasCredito.AsNoTracking().ToListAsync();
        notas.Sum(n => n.Monto).Should().Be(117.99m);
        notas.Sum(n => n.MontoItbis).Should().Be(18.00m);
        (await e.Context.Facturas.AsNoTracking().SingleAsync()).EstadoFactura.Should().Be(EstadoFactura.Anulada);
        (await e.Notas.EmitirAsync(new NotaCreditoViewModel { FacturaId = facturaId, Motivo = "Otra", EsTotal = true })).Exito.Should().BeFalse();
        (await e.ExistenciaAsync(p)).Should().Be(50);
    }

    [Fact]
    public async Task TC132_NotaSobreFacturaACreditoParcialmentePagada_AplicaAlSaldoYElExcesoQuedaAFavor()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 10)); // 1,180.00
        var cuentaId = await e.CuentaDeAsync(facturaId);
        (await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = cuentaId, Monto = 1_000m })).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();
        var detalleId = await e.Context.DetallesVenta.Select(d => d.Id).SingleAsync();

        var r = await e.Notas.EmitirAsync(new NotaCreditoViewModel { FacturaId = facturaId, Motivo = "Devolución", EsTotal = false, Lineas = [new LineaNotaCreditoViewModel { DetalleVentaId = detalleId, Cantidad = 2 }] });

        r.Exito.Should().BeTrue(r.Mensaje);
        r.SaldoAFavor.Should().Be(56m, "la nota es de 236.00 y solo quedaban 180.00 por cobrar");
        e.Context.ChangeTracker.Clear();
        var cuenta = await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync();
        cuenta.SaldoPendiente.Should().Be(0m);
        cuenta.EstadoCuenta.Should().Be(EstadoCuenta.Saldada);
        (await e.Context.Facturas.AsNoTracking().SingleAsync()).EstadoFactura.Should().Be(EstadoFactura.Pagada);
        (await e.ExistenciaAsync(e.A)).Should().Be(2, "las 2 unidades devueltas vuelven al inventario");
    }

    // ---- Cobros ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task TC133_Cobro_ConMetodoDePagoFueraDelCatalogo_SeRechaza()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));

        var r = await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = await e.CuentaDeAsync(facturaId), Monto = 10m, MetodoPago = (MetodoPago)99 });

        r.Exito.Should().BeFalse("un formulario manipulado no debe guardar un método de pago inexistente");
        (await e.Context.Pagos.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TC134_Cobro_ConReferenciaDeMasDe60Caracteres_SeRechazaSinTocarElSaldo()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));

        var r = await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = await e.CuentaDeAsync(facturaId), Monto = 10m, Referencia = new string('X', 61) });

        r.Exito.Should().BeFalse();
        (await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync()).SaldoPendiente.Should().Be(118m);
    }

    [Fact]
    public async Task TC135_Venta_ConMetodoDePagoFueraDelCatalogo_SeRechazaAlGuardar()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var modelo = e.Formulario(e.Empresa, (MetodoPago)42, (e.A, 1));

        var r = await e.Ventas.GuardarPrefacturaAsync(modelo);

        r.Exito.Should().BeFalse();
        (await e.Context.Ventas.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TC136_Cobro_ConMasDeDosDecimales_SeRedondeaComoLaFactura()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1)); // 118.00

        var r = await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel { CuentaId = await e.CuentaDeAsync(facturaId), Monto = 100.005m });

        r.Exito.Should().BeTrue(r.Mensaje);
        (await e.Context.Pagos.AsNoTracking().SingleAsync()).Monto.Should().Be(100.01m);
        r.SaldoRestante.Should().Be(17.99m);
    }

    // ---- Vencimientos, litigio y bloqueo de crédito -------------------------------------------------------

    [Fact]
    public async Task TC137_ElDiaDelVencimientoLaCuentaSigueAlDia_ElDiaSiguienteEsVencida()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var hoy = HoraDominicana.Hoy();
        var alDia = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));
        var vencida = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));
        await e.VencerEnAsync(alDia, hoy);
        await e.VencerEnAsync(vencida, hoy.AddDays(-1));

        var cuentas = (await e.Facturacion.ListarCuentasPorCobrarAsync(new CuentaPorCobrarFiltroViewModel())).Items;

        cuentas.Single(c => c.FacturaId == alDia).Should().Match<CuentaPorCobrarListItemDto>(c => c.EstadoCuenta == EstadoCuenta.AlDia && c.DiasVencida == 0);
        cuentas.Single(c => c.FacturaId == vencida).Should().Match<CuentaPorCobrarListItemDto>(c => c.EstadoCuenta == EstadoCuenta.Vencida && c.DiasVencida == 1);
    }

    [Fact]
    public async Task TC138_CuentaVencida_BloqueaNuevasVentasACredito()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));
        await e.VencerEnAsync(facturaId, HoraDominicana.Hoy().AddDays(-5));
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));

        var r = await e.Emision.EmitirAsync(ventaId);

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("vencidas");
    }

    [Fact]
    public async Task TC139_CuentaEnLitigio_NoSeMarcaVencidaNiBloqueaElCredito()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));
        await e.VencerEnAsync(facturaId, HoraDominicana.Hoy().AddDays(-20));
        await e.MarcarEnLitigioAsync(facturaId);

        var cuentas = (await e.Facturacion.ListarCuentasPorCobrarAsync(new CuentaPorCobrarFiltroViewModel())).Items;
        var formulario = await e.Ventas.ObtenerFormularioAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));
        var r = await e.Emision.EmitirAsync(ventaId);

        cuentas.Single().EstadoCuenta.Should().Be(EstadoCuenta.EnLitigio, "un proceso automático no debe pisar un litigio");
        formulario.Clientes.Single(c => c.Id == e.Empresa.Id).TieneCuentasVencidas.Should().BeFalse();
        r.Exito.Should().BeTrue(r.Mensaje);
    }

    [Fact]
    public async Task TC206_Api_ClienteConCuentaEnLitigio_NoSeMarcaConCuentasVencidas()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));
        await e.VencerEnAsync(facturaId, HoraDominicana.Hoy().AddDays(-10));
        await e.MarcarEnLitigioAsync(facturaId);

        var cliente = await new ConsultaApiService(e.Context).ObtenerClienteAsync(e.Empresa.Id);

        cliente.Should().NotBeNull();
        cliente!.TieneCuentasVencidas.Should().BeFalse("la emisión excluye las cuentas en litigio y la API debe usar el mismo criterio");
        cliente.SaldoPendiente.Should().Be(118m, "el saldo en litigio sigue debiéndose aunque no esté vencido");
    }

    // ---- Secuencias y alcance -------------------------------------------------------------------------------

    [Fact]
    public async Task TC140_UnaEmisionFallida_NoConsumeNumeracionFiscalNiInterna()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockB: 1);
        var antes = (E31: await e.SiguienteAsync("E31"), F: await e.SiguienteAsync(Secuencia.Factura), V: await e.SiguienteAsync(Secuencia.Venta));
        var fallida = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1), (e.B, 5));

        (await e.Emision.EmitirAsync(fallida)).Exito.Should().BeFalse();
        e.Context.ChangeTracker.Clear();

        (await e.SiguienteAsync("E31")).Should().Be(antes.E31);
        (await e.SiguienteAsync(Secuencia.Factura)).Should().Be(antes.F);
        (await e.SiguienteAsync(Secuencia.Venta)).Should().Be(antes.V);
        var ok1 = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var ok2 = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var ncf = await e.Context.Facturas.AsNoTracking().Where(f => f.Id == ok1 || f.Id == ok2).OrderBy(f => f.Id).Select(f => f.NCF).ToListAsync();
        ncf.Should().Equal("E310000000001", "E310000000002");
    }

    [Fact]
    public async Task TC141_Vendedor_NoVeFacturasDeOtroVendedor()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var propia = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var otro = await e.OtroUsuarioAsync(RolesSistema.Vendedor);
        var ajeno = ServiciosPrueba.Facturacion(e.Context, otro);

        (await ajeno.ObtenerFacturaAsync(propia)).Should().BeNull();
        (await ajeno.ObtenerXmlAsync(propia)).Should().BeNull();
        (await ajeno.ListarFacturasAsync(new FacturaFiltroViewModel())).Items.Should().BeEmpty();
        (await e.Facturacion.ListarFacturasAsync(new FacturaFiltroViewModel())).Items.Should().ContainSingle();
    }
}
