using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;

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

    public FacturacionController(IFacturacionService facturacion, IVentaService ventas, IEmisionService emision,
        INotaCreditoService notas, ICatalogoService catalogo, IExportadorFactura exportador)
    {
        _facturacion = facturacion;
        _ventas = ventas;
        _emision = emision;
        _notas = notas;
        _catalogo = catalogo;
        _exportador = exportador;
    }

    // ---- Facturas emitidas --------------------------------------------------------------------------------

    public async Task<IActionResult> Index(FacturaFiltroViewModel filtro)
    {
        ViewBag.Clientes = await _catalogo.ClientesAsync();
        ViewBag.Filtro = filtro;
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

    [Authorize(Policy = Permisos.FacturacionEmitir)]
    [HttpPost]
    public async Task<IActionResult> Emitir(int id)
    {
        var r = await _emision.EmitirAsync(id);
        if (r.Exito)
        {
            TempData["Success"] = r.Mensaje;
            return RedirectToAction(nameof(Details), new { id = r.FacturaId });
        }

        // Nada se emitió: la prefactura sigue intacta y se puede corregir.
        TempData["Error"] = r.Mensaje;
        return RedirectToAction(nameof(VistaPrevia), new { id });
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
    public async Task<IActionResult> NotaCredito(int id)
    {
        var formulario = await _notas.ObtenerFormularioAsync(id);
        if (formulario is null) return NotFound();

        ViewBag.Formulario = formulario;
        return View(new NotaCreditoViewModel { FacturaId = id });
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
        }

        return RedirectToAction(nameof(CuentasPorCobrar));
    }
}
