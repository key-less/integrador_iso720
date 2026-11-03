using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;

namespace NovaTech.Web.Controllers;

[Authorize(Policy = Permisos.FacturacionVer)]
public class FacturacionController : Controller
{
    private readonly IFacturacionService _facturacion;
    private readonly ICatalogoService _catalogo;

    public FacturacionController(IFacturacionService facturacion, ICatalogoService catalogo)
    {
        _facturacion = facturacion;
        _catalogo = catalogo;
    }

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

    [Authorize(Policy = Permisos.FacturacionCobrar)]
    public async Task<IActionResult> CuentasPorCobrar(CuentaPorCobrarFiltroViewModel filtro)
    {
        ViewBag.Clientes = await _catalogo.ClientesAsync();
        ViewBag.Filtro = filtro;
        return View(await _facturacion.ListarCuentasPorCobrarAsync(filtro));
    }

    [Authorize(Policy = Permisos.FacturacionCobrar)]
    [HttpPost]
    [ValidateAntiForgeryToken]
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
