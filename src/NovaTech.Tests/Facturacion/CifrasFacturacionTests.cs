using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Helpers;
using NovaTech.Tests.Services;

namespace NovaTech.Tests.Facturacion;

/// <summary>
/// Fase B de la Parte 3 (diseño §4.B): las cifras de los reportes nuevos tienen que cuadrar con la base de datos.
/// Cada prueba calcula el esperado directamente de las tablas (facturas, pagos, notas, cuentas por cobrar) y lo
/// compara con lo que informa el servicio, de modo que un error de redondeo, de fecha o de alcance salta aquí.
/// </summary>
public class CifrasFacturacionTests
{
    private static Formato607Service Servicio607(EscenarioFacturacion e) =>
        new(e.Context, Options.Create(ServiciosPrueba.OpcionesEcf()));

    private static EstadoCuentaService ServicioEstado(EscenarioFacturacion e, UsuarioActualFalso? actor = null) =>
        new(e.Context, actor ?? e.Actor, Options.Create(ServiciosPrueba.OpcionesEcf()));

    private static CuadreCajaService ServicioCuadre(EscenarioFacturacion e, UsuarioActualFalso? actor = null) =>
        new(e.Context, actor ?? e.Actor);

    private static ReporteService ServicioReportes(EscenarioFacturacion e) => new(e.Context, e.Actor);

    private static DateOnly Hoy() => DateOnly.FromDateTime(HoraDominicana.Hoy());

    private static async Task<int> NotaTotalAsync(EscenarioFacturacion e, int facturaId)
    {
        var r = await e.Notas.EmitirAsync(new NotaCreditoViewModel { FacturaId = facturaId, Motivo = "Anulación", EsTotal = true });
        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        return r.NotaId!.Value;
    }

    private static async Task NotaDeUnaUnidadAsync(EscenarioFacturacion e, int facturaId)
    {
        var detalleId = await e.Context.DetallesVenta.AsNoTracking().Where(d => d.Venta.Factura!.Id == facturaId).Select(d => d.Id).FirstAsync();
        var r = await e.Notas.EmitirAsync(new NotaCreditoViewModel
        {
            FacturaId = facturaId,
            Motivo = "Devolución",
            EsTotal = false,
            Lineas = [new LineaNotaCreditoViewModel { DetalleVentaId = detalleId, Cantidad = 1 }]
        });
        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
    }

    private static async Task<ResultadoPago> CobrarAsync(EscenarioFacturacion e, int facturaId, decimal monto, MetodoPago metodo = MetodoPago.Efectivo,
        UsuarioActualFalso? actor = null, string? referencia = null, Guid? clave = null)
    {
        var cuentaId = await e.CuentaDeAsync(facturaId);
        var servicio = actor is null ? e.Facturacion : ServiciosPrueba.Facturacion(e.Context, actor);
        var r = await servicio.RegistrarPagoAsync(new PagoCuentaViewModel
        {
            CuentaId = cuentaId,
            Monto = monto,
            MetodoPago = metodo,
            Referencia = referencia,
            ClaveOperacion = clave ?? Guid.NewGuid()
        });
        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        return r;
    }

    // ---- Permisos del contrato ------------------------------------------------------------------------------

    [Theory]
    [InlineData(RolesSistema.Administrador, true)]
    [InlineData(RolesSistema.Supervisor, true)]
    [InlineData(RolesSistema.Facturacion, true)]
    [InlineData(RolesSistema.Vendedor, false)]
    [InlineData(RolesSistema.Almacen, false)]
    public void TC153_PermisoReportesFiscal_SoloAdministradorSupervisorYFacturacion(string rol, bool esperado)
    {
        Permisos.Todos.Should().Contain(Permisos.ReporteFiscal);
        Permisos.ReporteFiscal.Should().Be("Reportes.Fiscal");
        MatrizPermisos.Tiene(rol, Permisos.ReporteFiscal).Should().Be(esperado);
    }

    [Fact]
    public void TC154_CadaPantallaNuevaDeclaraElPermisoDelContrato()
    {
        static string? Politica(Type controlador, string accion) =>
            controlador.GetMethod(accion)!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Select(a => a.Policy).FirstOrDefault();

        var facturacion = typeof(NovaTech.Web.Controllers.FacturacionController);
        var reportes = typeof(NovaTech.Web.Controllers.ReportesController);

        // Estado de cuenta: Facturacion.Ver (a nivel de la clase) + Clientes.Ver (en la acción).
        facturacion.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
            .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Select(a => a.Policy).Should().Contain(Permisos.FacturacionVer);
        Politica(facturacion, "EstadoCuenta").Should().Be(Permisos.ClientesVer);
        Politica(facturacion, "CuadreCaja").Should().Be(Permisos.CajaCuadrar);
        Politica(facturacion, "AprobarCuadre").Should().Be(Permisos.CajaAprobarCuadre);
        Politica(facturacion, "RechazarCuadre").Should().Be(Permisos.CajaAprobarCuadre);
        Politica(reportes, "Antiguedad").Should().Be(Permisos.ReporteCuentasPorCobrar);
        Politica(reportes, "Formato607").Should().Be(Permisos.ReporteFiscal);
    }

    // ---- Recibo de ingreso ----------------------------------------------------------------------------------

