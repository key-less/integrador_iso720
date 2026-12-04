using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Enums;
using NovaTech.Web.Security;

namespace NovaTech.Web.Controllers;

/// <summary>
/// Todo el ciclo de un documento de venta: prefactura (borrador), emisión como factura electrónica,
/// nota de crédito y cobro. Cada acción declara el permiso que exige; el alcance por usuario
/// (ver solo lo propio) lo aplican los servicios dentro de la consulta.
/// </summary>
[Authorize(Policy = Permisos.FacturacionVer)]
public class FacturacionController : Controller
{
    private const string AccionPrevisualizar = "previsualizar";

    private readonly IFacturacionService _facturacion;
    private readonly IVentaService _ventas;
    private readonly IEmisionService _emision;
    private readonly INotaCreditoService _notas;
    private readonly ICatalogoService _catalogo;
    private readonly IExportadorFactura _exportador;
    private readonly IExportadorReportes _exportadorReportes;
    private readonly IEstadoCuentaService _estadoCuenta;
    private readonly ICuadreCajaService _cuadre;
    private readonly ICierreCajaService _cierres;

    public FacturacionController(IFacturacionService facturacion, IVentaService ventas, IEmisionService emision,
        INotaCreditoService notas, ICatalogoService catalogo, IExportadorFactura exportador,
        IExportadorReportes exportadorReportes, IEstadoCuentaService estadoCuenta, ICuadreCajaService cuadre,
        ICierreCajaService cierres)
    {
        _facturacion = facturacion;
        _ventas = ventas;
        _emision = emision;
        _notas = notas;
        _catalogo = catalogo;
        _exportador = exportador;
        _exportadorReportes = exportadorReportes;
        _estadoCuenta = estadoCuenta;
        _cuadre = cuadre;
        _cierres = cierres;
    }

    // ---- Facturas emitidas --------------------------------------------------------------------------------

    public async Task<IActionResult> Index(FacturaFiltroViewModel filtro)
    {
        ViewBag.Clientes = await _catalogo.ClientesAsync();
        ViewBag.Filtro = filtro;
        ViewBag.Indicadores = await _facturacion.ObtenerIndicadoresAsync();
        return View(ModelState.IsValid ? await _facturacion.ListarFacturasAsync(filtro) : new ResultadoPaginado<FacturaListItemDto>());
    }

    public async Task<IActionResult> Details(int id)
    {
        var factura = await _facturacion.ObtenerFacturaAsync(id);
        return factura is null ? NotFound() : View(factura);
    }

    public async Task<IActionResult> Pdf(int id)
    {
        var factura = await _facturacion.ObtenerFacturaAsync(id);
        return factura is null
            ? NotFound()
            : File(_exportador.ExportarPdf(factura.Documento), "application/pdf", $"{factura.NCF ?? factura.NumeroFactura}.pdf");
    }

    [Authorize(Policy = Permisos.FacturacionEmitir)]
    public async Task<IActionResult> Xml(int id)
    {
        var xml = await _facturacion.ObtenerXmlAsync(id);
        return xml is null ? NotFound() : File(Encoding.UTF8.GetBytes(xml.Contenido), "application/xml", xml.Nombre);
    }

