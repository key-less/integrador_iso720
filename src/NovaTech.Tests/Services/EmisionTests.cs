using Microsoft.EntityFrameworkCore;
using NovaTech.Application.Ecf;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

/// <summary>Emitir convierte la prefactura en factura electrónica: descuenta, numera, firma y envía.</summary>
public class EmisionTests
{
    [Fact]
    public async Task Emitir_ClienteConRnc_GeneraCreditoFiscalE31FirmadoYAceptado()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));

        var r = await e.Emision.EmitirAsync(ventaId);

        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        var venta = await e.Context.Ventas.AsNoTracking().Include(v => v.Factura).SingleAsync();
        venta.EstadoVenta.Should().Be(EstadoVenta.Facturada);
        venta.NumeroVenta.Should().StartWith("V-", "al emitir deja el número de prefactura y toma el de venta");
        venta.Factura!.NCF.Should().Be("E310000000001");
        venta.Factura.EstadoFactura.Should().Be(EstadoFactura.Pagada);
        (await e.ExistenciaAsync(e.A)).Should().Be(8);

        var comprobante = await e.ComprobanteVigenteAsync(r.FacturaId!.Value);
        comprobante.TipoEcf.Should().Be(TipoEcf.CreditoFiscal);
        comprobante.EsResumen.Should().BeFalse();
        comprobante.EstadoDgii.Should().Be(EstadoDgii.Aceptado);
        comprobante.TrackId.Should().NotBeNullOrEmpty();
        comprobante.CodigoSeguridad.Should().HaveLength(6);
        FirmadorXml.Verificar(comprobante.XmlFirmado).Should().BeTrue();
    }

    [Fact]
    public async Task Emitir_ConsumidorSinRnc_GeneraConsumoE32InformadoPorResumen()
    {
        var e = await EscenarioFacturacion.CrearAsync();

        var facturaId = await e.FacturarAsync(e.Consumidor, MetodoPago.Efectivo, (e.A, 1));

        var comprobante = await e.ComprobanteVigenteAsync(facturaId);
        comprobante.ENcf.Should().Be("E320000000001");
        comprobante.TipoEcf.Should().Be(TipoEcf.Consumo);
        comprobante.EsResumen.Should().BeTrue("un consumo bajo el umbral se informa con resumen");
        comprobante.EstadoDgii.Should().Be(EstadoDgii.Aceptado);
        (await e.SiguienteAsync("E31")).Should().Be(1, "cada tipo de comprobante lleva su propia secuencia");
    }

    [Fact]
    public async Task Emitir_ACredito_CreaLaCuentaPorCobrarConElVencimientoPactado()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var formulario = e.Formulario(e.Empresa, MetodoPago.Credito, (e.A, 2));
        formulario.DiasCredito = 15;
        var ventaId = (await e.Ventas.GuardarPrefacturaAsync(formulario)).VentaId!.Value;

        (await e.Emision.EmitirAsync(ventaId)).Exito.Should().BeTrue();

        e.Context.ChangeTracker.Clear();
        var factura = await e.Context.Facturas.AsNoTracking().SingleAsync();
        var cuenta = await e.Context.CuentasPorCobrar.AsNoTracking().SingleAsync();
        factura.EstadoFactura.Should().Be(EstadoFactura.Emitida);
        cuenta.SaldoPendiente.Should().Be(236m);
        (cuenta.FechaVencimiento.Date - factura.FechaEmision.Date).Days.Should().BeInRange(14, 15);
    }

    [Fact]
    public async Task Emitir_DosVecesLaMismaPrefactura_SoloLaPrimeraDescuentaYNumera()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        (await e.Emision.EmitirAsync(ventaId)).Exito.Should().BeTrue();

        var segunda = await e.Emision.EmitirAsync(ventaId);

        segunda.Exito.Should().BeFalse();
        (await e.ExistenciaAsync(e.A)).Should().Be(8);
        (await e.Context.Facturas.CountAsync()).Should().Be(1);
        (await e.SiguienteAsync("E31")).Should().Be(2);
    }

    [Fact]
    public async Task Emitir_ExistenciaInsuficienteEnUnaLinea_RevierteTodoYLaPrefacturaSigueEditable()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 10, stockB: 3);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2), (e.B, 5));

        var r = await e.Emision.EmitirAsync(ventaId);

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("Existencia insuficiente de B-1");
        (await e.ExistenciaAsync(e.A)).Should().Be(10, "el descuento de la primera línea se revierte");
        (await e.ExistenciaAsync(e.B)).Should().Be(3);
        (await e.Context.Facturas.CountAsync()).Should().Be(0);
        (await e.SiguienteAsync("E31")).Should().Be(1, "un e-NCF no se consume si la emisión falla");
        (await e.SiguienteAsync(Secuencia.Venta)).Should().Be(1);
        var venta = await e.Context.Ventas.AsNoTracking().SingleAsync();
        venta.EstadoVenta.Should().Be(EstadoVenta.Pendiente);
        venta.NumeroVenta.Should().StartWith("P-");
        (await e.Ventas.ObtenerPrefacturaParaEdicionAsync(ventaId)).Should().NotBeNull();
    }

    [Fact]
    public async Task Emitir_FacturaAlPrecioVigente_NoAlDelDiaEnQueSeGuardo()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        await e.Context.Productos.Where(p => p.Id == e.A.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.PrecioUnitario, 120m));

        (await e.Emision.EmitirAsync(ventaId)).Exito.Should().BeTrue();

        (await e.Context.Facturas.AsNoTracking().SingleAsync()).MontoTotal.Should().Be(283.20m);
    }

    [Fact]
    public async Task TC217_Emitir_SiElTotalCambioDesdeLaVistaPrevia_PideRevisarAntesDeFacturar()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var vista = (await e.Ventas.ObtenerVistaPreviaAsync(ventaId))!;
        await e.Context.Productos.Where(p => p.Id == e.A.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.PrecioUnitario, 120m));

        var resultado = await e.Emision.EmitirAsync(ventaId, vista.Documento.Total);

        resultado.Exito.Should().BeFalse();
        resultado.Mensaje.Should().Contain("vista previa");
        (await e.Context.Facturas.CountAsync()).Should().Be(0);
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Pendiente);
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
        (await e.SiguienteAsync("E31")).Should().Be(1);
    }

    [Fact]
    public async Task Emitir_ENcfConsecutivosSinHuecos()
    {
        var e = await EscenarioFacturacion.CrearAsync();

        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));

        var numeros = await e.Context.Facturas.AsNoTracking().OrderBy(f => f.Id).Select(f => f.NCF).ToListAsync();
        numeros.Should().Equal("E310000000001", "E310000000002", "E310000000003");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Emitir_SecuenciaAgotadaOVencida_SeRechazaSinDescontarInventario(bool agotada)
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        if (agotada)
        {
            await e.Context.Secuencias.Where(s => s.Clave == "E31").ExecuteUpdateAsync(s => s.SetProperty(x => x.Hasta, 0L));
        }
        else
        {
            var ayer = DateTime.UtcNow.Date.AddDays(-2);
            await e.Context.Secuencias.Where(s => s.Clave == "E31").ExecuteUpdateAsync(s => s.SetProperty(x => x.FechaVencimiento, ayer));
        }

        var r = await e.Emision.EmitirAsync(ventaId);

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("E31").And.Contain("agotada o vencida");
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
        (await e.Context.Facturas.CountAsync()).Should().Be(0);
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Pendiente);
    }

    [Fact]
    public async Task Emitir_SiLaDgiiNoResponde_LaFacturaExisteYSuComprobanteQuedaPendienteDeEnvio()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var sinRed = ServiciosPrueba.Emision(e.Context, e.Autorizador, emisor: new EmisorSinConexion());

        var r = await sinRed.EmitirAsync(ventaId);

        r.Exito.Should().BeTrue("la venta ya ocurrió; el envío se puede repetir");
        r.Mensaje.Should().Contain("Atención");
        (await e.ExistenciaAsync(e.A)).Should().Be(8);
        (await e.ComprobanteVigenteAsync(r.FacturaId!.Value)).EstadoDgii.Should().Be(EstadoDgii.PendienteEnvio);

        e.Context.ChangeTracker.Clear();
        var reenvio = await e.Emision.ReenviarAsync(r.FacturaId.Value);

        reenvio.Exito.Should().BeTrue(reenvio.Mensaje);
        (await e.ComprobanteVigenteAsync(r.FacturaId.Value)).EstadoDgii.Should().Be(EstadoDgii.Aceptado);
        (await e.Context.ComprobantesElectronicos.CountAsync()).Should().Be(1, "reenviar no crea otro comprobante");
    }

    [Fact]
    public async Task ComprobanteRechazado_NoSeReenvia_SeReemiteConUnENcfNuevoYConservaElHistorial()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var rechazo = EscenarioFacturacion.ConRechazoForzado();
        var emitida = await ServiciosPrueba.Emision(e.Context, e.Autorizador, rechazo).EmitirAsync(ventaId);
        emitida.Exito.Should().BeTrue();
        emitida.Mensaje.Should().Contain("rechazó");
        var facturaId = emitida.FacturaId!.Value;
        e.Context.ChangeTracker.Clear();

        var reenvio = await e.Emision.ReenviarAsync(facturaId);
        e.Context.ChangeTracker.Clear();
        var reemision = await e.Emision.ReemitirAsync(facturaId);

        reenvio.Exito.Should().BeFalse("el e-NCF rechazado quedó consumido");
        reemision.Exito.Should().BeTrue(reemision.Mensaje);
        e.Context.ChangeTracker.Clear();
        var comprobantes = await e.Context.ComprobantesElectronicos.AsNoTracking().OrderBy(c => c.Id).ToListAsync();
        comprobantes.Select(c => c.EstadoDgii).Should().Equal(EstadoDgii.Rechazado, EstadoDgii.Aceptado);
        comprobantes.Select(c => c.ENcf).Should().Equal("E310000000001", "E310000000002");
        (await e.Context.Facturas.AsNoTracking().SingleAsync()).NCF.Should().Be("E310000000002");
        (await e.ExistenciaAsync(e.A)).Should().Be(8, "reemitir no vuelve a descontar inventario");
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "ComprobanteReemitido")).Should().Be(1);
    }

    [Fact]
    public async Task Reemitir_ComprobanteAceptado_SeRechaza()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));

        var r = await e.Emision.ReemitirAsync(facturaId);

        r.Exito.Should().BeFalse();
        (await e.Context.ComprobantesElectronicos.CountAsync()).Should().Be(1);
        (await e.SiguienteAsync("E31")).Should().Be(2);
    }

    [Fact]
    public async Task Vendedor_NoReenviaNiReemiteFacturasAjenas()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var ajeno = ServiciosPrueba.Emision(e.Context, await e.OtroUsuarioAsync(RolesSistema.Vendedor));

        (await ajeno.ReenviarAsync(facturaId)).Exito.Should().BeFalse();
        (await ajeno.ReemitirAsync(facturaId)).Exito.Should().BeFalse();
        (await ServiciosPrueba.Facturacion(e.Context, await e.OtroUsuarioAsync(RolesSistema.Vendedor)).ObtenerXmlAsync(facturaId)).Should().BeNull();
    }
}