    [Fact]
    public async Task TC155_Recibo_LlevaTodosLosCamposYElSaldoNuevoEsElDeLaCuenta()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 10)); // 1,180.00
        var cobro = await CobrarAsync(e, facturaId, 500m, MetodoPago.Transferencia, referencia: "TRF-7788");

        var recibo = await e.Facturacion.ObtenerReciboAsync(cobro.PagoId!.Value);

        recibo.Should().NotBeNull();
        recibo!.NumeroRecibo.Should().Be("REC-00000001");
        recibo.Emisor.Rnc.Should().NotBeNullOrWhiteSpace();
        recibo.Emisor.RazonSocial.Should().NotBeNullOrWhiteSpace();
        recibo.Cliente.Should().Be("Empresa Uno");
        recibo.DocumentoCliente.Should().Be("130000001");
        recibo.NumeroFactura.Should().StartWith("F");
        recibo.NcfFactura.Should().StartWith("E31");
        recibo.MontoFactura.Should().Be(1_180m);
        recibo.SaldoAnterior.Should().Be(1_180m);
        recibo.Monto.Should().Be(500m);
        recibo.SaldoNuevo.Should().Be(680m);
        recibo.MetodoPago.Should().Be(MetodoPago.Transferencia);
        recibo.Referencia.Should().Be("TRF-7788");
        recibo.Cajero.Should().Be("Usuario actor@test.com", "el cajero es la persona que registró el cobro, no el nombre de la sesión");
        recibo.MontoEnLetras.ToUpperInvariant().Should().Contain("QUINIENTOS", "el monto va escrito en letras");

        var saldoCuenta = await e.Context.CuentasPorCobrar.AsNoTracking().Where(c => c.FacturaId == facturaId).Select(c => c.SaldoPendiente).SingleAsync();
        recibo.SaldoNuevo.Should().Be(saldoCuenta);
    }

    [Fact]
    public async Task TC156_Recibos_NumeranSinHuecosYCadaUnoCongelaSuSaldoAnterior()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 10));
        var primero = await CobrarAsync(e, facturaId, 300m);
        var segundo = await CobrarAsync(e, facturaId, 200m, MetodoPago.Tarjeta);

        var r1 = await e.Facturacion.ObtenerReciboAsync(primero.PagoId!.Value);
        var r2 = await e.Facturacion.ObtenerReciboAsync(segundo.PagoId!.Value);

        (r1!.NumeroRecibo, r2!.NumeroRecibo).Should().Be(("REC-00000001", "REC-00000002"));
        (r1.SaldoAnterior, r1.SaldoNuevo).Should().Be((1_180m, 880m));
        (r2.SaldoAnterior, r2.SaldoNuevo).Should().Be((880m, 680m), "el segundo recibo parte del saldo que dejó el primero");
        (await e.SiguienteAsync(Secuencia.Recibo)).Should().Be(3);
    }

    [Fact]
    public async Task TC157_Recibo_ElPdfSeGeneraConTodosLosDatos()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 10));
        var cobro = await CobrarAsync(e, facturaId, 500m, referencia: "EFE-1");
        var recibo = (await e.Facturacion.ObtenerReciboAsync(cobro.PagoId!.Value))!;

        var pdf = new ExportadorFactura().ExportarReciboPdf(recibo);

        pdf.Take(4).Should().Equal((byte)'%', (byte)'P', (byte)'D', (byte)'F');
        pdf.Length.Should().BeGreaterThan(1_500);
    }

    [Fact]
    public async Task TC158_CobroConLaMismaClave_NoDuplicaElPagoNiRebajaDosVecesElSaldo()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 10));
        var clave = Guid.NewGuid();

        var primero = await CobrarAsync(e, facturaId, 400m, clave: clave);
        var repetido = await CobrarAsync(e, facturaId, 400m, clave: clave);

        primero.EsReintento.Should().BeFalse();
        repetido.EsReintento.Should().BeTrue();
        repetido.PagoId.Should().Be(primero.PagoId);
        repetido.NumeroRecibo.Should().Be(primero.NumeroRecibo);
        (await e.Context.Pagos.CountAsync()).Should().Be(1);
        (await e.Context.CuentasPorCobrar.AsNoTracking().Select(c => c.SaldoPendiente).SingleAsync()).Should().Be(780m);
        (await e.SiguienteAsync(Secuencia.Recibo)).Should().Be(2, "el reintento no consume otro número de recibo");
    }

    [Fact]
    public async Task TC159_ReintentoDeUnCobroQueSaldoLaCuenta_DevuelveElReciboEnVezDeFallar()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1)); // 118.00
        var clave = Guid.NewGuid();
        await CobrarAsync(e, facturaId, 118m, clave: clave);

        var repetido = await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel
        {
            CuentaId = await e.CuentaDeAsync(facturaId),
            Monto = 118m,
            MetodoPago = MetodoPago.Efectivo,
            ClaveOperacion = clave
        });

        repetido.Exito.Should().BeTrue("el doble clic sobre el último cobro no debe mostrar «la cuenta ya está saldada»");
        repetido.EsReintento.Should().BeTrue();
    }

    [Fact]
    public async Task TC160_LaClaveDeOperacionDelPago_TieneIndiceUnicoFiltrado()
    {
        var e = await EscenarioFacturacion.CrearAsync();

        var indice = e.Context.Model.FindEntityType(typeof(Pago))!.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Pago.ClaveOperacion)]));

        indice.IsUnique.Should().BeTrue();
        indice.GetFilter().Should().NotBeNullOrWhiteSpace("los cobros anteriores no tienen clave y no deben chocar entre sí");
    }

    // ---- Formato 607 ----------------------------------------------------------------------------------------

    /// <summary>Cinco comprobantes del mes (uno por cada forma de pago y tipo de identificación) y una nota de crédito total.</summary>
    private sealed record Escenario607(EscenarioFacturacion E, int Rnc, int Consumo, int Cedula, int Transferencia, int Anulada, int NotaAnulada);

    private static async Task<Escenario607> Armar607Async()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var cedula = await e.ClienteAsync(TipoDocumento.Cedula, "001-1234567-8", nombre: "Persona Cédula");
        var rnc = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 2));          // 200.00 + 36.00 = 236.00
        var consumo = await e.FacturarAsync(e.Consumidor, MetodoPago.Efectivo, (e.B, 1));  // 50.00 + 9.00 = 59.00
        var porCedula = await e.FacturarAsync(cedula, MetodoPago.Tarjeta, (e.A, 1));       // 100.00 + 18.00 = 118.00
        var transferencia = await e.FacturarAsync(e.Empresa, MetodoPago.Transferencia, (e.A, 3)); // 300.00 + 54.00 = 354.00
        var anulada = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));     // 118.00
        var nota = await NotaTotalAsync(e, anulada);
        return new Escenario607(e, rnc, consumo, porCedula, transferencia, anulada, nota);
    }

    private static async Task<string> NcfAsync(EscenarioFacturacion e, int facturaId) =>
        (await e.Context.Facturas.AsNoTracking().Where(f => f.Id == facturaId).Select(f => f.NCF).SingleAsync())!;

    [Fact]
    public async Task TC161_Formato607_CadaComprobanteLlevaSuIdentificacionFormaDePagoYNcfModificado()
    {
        var s = await Armar607Async();
        var e = s.E;
        var hoy = Hoy();

        var dto = await Servicio607(e).GenerarAsync(hoy.Year, hoy.Month);

        dto.Periodo.Should().Be(hoy.ToString("yyyyMM", CultureInfo.InvariantCulture));
        dto.RncEmisor.Should().Be("132154789");
        dto.CantidadRegistros.Should().Be(6, "cinco comprobantes de venta y la nota de crédito de la factura anulada");

        var rnc = dto.Registros.Single(r => r.Credito == 236m);
        rnc.TipoIdentificacion.Should().Be(TipoIdentificacion607.Rnc);
        rnc.RncCedula.Should().Be("130000001");
        (rnc.MontoFacturado, rnc.ItbisFacturado, rnc.Credito).Should().Be((200m, 36m, 236m));
        rnc.NcfModificado.Should().BeNull();
        rnc.TipoIngreso.Should().Be("01");
        rnc.FechaComprobante.Should().Be(hoy);

        var consumo = dto.Registros.Single(r => r.Efectivo == 59m);
        consumo.TipoIdentificacion.Should().Be(TipoIdentificacion607.Pasaporte);
        consumo.RncCedula.Should().Be("PA123456");
        (consumo.MontoFacturado, consumo.ItbisFacturado, consumo.Efectivo).Should().Be((50m, 9m, 59m));
        consumo.Ncf.Should().StartWith("E32");

        var cedula = dto.Registros.Single(r => r.Tarjeta == 118m);
        cedula.TipoIdentificacion.Should().Be(TipoIdentificacion607.Cedula);
        cedula.RncCedula.Should().Be("00112345678", "el archivo de la DGII va sin guiones");

        var transferencia = dto.Registros.Single(r => r.ChequeTransferencia == 354m);
        transferencia.TipoIdentificacion.Should().Be(TipoIdentificacion607.Rnc);

        dto.Registros.Should().OnlyContain(r => r.FormasDePago == r.MontoFacturado + r.ItbisFacturado,
            "las formas de pago de cada comprobante suman su total");
        dto.Registros.Should().OnlyContain(r => r.ItbisRetenido == 0 && r.ItbisPercibido == 0 && r.RetencionRenta == 0 && r.IsrPercibido == 0
                                                && r.ImpuestoSelectivo == 0 && r.OtrosImpuestos == 0 && r.PropinaLegal == 0 && r.Bonos == 0 && r.Permuta == 0 && r.OtrasFormas == 0);
    }

    [Fact]
    public async Task TC162_Formato607_LaFacturaAnuladaPorNotaTotalApareceConSuNota()
    {
        var s = await Armar607Async();
        var e = s.E;
        var hoy = Hoy();
        var ncfFactura = await NcfAsync(e, s.Anulada);
        var nota = await e.Context.NotasCredito.AsNoTracking().SingleAsync(n => n.Id == s.NotaAnulada);

        var dto = await Servicio607(e).GenerarAsync(hoy.Year, hoy.Month);

        dto.Registros.Should().ContainSingle(r => r.Ncf == ncfFactura && !r.EsNotaCredito, "la factura anulada se emitió y se declara");
        var registroNota = dto.Registros.Single(r => r.Ncf == nota.NCF);
        registroNota.NcfModificado.Should().Be(ncfFactura, "la nota de crédito informa el NCF que modifica");
        registroNota.Ncf.Should().StartWith("E34");
        (registroNota.MontoFacturado + registroNota.ItbisFacturado).Should().Be(nota.Monto);
        registroNota.Efectivo.Should().Be(nota.Monto, "la nota lleva la forma de pago de la factura que corrige");
    }

    [Fact]
    public async Task TC163_Formato607_ElTotalFacturadoEsLaSumaDeLasFacturasDelPeriodoMenosLasNotas()
    {
        var s = await Armar607Async();
        var e = s.E;
        var hoy = Hoy();

        var dto = await Servicio607(e).GenerarAsync(hoy.Year, hoy.Month);

        var facturas = await e.Context.Facturas.AsNoTracking().Include(f => f.Venta).ToListAsync();
        var notas = await e.Context.NotasCredito.AsNoTracking().ToListAsync();
        (dto.MontoFacturas + dto.ItbisFacturas).Should().Be(facturas.Sum(f => f.MontoTotal));
        dto.MontoFacturas.Should().Be(facturas.Sum(f => f.Venta.SubTotal));
        dto.ItbisFacturas.Should().Be(facturas.Sum(f => f.Venta.ImpuestoTotal));
        (dto.MontoNotas + dto.ItbisNotas).Should().Be(notas.Sum(n => n.Monto));
        dto.ItbisNotas.Should().Be(notas.Sum(n => n.MontoItbis));
        (dto.MontoFacturas + dto.ItbisFacturas - dto.MontoNotas - dto.ItbisNotas).Should().Be(facturas.Sum(f => f.MontoTotal) - notas.Sum(n => n.Monto));
        (dto.MontoFacturas + dto.ItbisFacturas).Should().Be(236m + 59m + 118m + 354m + 118m);
    }

    [Fact]
    public async Task TC164_Formato607_ElPeriodoSoloIncluyeLosComprobantesDeEseMes()
    {
        var s = await Armar607Async();
        var hoy = Hoy();
        var mesAnterior = hoy.AddMonths(-1);
        var mesSiguiente = hoy.AddMonths(1);

        var anterior = await Servicio607(s.E).GenerarAsync(mesAnterior.Year, mesAnterior.Month);
        var siguiente = await Servicio607(s.E).GenerarAsync(mesSiguiente.Year, mesSiguiente.Month);

        anterior.CantidadRegistros.Should().Be(0);
        siguiente.CantidadRegistros.Should().Be(0);
        anterior.Periodo.Should().Be(mesAnterior.ToString("yyyyMM", CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task TC165_Formato607_UnComprobanteRechazadoPorLaDgiiNoSeDeclaraHastaQueSeReemite()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var hoy = Hoy();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var emitida = await ServiciosPrueba.Emision(e.Context, e.Autorizador, EscenarioFacturacion.ConRechazoForzado()).EmitirAsync(ventaId);
        e.Context.ChangeTracker.Clear();

        var antes = await Servicio607(e).GenerarAsync(hoy.Year, hoy.Month);
        (await e.Emision.ReemitirAsync(emitida.FacturaId!.Value)).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();
        var despues = await Servicio607(e).GenerarAsync(hoy.Year, hoy.Month);

        antes.CantidadRegistros.Should().Be(0);
        antes.Excluidos.Should().Be(1);
        despues.CantidadRegistros.Should().Be(1);
        despues.Registros[0].Ncf.Should().Be("E310000000002", "se declara el e-NCF nuevo y no el rechazado");
    }

    [Fact]
    public async Task TC166_Formato607Txt_EncabezadoConRncPeriodoYCantidad_Y23CamposPorRegistro()
    {
        var s = await Armar607Async();
        var hoy = Hoy();
        var dto = await Servicio607(s.E).GenerarAsync(hoy.Year, hoy.Month);

        var bytes = Formato607Service.GenerarTxtBytes(dto);
        var texto = System.Text.Encoding.UTF8.GetString(bytes);
        var lineas = texto.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        bytes.Take(3).Should().NotEqual(new byte[] { 0xEF, 0xBB, 0xBF }, "el archivo va sin BOM");
        lineas[0].Should().Be($"607|132154789|{hoy:yyyyMM}|6");
        lineas.Skip(1).Should().HaveCount(6);
        lineas.Skip(1).Should().OnlyContain(l => l.Split('|', StringSplitOptions.None).Length == 23);
        Formato607Service.NombreArchivo(dto).Should().Be($"DGII_F_607_132154789_{hoy:yyyyMM}.TXT");

        var campos = lineas.Skip(1).Select(l => l.Split('|')).Single(c => c[19] == "236.00");
        campos[0].Should().Be("130000001");
        campos[1].Should().Be("1");
        campos[2].Should().StartWith("E31");
        campos[3].Should().BeEmpty();
        campos[4].Should().Be("01");
        campos[5].Should().Be(hoy.ToString("yyyyMMdd"));
        campos[7].Should().Be("200.00");
        campos[8].Should().Be("36.00");
        campos.Skip(9).Take(10).Where((_, i) => i != 10).Should().OnlyContain(c => c == "" || c == "236.00");
        campos[16].Should().BeEmpty("efectivo");
        campos[19].Should().Be("236.00", "venta a crédito");

        var nota = lineas.Skip(1).Select(l => l.Split('|')).Single(c => c[2].StartsWith("E34"));
        nota[3].Should().StartWith("E31", "el NCF modificado de la nota es el de la factura anulada");
    }

    [Fact]
    public async Task TC167_Formato607Excel_TrasladaLas23ColumnasYLosTotalesDelPeriodo()
    {
        var s = await Armar607Async();
        var hoy = Hoy();
        var dto = await Servicio607(s.E).GenerarAsync(hoy.Year, hoy.Month);

        var reporte = Formato607Service.ComoReporte(dto, "Tester");
        var excel = new ExportadorReportes().ExportarExcel(reporte);

        reporte.Columnas.Should().HaveCount(23);
        reporte.TotalFilas.Should().Be(6);
        reporte.Filtros.Should().Contain(f => f.Etiqueta == "Cantidad de registros" && f.Valor == "6");
        excel.Length.Should().BeGreaterThan(2_000);
    }

    // ---- Cuadre de caja -------------------------------------------------------------------------------------

    [Fact]
    public async Task TC168_CuadreDeCaja_ElTotalEsLaSumaDeLosPagosDelDiaMasLasVentasDeContado_PorMetodoYPorCajero()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var otro = await e.OtroUsuarioAsync(RolesSistema.Facturacion);
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));                   // 118.00 efectivo
        await e.FacturarAsync(e.Empresa, MetodoPago.Tarjeta, (e.B, 1));                    // 59.00 tarjeta
        var contadoTransferencia = await e.FacturarAsync(e.Empresa, MetodoPago.Transferencia, (e.A, 1)); // 118.00
        var credito = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 5));      // 590.00
        await CobrarAsync(e, credito, 200m, MetodoPago.Efectivo, otro);
        await CobrarAsync(e, credito, 100m, MetodoPago.Transferencia, otro);
        await CobrarAsync(e, credito, 90m, MetodoPago.Tarjeta, e.Autorizador);             // cobra quien autorizó las ventas
        await NotaTotalAsync(e, contadoTransferencia);                                      // devolución de 118.00 al cliente
        await NotaDeUnaUnidadAsync(e, credito);                                             // 118.00 que se aplican a la deuda, no a caja

        var cuadre = await ServicioCuadre(e).ObtenerAsync(Hoy(), null);

        var pagosDelDia = (await e.Context.Pagos.AsNoTracking().ToListAsync()).Sum(p => p.Monto);
        var contado = (await e.Context.Facturas.AsNoTracking().Where(f => f.MetodoPago != MetodoPago.Credito).ToListAsync()).Sum(f => f.MontoTotal);
        pagosDelDia.Should().Be(390m);
        cuadre.TotalCobrosCuenta.Should().Be(pagosDelDia, "el cuadre incluye cada recibo del día");
        cuadre.TotalVentasContado.Should().Be(contado);
        cuadre.TotalCobrado.Should().Be(pagosDelDia + contado).And.Be(685m);
        cuadre.CantidadDocumentos.Should().Be(6);

        cuadre.PorMetodo.Sum(t => t.Monto).Should().Be(cuadre.TotalCobrado);
        cuadre.PorMetodo.Single(t => t.Concepto == MetodoPago.Efectivo.Texto()).Monto.Should().Be(318m);
        cuadre.PorMetodo.Single(t => t.Concepto == MetodoPago.Tarjeta.Texto()).Monto.Should().Be(149m);
        cuadre.PorMetodo.Single(t => t.Concepto == MetodoPago.Transferencia.Texto()).Monto.Should().Be(218m);
        cuadre.PorMetodo.Sum(t => t.Cantidad).Should().Be(cuadre.CantidadDocumentos);

        cuadre.PorCajero.Sum(t => t.Monto).Should().Be(cuadre.TotalCobrado);
        cuadre.PorCajero.Should().HaveCount(3);
        cuadre.PorCajero.Single(t => t.Concepto == "Usuario actor@test.com").Monto.Should().Be(295m, "las ventas de contado van a la caja de quien vendió");
        cuadre.PorCajero.Single(t => t.Concepto == "Usuario autoriza@test.com").Monto.Should().Be(90m, "quien autoriza solo cuadra lo que él mismo cobró");
        cuadre.PorCajero.Single(t => t.Concepto != "Usuario actor@test.com" && t.Concepto != "Usuario autoriza@test.com").Monto.Should().Be(300m);

        cuadre.Notas.Should().HaveCount(2);
        cuadre.TotalNotas.Should().Be(236m);
        cuadre.TotalDevoluciones.Should().Be(118m, "solo la nota sobre la venta de contado devuelve dinero; la otra rebaja la deuda");
        cuadre.Neto.Should().Be(685m - 118m);
    }

    [Fact]
    public async Task TC169_CuadreDeCaja_FiltraPorCajeroYPorFecha()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var otro = await e.OtroUsuarioAsync(RolesSistema.Facturacion);
        var credito = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 5));
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        await CobrarAsync(e, credito, 200m, MetodoPago.Efectivo, otro);
        await CobrarAsync(e, credito, 100m, MetodoPago.Transferencia, otro);
        var otroId = otro.Id!.Value;

        var delOtro = await ServicioCuadre(e).ObtenerAsync(Hoy(), otroId);
        var ayer = await ServicioCuadre(e).ObtenerAsync(Hoy().AddDays(-1), null);

        delOtro.TotalCobrado.Should().Be(300m);
        delOtro.CantidadDocumentos.Should().Be(2);
        delOtro.PorCajero.Should().ContainSingle();
        ayer.CantidadDocumentos.Should().Be(0);
        ayer.Neto.Should().Be(0m);
    }

    [Fact]
    public async Task TC170_CuadreDeCaja_UnRolSinVerTodasLasVentasSoloCuadraSuPropiaCaja()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor, stockA: 100);
        var credito = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));                    // 236.00: la vendió él, aunque la autorizó otro
        await CobrarAsync(e, credito, 50m);                                                // 50.00 que cobró él
        await CobrarAsync(e, credito, 30m, MetodoPago.Efectivo, e.Autorizador);            // 30.00 en la caja del supervisor
        e.Context.ChangeTracker.Clear();

        var cuadre = await ServicioCuadre(e).ObtenerAsync(Hoy(), e.Autorizador.Id);

        cuadre.TotalCobrado.Should().Be(286m, "aunque pida la caja de otro, un vendedor solo ve la suya");
    }

    [Fact]
    public async Task TC205_CuadreDeCaja_ConservaElCobro_CuandoLuegoSeDesactivaElCliente()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var credito = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));
        await CobrarAsync(e, credito, 50m);

        await e.Context.Clientes.Where(c => c.Id == e.Empresa.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, false));
        e.Context.ChangeTracker.Clear();

        var cuadre = await ServicioCuadre(e).ObtenerAsync(Hoy(), null);

        cuadre.TotalCobrosCuenta.Should().Be(50m, "el dinero entró el día del cobro aunque el cliente se desactive después");
        cuadre.CantidadDocumentos.Should().Be(1);
    }

    [Fact]
    public async Task TC207_CuadreDeCaja_AtribuyeVentaContadoAQuienLaVendio_NoAQuienLaAutorizo()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var creador = await e.OtroUsuarioAsync(RolesSistema.Vendedor);
        var prefactura = await ServiciosPrueba.Ventas(e.Context, creador)
            .GuardarPrefacturaAsync(e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 1)));
        prefactura.Exito.Should().BeTrue(prefactura.Mensaje);
        var ventaId = prefactura.VentaId!.Value;

        var resultado = await ServiciosPrueba.Emision(e.Context, e.Actor).EmitirAsync(ventaId);
        resultado.Exito.Should().BeTrue(resultado.Mensaje);
        e.Context.ChangeTracker.Clear();

        var vendedor = await e.Context.Usuarios.AsNoTracking().SingleAsync(u => u.Id == creador.Id);
        (await e.Context.Ventas.AsNoTracking().Where(v => v.Id == ventaId).Select(v => v.UsuarioId).SingleAsync())
            .Should().Be(creador.Id, "la atribución comercial sigue perteneciendo a quien creó la prefactura");
        (await e.Context.Facturas.AsNoTracking().Where(f => f.VentaId == ventaId).Select(f => f.UsuarioEmisorId).SingleAsync())
            .Should().Be(e.Actor.Id);
        var cuadreVendedor = await ServicioCuadre(e).ObtenerAsync(Hoy(), creador.Id);
        var cuadreAutorizador = await ServicioCuadre(e).ObtenerAsync(Hoy(), e.Actor.Id);

        cuadreVendedor.Ingresos.Should().ContainSingle().Which.Cajero.Should().Be(vendedor.NombreCompleto);
        cuadreAutorizador.Ingresos.Should().BeEmpty("quien autoriza no recibió ese dinero");
    }

    // ---- Estado de cuenta -----------------------------------------------------------------------------------

    private sealed record EscenarioEstado(EscenarioFacturacion E, int Vieja, int Reciente, int Contado);

    private static async Task<EscenarioEstado> ArmarEstadoAsync()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var vieja = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 10));      // 1,180.00
        var reciente = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 5));    // 590.00
        var contado = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.B, 1));    // 59.00
        await e.RetrofecharFacturaAsync(vieja, diasAtras: 40, plazoDias: 30);              // venció hace 10 días
        await CobrarAsync(e, vieja, 400m);
        await NotaDeUnaUnidadAsync(e, reciente);                                           // 118.00 aplicados a la deuda
        return new EscenarioEstado(e, vieja, reciente, contado);
    }

    [Fact]
    public async Task TC171_EstadoDeCuenta_ElBalanceFinalEsElSaldoPendienteRealDelCliente()
    {
        var s = await ArmarEstadoAsync();
        var e = s.E;

        var estado = await ServicioEstado(e).ObtenerAsync(e.Empresa.Id, Hoy().AddDays(-20), null);

        var saldoReal = (await e.Context.CuentasPorCobrar.AsNoTracking().Where(c => c.ClienteId == e.Empresa.Id).ToListAsync()).Sum(c => c.SaldoPendiente);
        saldoReal.Should().Be(780m + 472m);
        estado!.BalanceFinal.Should().Be(saldoReal);
        estado.BalanceInicial.Should().Be(1_180m, "al comenzar el período solo estaba la factura vieja");
        estado.Antiguedad.Total.Should().Be(saldoReal, "la antigüedad reparte exactamente lo que se adeuda");
        estado.Antiguedad.De1A30.Should().Be(780m);
        estado.Antiguedad.Corriente.Should().Be(472m);
        estado.SaldoAFavor.Should().Be(0m);
    }

    [Fact]
    public async Task TC172_EstadoDeCuenta_MovimientosCronologicosConSaldoCorrido()
    {
        var s = await ArmarEstadoAsync();
        var e = s.E;

        var estado = (await ServicioEstado(e).ObtenerAsync(e.Empresa.Id, Hoy().AddDays(-20), null))!;

        estado.Movimientos.Select(m => m.Fecha).Should().BeInAscendingOrder();
        var saldo = estado.BalanceInicial;
        foreach (var m in estado.Movimientos)
        {
            saldo += m.Cargo - m.Abono;
            m.Saldo.Should().Be(saldo, $"el saldo corrido después de {m.Documento}");
        }

        saldo.Should().Be(estado.BalanceFinal);
        estado.Movimientos.Select(m => m.Tipo).Should().Contain([
            TipoMovimientoCuenta.Factura, TipoMovimientoCuenta.Recibo, TipoMovimientoCuenta.NotaCredito, TipoMovimientoCuenta.PagoContado]);
        estado.Movimientos.Single(m => m.Tipo == TipoMovimientoCuenta.Recibo).Documento.Should().Be("REC-00000001");
        estado.Movimientos.Single(m => m.Tipo == TipoMovimientoCuenta.Recibo).Abono.Should().Be(400m);
        estado.Movimientos.Single(m => m.Tipo == TipoMovimientoCuenta.NotaCredito).Abono.Should().Be(118m);
        estado.TotalCargos.Should().Be(590m + 59m);
        estado.TotalAbonos.Should().Be(400m + 118m + 59m);
    }

    [Fact]
    public async Task TC173_EstadoDeCuenta_LosFiltrosDesdeYHastaCortanElPeriodoYLaAntiguedad()
    {
        var s = await ArmarEstadoAsync();
        var e = s.E;
        var hoy = Hoy();

        var pasado = (await ServicioEstado(e).ObtenerAsync(e.Empresa.Id, hoy.AddDays(-60), hoy.AddDays(-20)))!;

        pasado.BalanceInicial.Should().Be(0m);
        pasado.Movimientos.Should().ContainSingle().Which.Documento.Should().StartWith("F");
        pasado.BalanceFinal.Should().Be(1_180m, "a esa fecha no existían los cobros, la nota ni las facturas nuevas");
        pasado.Antiguedad.Corriente.Should().Be(1_180m, "la factura vieja vencía 10 días después de esa fecha");
        pasado.Desde.Should().Be(hoy.AddDays(-60));
        pasado.Hasta.Should().Be(hoy.AddDays(-20));

        var invertido = (await ServicioEstado(e).ObtenerAsync(e.Empresa.Id, hoy, hoy.AddDays(-60)))!;
        invertido.Desde.Should().Be(hoy.AddDays(-60), "si las fechas vienen invertidas se ordenan");
    }

    [Fact]
    public async Task TC174_EstadoDeCuenta_SaldoAFavorPorNotaSobreFacturaYaPagada_QuedaNegativoYSeInforma()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var contado = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1)); // 118.00
        await NotaTotalAsync(e, contado);

        var estado = (await ServicioEstado(e).ObtenerAsync(e.Empresa.Id, Hoy().AddDays(-1), null))!;

        estado.SaldoAFavor.Should().Be(118m);
        estado.BalanceFinal.Should().Be(-118m, "el cliente pagó y se le acreditó: la empresa le debe 118.00");
        estado.Antiguedad.Total.Should().Be(0m);
    }

    [Fact]
    public async Task TC175_EstadoDeCuenta_UnVendedorSoloVeLasFacturasQueEmitioElMismo()
    {
        var s = await ArmarEstadoAsync();
        var e = s.E;
        var otro = await e.OtroUsuarioAsync(RolesSistema.Vendedor);

        var delOtro = (await ServicioEstado(e, otro).ObtenerAsync(e.Empresa.Id, Hoy().AddDays(-20), null))!;

        delOtro.Movimientos.Should().BeEmpty();
        delOtro.BalanceFinal.Should().Be(0m);
        delOtro.Alcance.Should().NotBeNullOrWhiteSpace();
        (await ServicioEstado(e).ObtenerAsync(999_999, null, null)).Should().BeNull();
    }

    // ---- Antigüedad de saldos -------------------------------------------------------------------------------

    [Fact]
    public async Task TC176_Antiguedad_RepartePorTramoConPorcentajeYElTotalEsLaCarteraReal()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 200);
        var otroCliente = await e.ClienteAsync(TipoDocumento.RNC, "130000002", 100_000m, "Empresa Dos");
        var hoy = HoraDominicana.Hoy();
        var corriente = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));        // 118
        var d15 = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 2));              // 236
        var d45 = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 3));              // 354
        var d75 = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 4));              // 472
        var d120 = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 5));             // 590
        var litigio = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 6));          // 708
        var dos = await e.FacturarAsync(otroCliente, MetodoPago.Credito, (e.A, 7));            // 826, 20 días
        await e.VencerEnAsync(corriente, hoy.AddDays(5));
        await e.VencerEnAsync(d15, hoy.AddDays(-15));
        await e.VencerEnAsync(d45, hoy.AddDays(-45));
        await e.VencerEnAsync(d75, hoy.AddDays(-75));
        await e.VencerEnAsync(d120, hoy.AddDays(-120));
        await e.VencerEnAsync(litigio, hoy.AddDays(-20));
        await e.MarcarEnLitigioAsync(litigio);
        await e.VencerEnAsync(dos, hoy.AddDays(-20));

        var reporte = await ServicioReportes(e).AntiguedadSaldosAsync(new ReporteAntiguedadFiltro());

        var carteraReal = (await e.Context.CuentasPorCobrar.AsNoTracking().ToListAsync()).Sum(c => c.SaldoPendiente);
        carteraReal.Should().Be(118m + 236 + 354 + 472 + 590 + 708 + 826);
        var total = reporte.TotalGeneral!;
        total.Skip(1).Take(7).Cast<decimal>().Should().Equal(118m, 236m + 826m, 354m, 472m, 590m, 708m, carteraReal);
        total[8].Should().Be(1m);

        reporte.Grupos.Single().Filas.Should().HaveCount(2);
        var filas = reporte.Grupos.Single().Filas;
        filas.Sum(f => (decimal)f[8]!).Should().Be(1m, "los porcentajes de los clientes suman 100 %");
        foreach (var f in filas) ((decimal)f[8]!).Should().Be((decimal)f[7]! / carteraReal);
        filas.Select(f => (string)f[0]!).Should().BeEquivalentTo("Empresa Uno", "Empresa Dos");
        reporte.Filtros.Should().Contain(f => f.Etiqueta == "Fecha de corte" && f.Valor == hoy.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
        reporte.Resumen!.Single(r => r.Etiqueta == "Cartera total").Valor.Should().Be(carteraReal.ToString("N2"));
        reporte.Resumen!.Single(r => r.Etiqueta == "En litigio").Valor.Should().Be(708m.ToString("N2"));
    }

    [Fact]
    public async Task TC177_Antiguedad_LaFechaDeCorteReconstruyeElSaldoYLosTramosDeEseDia()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var hoy = HoraDominicana.Hoy();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 10));   // 1,180.00
        await e.RetrofecharFacturaAsync(facturaId, diasAtras: 100, plazoDias: 30);          // venció hace 70 días
        await CobrarAsync(e, facturaId, 480m);                                              // hoy: después del corte

        var hoyReporte = await ServicioReportes(e).AntiguedadSaldosAsync(new ReporteAntiguedadFiltro());
        var alCorte = await ServicioReportes(e).AntiguedadSaldosAsync(new ReporteAntiguedadFiltro { FechaCorte = DateOnly.FromDateTime(hoy.AddDays(-60)) });
        var antesDeEmitir = await ServicioReportes(e).AntiguedadSaldosAsync(new ReporteAntiguedadFiltro { FechaCorte = DateOnly.FromDateTime(hoy.AddDays(-120)) });

        hoyReporte.TotalGeneral![4].Should().Be(700m, "hoy lleva 70 días vencida (61-90) y ya se abonaron 480.00");
        alCorte.TotalGeneral![2].Should().Be(1_180m, "hace 60 días llevaba 10 días vencida (1-30) y el cobro no existía todavía");
        antesDeEmitir.TotalFilas.Should().Be(0, "ese día la factura no se había emitido");
    }

    // ---- Indicadores ----------------------------------------------------------------------------------------

    [Fact]
    public async Task TC178_Indicadores_FacturadoCobradoCxcDsoYLosCincoClientesConMasSaldoVencido()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 200);
        var hoy = HoraDominicana.Hoy();
        var facturasCredito = new List<int>();
        var clientes = new List<Cliente>();
        for (var i = 1; i <= 6; i++)
        {
            var cliente = await e.ClienteAsync(TipoDocumento.RNC, $"13000010{i}", 100_000m, $"Cliente moroso {i}");
            clientes.Add(cliente);
            facturasCredito.Add(await e.FacturarAsync(cliente, MetodoPago.Credito, (e.A, i))); // 118 × i
        }

        var alDia = await e.ClienteAsync(TipoDocumento.RNC, "130000199", 100_000m, "Cliente al día");
        var alDiaFactura = await e.FacturarAsync(alDia, MetodoPago.Credito, (e.A, 10));        // 1,180.00 sin vencer
        foreach (var f in facturasCredito) await e.VencerEnAsync(f, hoy.AddDays(-10));
        var contado = await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));         // 236.00
        await CobrarAsync(e, facturasCredito[5], 100m);                                         // el cliente 6 abona 100.00
        await NotaTotalAsync(e, contado);

        var i1 = await e.Facturacion.ObtenerIndicadoresAsync();

        var facturas = await e.Context.Facturas.AsNoTracking().ToListAsync();
        var notas = await e.Context.NotasCredito.AsNoTracking().ToListAsync();
        var cuentas = await e.Context.CuentasPorCobrar.AsNoTracking().Where(c => c.SaldoPendiente > 0).ToListAsync();
        i1.FacturadoMes.Should().Be(facturas.Sum(f => f.MontoTotal));
        i1.NotasCreditoMes.Should().Be(notas.Sum(n => n.Monto)).And.Be(236m);
        i1.FacturadoNetoMes.Should().Be(i1.FacturadoMes - 236m);
        i1.FacturasMes.Should().Be(facturas.Count);
        i1.CobradoMes.Should().Be(236m + 100m, "la venta de contado más el recibo de 100.00");
        i1.CxcAbierta.Should().Be(cuentas.Sum(c => c.SaldoPendiente)).And.Be(118m * 21 - 100m + 1_180m);
        i1.CxcVencida.Should().Be(118m * 21 - 100m);
        i1.PorcentajeVencido.Should().Be(i1.CxcVencida / i1.CxcAbierta);

        var ventasCredito = facturas.Where(f => f.MetodoPago == MetodoPago.Credito).Sum(f => f.MontoTotal);
        i1.Dso.Should().Be(decimal.Round(i1.CxcAbierta / ventasCredito * 90m, 1, MidpointRounding.AwayFromZero));
        i1.DiasVentanaDso.Should().Be(90);

        i1.Morosos.Should().HaveCount(5, "solo los cinco con mayor saldo vencido");
        i1.Morosos.Select(m => m.Cliente).Should().Equal("Cliente moroso 6", "Cliente moroso 5", "Cliente moroso 4", "Cliente moroso 3", "Cliente moroso 2");
        i1.Morosos.Select(m => m.SaldoVencido).Should().Equal(608m, 590m, 472m, 354m, 236m);
        i1.Morosos.Should().OnlyContain(m => m.DiasMaximoAtraso == 10 && m.Facturas == 1);
        i1.Morosos.Select(m => m.Cliente).Should().NotContain("Cliente al día");
        alDiaFactura.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task TC179_Indicadores_SinVentasACredito_ElDsoNoSeInventa()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));

        var indicadores = await e.Facturacion.ObtenerIndicadoresAsync();

        indicadores.Dso.Should().BeNull();
        indicadores.CxcAbierta.Should().Be(0m);
        indicadores.Morosos.Should().BeEmpty();
        indicadores.FacturadoMes.Should().Be(118m);
    }

    [Fact]
    public async Task TC180_Indicadores_UnVendedorSoloVeLosDeSusPropiasVentas()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor, stockA: 100);
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var otro = await e.OtroUsuarioAsync(RolesSistema.Vendedor);

        var ajeno = await ServiciosPrueba.Facturacion(e.Context, otro).ObtenerIndicadoresAsync();
        var propio = await e.Facturacion.ObtenerIndicadoresAsync();

        ajeno.FacturadoMes.Should().Be(0m);
        propio.FacturadoMes.Should().Be(118m);
    }

    // ---- Revisión adversarial -------------------------------------------------------------------------------

    [Fact]
    public async Task TC183_Antiguedad_UnCorteAnteriorALaAnulacion_ConservaLaDeudaDeEseDia_YCuadraConElEstadoDeCuenta()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var hoy = Hoy();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 10));   // 1,180.00
        await e.RetrofecharFacturaAsync(facturaId, diasAtras: 40, plazoDias: 30);           // vence hace 10 días
        await NotaTotalAsync(e, facturaId);                                                 // anulada hoy
        var corte = hoy.AddDays(-20);

        var alCorte = await ServicioReportes(e).AntiguedadSaldosAsync(new ReporteAntiguedadFiltro { FechaCorte = corte });
        var deHoy = await ServicioReportes(e).AntiguedadSaldosAsync(new ReporteAntiguedadFiltro());
        var estado = (await ServicioEstado(e).ObtenerAsync(e.Empresa.Id, hoy.AddDays(-60), corte))!;

        alCorte.TotalGeneral![1].Should().Be(1_180m, "hace 20 días la factura existía, no estaba anulada y faltaban 10 días para vencer");
        alCorte.TotalGeneral[7].Should().Be(estado.Antiguedad.Total, "los dos reportes reconstruyen la misma cartera al mismo corte");
        estado.Antiguedad.Corriente.Should().Be(1_180m);
        deHoy.TotalFilas.Should().Be(0, "hoy la nota de crédito ya canceló la deuda");
    }

    [Fact]
    public async Task TC184_CobroConUnaClaveYaUsadaEnOtraCuenta_SeRechazaSinCobrarNiRevelarElReciboAjeno()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 100);
        var primera = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 10));     // 1,180.00
        var segunda = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 5));      // 590.00
        var clave = Guid.NewGuid();
        var cobro = await CobrarAsync(e, primera, 400m, clave: clave);

        var r = await e.Facturacion.RegistrarPagoAsync(new PagoCuentaViewModel
        {
            CuentaId = await e.CuentaDeAsync(segunda),
            Monto = 100m,
            MetodoPago = MetodoPago.Efectivo,
            ClaveOperacion = clave
        });
        e.Context.ChangeTracker.Clear();

        r.Exito.Should().BeFalse("la segunda cuenta no se cobró: informar éxito haría creer al cajero que sí");
        r.PagoId.Should().BeNull();
        r.Mensaje.Should().NotContain(cobro.NumeroRecibo!);
        (await e.Context.Pagos.CountAsync()).Should().Be(1);
        (await e.Context.CuentasPorCobrar.AsNoTracking().Where(c => c.FacturaId == segunda).Select(c => c.SaldoPendiente).SingleAsync()).Should().Be(590m);
    }

    /// <summary>
    /// Doble clic sobre el cobro del saldo completo. Las dos solicitudes pasan la primera barrera (ninguna ve aún el
    /// cobro de la otra) y leen el mismo saldo; la primera confirma antes de que la segunda abra su transacción, así
    /// que el UPDATE condicionado de la segunda no afecta filas. El navegador muestra la respuesta de la segunda.
    /// El interceptor reproduce ese orden de forma determinista: al abrirse la transacción de la segunda solicitud,
    /// la primera se ejecuta completa sobre la misma base.
    /// </summary>
    [Fact]
    public async Task TC185_DobleClicSobreElSaldoCompleto_LaSolicitudQuePierdeLaCarrera_DevuelveElReciboEnVezDeUnError()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var facturaId = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));   // 118.00
        var cuentaId = await e.CuentaDeAsync(facturaId);
        var clave = Guid.NewGuid();
        PagoCuentaViewModel Formulario() => new() { CuentaId = cuentaId, Monto = 118m, MetodoPago = MetodoPago.Efectivo, ClaveOperacion = clave };

        ResultadoPago? primera = null;
        var carrera = new PrimeraSolicitudGanaLaCarrera(async () =>
        {
            primera = await ServiciosPrueba.Facturacion(e.Context, e.Actor).RegistrarPagoAsync(Formulario());
            e.Context.ChangeTracker.Clear();
        });
        var opciones = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(e.Context.Database.GetDbConnection())
            .AddInterceptors(carrera)
            .Options;
        await using var contextoSegunda = new SqliteTestDbContext(opciones);

        var segunda = await ServiciosPrueba.Facturacion(contextoSegunda, e.Actor).RegistrarPagoAsync(Formulario());

        primera!.Exito.Should().BeTrue(primera.Mensaje);
        segunda.Exito.Should().BeTrue("el cobro sí quedó registrado; un «el saldo cambió» haría que el cajero cobre otra vez");
        segunda.EsReintento.Should().BeTrue();
        segunda.PagoId.Should().Be(primera.PagoId);
        segunda.NumeroRecibo.Should().Be(primera.NumeroRecibo);
        (await e.Context.Pagos.CountAsync()).Should().Be(1);
        (await e.Context.CuentasPorCobrar.AsNoTracking().Where(c => c.Id == cuentaId).Select(c => c.SaldoPendiente).SingleAsync()).Should().Be(0m);
    }

    /// <summary>Ejecuta una acción una sola vez, justo antes de que el contexto abra su primera transacción.</summary>
    private sealed class PrimeraSolicitudGanaLaCarrera(Func<Task> accion) : Microsoft.EntityFrameworkCore.Diagnostics.DbTransactionInterceptor
    {
        private bool _ejecutada;

        public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbTransaction>> TransactionStartingAsync(
            System.Data.Common.DbConnection connection, Microsoft.EntityFrameworkCore.Diagnostics.TransactionStartingEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbTransaction> result, CancellationToken cancellationToken = default)
        {
            if (!_ejecutada)
            {
                _ejecutada = true;
                await accion();
            }

            return result;
        }
    }
}