    [Authorize(Policy = Permisos.FacturacionEmitir)]
    [HttpPost]
    public async Task<IActionResult> Reenviar(int id)
    {
        var r = await _emision.ReenviarAsync(id);
        TempData[r.Exito ? "Success" : "Error"] = r.Mensaje;
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Policy = Permisos.FacturacionNotaCredito)]
    [HttpPost]
    public async Task<IActionResult> Reemitir(int id)
    {
        var r = await _emision.ReemitirAsync(id);
        TempData[r.Exito ? "Success" : "Error"] = r.Mensaje;
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---- Prefactura ---------------------------------------------------------------------------------------

    [Authorize(Policy = Permisos.VentasVerPropias)]
    public async Task<IActionResult> Prefacturas(VentaFiltroViewModel filtro)
    {
        ViewBag.Clientes = await _catalogo.ClientesAsync();
        ViewBag.Filtro = filtro;
        return View(ModelState.IsValid ? await _ventas.ListarPrefacturasAsync(filtro) : new ResultadoPaginado<VentaListItemDto>());
    }

    [Authorize(Policy = Permisos.VentasCrear)]
    public async Task<IActionResult> Nueva()
    {
        return await VistaEditorAsync(new VentaCreateViewModel(), prefacturaId: null);
    }

    [Authorize(Policy = Permisos.VentasCrear)]
    [HttpPost]
    public async Task<IActionResult> Nueva(VentaCreateViewModel model, string? accion)
    {
        if (ModelState.IsValid)
        {
            var r = await _ventas.GuardarPrefacturaAsync(model);
            if (r.Exito) return DespuesDeGuardar(r, accion);

            // Se muestra en esta misma respuesta (TempData solo aparecería en la siguiente solicitud).
            ModelState.AddModelError(string.Empty, r.Mensaje);
        }

        return await VistaEditorAsync(model, prefacturaId: null);
    }

    [Authorize(Policy = Permisos.VentasCrear)]
    public async Task<IActionResult> Editar(int id)
    {
        var model = await _ventas.ObtenerPrefacturaParaEdicionAsync(id);
        return model is null ? NotFound() : await VistaEditorAsync(model, id);
    }

    [Authorize(Policy = Permisos.VentasCrear)]
    [HttpPost]
    public async Task<IActionResult> Editar(int id, VentaCreateViewModel model, string? accion)
    {
        if (ModelState.IsValid)
        {
            var r = await _ventas.ActualizarPrefacturaAsync(id, model);
            if (r.Exito) return DespuesDeGuardar(r, accion);

            ModelState.AddModelError(string.Empty, r.Mensaje);
        }

        return await VistaEditorAsync(model, id);
    }

    private IActionResult DespuesDeGuardar(ResultadoVenta r, string? accion)
    {
        TempData["Success"] = r.Mensaje;
        return accion == AccionPrevisualizar
            ? RedirectToAction(nameof(VistaPrevia), new { id = r.VentaId })
            : RedirectToAction(nameof(Prefacturas));
    }

    private async Task<IActionResult> VistaEditorAsync(VentaCreateViewModel model, int? prefacturaId)
    {
        ViewBag.Formulario = await _ventas.ObtenerFormularioAsync();
        ViewBag.PrefacturaId = prefacturaId;
        return View("Nueva", model);
    }

    [Authorize(Policy = Permisos.VentasVerPropias)]
    public async Task<IActionResult> VistaPrevia(int id)
    {
        var previa = await _ventas.ObtenerVistaPreviaAsync(id);
        return previa is null ? NotFound() : View(previa);
    }

    [Authorize(Policy = Permisos.VentasVerPropias)]
    public async Task<IActionResult> PrefacturaPdf(int id)
    {
        var previa = await _ventas.ObtenerVistaPreviaAsync(id);
        return previa is null
            ? NotFound()
            : File(_exportador.ExportarPdf(previa.Documento), "application/pdf", $"{previa.Documento.NumeroInterno}.pdf");
    }

    /// <summary>Autorizar la venta: descuenta el inventario y emite la factura electrónica. Nunca la autoriza quien la vendió.</summary>
    [Authorize(Policy = Permisos.VentasAutorizar)]
    [HttpPost]
    public async Task<IActionResult> Emitir(int id, decimal? totalConfirmado)
    {
        var r = await _emision.EmitirAsync(id, totalConfirmado);
        if (r.Exito)
        {
            TempData["Success"] = r.Mensaje;
            return RedirectToAction(nameof(Details), new { id = r.FacturaId });
        }

        // Nada se emitió: la prefactura sigue intacta y se puede corregir.
        TempData["Error"] = r.Mensaje;
        return RedirectToAction(nameof(VistaPrevia), new { id });
    }

    [Authorize(Policy = Permisos.VentasAutorizar)]
    [HttpPost]
    public async Task<IActionResult> Rechazar(int id, string? motivo)
    {
        var r = await _ventas.RechazarAsync(id, motivo ?? string.Empty);
        TempData[r.Exito ? "Success" : "Error"] = r.Mensaje;
        return r.Exito || r.Motivo != MotivoRechazoVenta.Validacion
            ? RedirectToAction(nameof(Prefacturas))
            : RedirectToAction(nameof(VistaPrevia), new { id });
    }

    [Authorize(Policy = Permisos.VentasCrear)]
    [HttpPost]
    public async Task<IActionResult> Eliminar(int id)
    {
        var r = await _ventas.EliminarPrefacturaAsync(id);
        TempData[r.Exito ? "Success" : "Error"] = r.Mensaje;
        return RedirectToAction(nameof(Prefacturas));
    }

    // ---- Notas de crédito ---------------------------------------------------------------------------------

    public async Task<IActionResult> NotasCredito(int pagina = 1)
    {
        return View(await _notas.ListarAsync(pagina));
    }

    public async Task<IActionResult> NotaCreditoDetalle(int id)
    {
        var nota = await _notas.ObtenerAsync(id);
        return nota is null ? NotFound() : View(nota);
    }

    public async Task<IActionResult> NotaCreditoPdf(int id)
    {
        var nota = await _notas.ObtenerAsync(id);
        return nota is null
            ? NotFound()
            : File(_exportador.ExportarPdf(nota.Documento), "application/pdf", $"{nota.Documento.ENcf ?? nota.Documento.NumeroInterno}.pdf");
    }

    [Authorize(Policy = Permisos.FacturacionEmitir)]
    public async Task<IActionResult> NotaCreditoXml(int id)
    {
        var nota = await _notas.ObtenerAsync(id);
        var xml = nota is null ? null : await _notas.ObtenerXmlAsync(id);
        return xml is null ? NotFound() : File(Encoding.UTF8.GetBytes(xml), "application/xml", $"{nota!.Documento.ENcf}.xml");
    }

    [Authorize(Policy = Permisos.FacturacionNotaCredito)]
    [HttpGet]
    public async Task<IActionResult> NotaCredito(int id, bool esTotal = true)
    {
        if (!ModelState.IsValid) return BadRequest();
        var formulario = await _notas.ObtenerFormularioAsync(id);
        if (formulario is null) return NotFound();

        ViewBag.Formulario = formulario;
        return View(new NotaCreditoViewModel { FacturaId = id, EsTotal = esTotal });
    }

    [Authorize(Policy = Permisos.FacturacionNotaCredito)]
    [HttpPost]
    public async Task<IActionResult> NotaCredito(NotaCreditoViewModel model)
    {
        if (ModelState.IsValid)
        {
            var r = await _notas.EmitirAsync(model);
            if (r.Exito)
            {
                TempData["Success"] = r.Mensaje;
                return RedirectToAction(nameof(NotaCreditoDetalle), new { id = r.NotaId });
            }

            ModelState.AddModelError(string.Empty, r.Mensaje);
        }

        var formulario = await _notas.ObtenerFormularioAsync(model.FacturaId);
        if (formulario is null) return NotFound();

        ViewBag.Formulario = formulario;
        return View(model);
    }

    [Authorize(Policy = Permisos.FacturacionNotaCredito)]
    [HttpPost]
    public async Task<IActionResult> ReemitirNotaCredito(int id)
    {
        var r = await _notas.ReemitirAsync(id);
        TempData[r.Exito ? "Success" : "Error"] = r.Mensaje;
        return RedirectToAction(nameof(NotaCreditoDetalle), new { id });
    }

    // ---- Cuentas por cobrar -------------------------------------------------------------------------------

    [Authorize(Policy = Permisos.FacturacionCobrar)]
    public async Task<IActionResult> CuentasPorCobrar(CuentaPorCobrarFiltroViewModel filtro)
    {
        ViewBag.Clientes = await _catalogo.ClientesAsync();
        ViewBag.Filtro = filtro;
        return View(await _facturacion.ListarCuentasPorCobrarAsync(filtro));
    }

    [Authorize(Policy = Permisos.FacturacionCobrar)]
    [HttpPost]
    public async Task<IActionResult> RegistrarPago(PagoCuentaViewModel pago)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage ?? "Pago inválido.";
        }
        else
        {
            var r = await _facturacion.RegistrarPagoAsync(pago);
            TempData[r.Exito ? "Success" : "Error"] = r.Mensaje;
            if (r.Exito && r.PagoId is { } pagoId) TempData["ReciboPagoId"] = pagoId;
        }

        return RedirectToAction(nameof(CuentasPorCobrar));
    }

    /// <summary>Recibo de ingreso en PDF. El alcance lo aplica el servicio: un vendedor solo ve los cobros de sus ventas.</summary>
    public async Task<IActionResult> Recibo(int id)
    {
        var recibo = await _facturacion.ObtenerReciboAsync(id);
        return recibo is null
            ? NotFound()
            : File(_exportador.ExportarReciboPdf(recibo), "application/pdf", $"{recibo.NumeroRecibo}.pdf");
    }

    // ---- Estado de cuenta ---------------------------------------------------------------------------------

    /// <summary>
    /// Estado de cuenta del cliente con saldo corrido y antigüedad. Se exporta con el mismo modelo tabular que
    /// el resto de los reportes, para que la pantalla, el PDF y el Excel digan exactamente lo mismo.
    /// </summary>
    /// <remarks>
    /// La ruta del contrato es <c>/Facturacion/EstadoCuenta/{clienteId}</c>. La ruta convencional solo conoce
    /// <c>{id}</c>, así que sin esta plantilla el enlace del contrato mostraba el selector vacío.
    /// </remarks>
    [Authorize(Policy = Permisos.ClientesVer)]
    [HttpGet("Facturacion/EstadoCuenta/{clienteId:int?}")]
    public async Task<IActionResult> EstadoCuenta(int? clienteId, DateOnly? desde, DateOnly? hasta, FormatoExportacion? formato)
    {
        ViewBag.Clientes = await _catalogo.ClientesAsync();
        ViewBag.ClienteId = clienteId;
        ViewBag.Desde = desde;
        ViewBag.Hasta = hasta;

        if (clienteId is not { } id) return View(null);

        var estado = await _estadoCuenta.ObtenerAsync(id, desde, hasta);
        if (estado is null) return NotFound();
        if (formato is null) return View(estado);

        if (!User.TienePermiso(Permisos.ReportesExportar)) return Forbid();

        var reporte = EstadoCuentaService.ComoReporte(estado);
        return formato switch
        {
            FormatoExportacion.Pdf => File(_exportadorReportes.ExportarPdf(reporte), "application/pdf",
                FormatoReporte.NombreArchivo(reporte.Titulo, reporte.GeneradoEnUtc, "pdf")),
            FormatoExportacion.Excel => File(_exportadorReportes.ExportarExcel(reporte),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                FormatoReporte.NombreArchivo(reporte.Titulo, reporte.GeneradoEnUtc, "xlsx")),
            _ => BadRequest()
        };
    }

    // ---- Cuadre de caja -----------------------------------------------------------------------------------

    /// <summary>Cobros del día por método de pago y por cajero, con las notas de crédito y el neto en caja.</summary>
    [Authorize(Policy = Permisos.CajaCuadrar)]
    public async Task<IActionResult> CuadreCaja(DateOnly? fecha, int? usuarioId, FormatoExportacion? formato)
    {
        var cuadre = await _cuadre.ObtenerAsync(fecha, usuarioId);
        if (formato is null)
        {
            ViewBag.Cierre = cuadre.UsuarioId is { } cajeroId ? await _cierres.DelDiaAsync(cuadre.Fecha, cajeroId) : null;
            ViewBag.Declaracion = new CierreCajaViewModel { Fecha = cuadre.Fecha };
            return View(cuadre);
        }
        if (formato != FormatoExportacion.Pdf) return BadRequest();
        if (!User.TienePermiso(Permisos.ReportesExportar)) return Forbid();

        var reporte = CuadreCajaService.ComoReporte(cuadre);
        return File(_exportadorReportes.ExportarPdf(reporte), "application/pdf",
            FormatoReporte.NombreArchivo(reporte.Titulo, reporte.GeneradoEnUtc, "pdf"));
    }

    /// <summary>El cajero envía lo que contó; queda pendiente hasta que otra persona lo apruebe.</summary>
    [Authorize(Policy = Permisos.CajaCuadrar)]
    [HttpPost]
    public async Task<IActionResult> EnviarCuadre(CierreCajaViewModel model)
    {
        var r = ModelState.IsValid
            ? await _cierres.EnviarAsync(model)
            : new ResultadoCierreCaja(false, string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
        TempData[r.Exito ? "Success" : "Error"] = r.Mensaje;
        return RedirectToAction(nameof(CuadreCaja), new { fecha = model.Fecha.ToString("yyyy-MM-dd"), usuarioId = SesionUsuario.ObtenerId(User) });
    }

    /// <summary>Cuadres enviados. Quien aprueba ve los de todos (por defecto, los pendientes); el resto, los suyos.</summary>
    [Authorize(Policy = Permisos.CajaCuadrar)]
    public async Task<IActionResult> CierresCaja(EstadoCierreCaja? estado, bool todos = false)
    {
        var apruebaCuadres = User.TienePermiso(Permisos.CajaAprobarCuadre);
        var filtro = estado ?? (apruebaCuadres && !todos ? EstadoCierreCaja.Pendiente : null);
        ViewBag.Estado = filtro;
        return View(await _cierres.ListarAsync(filtro));
    }

    [Authorize(Policy = Permisos.CajaCuadrar)]
    public async Task<IActionResult> CierreCaja(int id) =>
        await _cierres.ObtenerAsync(id) is { } cierre ? View(cierre) : NotFound();

    [Authorize(Policy = Permisos.CajaAprobarCuadre)]
    [HttpPost]
    public async Task<IActionResult> AprobarCuadre(int id)
    {
        var r = await _cierres.AprobarAsync(id);
        TempData[r.Exito ? "Success" : "Error"] = r.Mensaje;
        return RedirectToAction(nameof(CierreCaja), new { id });
    }

    [Authorize(Policy = Permisos.CajaAprobarCuadre)]
    [HttpPost]
    public async Task<IActionResult> RechazarCuadre(int id, string? motivo)
    {
        var r = await _cierres.RechazarAsync(id, motivo);
        TempData[r.Exito ? "Success" : "Error"] = r.Mensaje;
        return RedirectToAction(nameof(CierreCaja), new { id });
    }
}
