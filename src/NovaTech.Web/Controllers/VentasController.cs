using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;

namespace NovaTech.Web.Controllers;

[Authorize(Policy = Permisos.VentasVerPropias)]
public class VentasController : Controller
{
    private readonly IVentaService _ventas;
    private readonly ICatalogoService _catalogo;

    public VentasController(IVentaService ventas, ICatalogoService catalogo)
    {
        _ventas = ventas;
        _catalogo = catalogo;
    }

    public async Task<IActionResult> Index(VentaFiltroViewModel filtro)
    {
        ViewBag.Clientes = await _catalogo.ClientesAsync();
        ViewBag.Vendedores = await _catalogo.VendedoresAsync();
        ViewBag.Filtro = filtro;
        return View(ModelState.IsValid ? await _ventas.ListarAsync(filtro) : new ResultadoPaginado<VentaListItemDto>());
    }

    public async Task<IActionResult> Details(int id)
    {
        var venta = await _ventas.ObtenerDetalleAsync(id);
        return venta is null ? NotFound() : View(venta);
    }

    [Authorize(Policy = Permisos.VentasCrear)]
    public async Task<IActionResult> Create()
    {
        ViewBag.Formulario = await _ventas.ObtenerFormularioAsync();
        return View(new VentaCreateViewModel());
    }

    [Authorize(Policy = Permisos.VentasCrear)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VentaCreateViewModel model)
    {
        if (ModelState.IsValid)
        {
            var resultado = await _ventas.RegistrarAsync(model);
            if (resultado.Exito)
            {
                TempData["Success"] = resultado.Mensaje;
                return RedirectToAction(nameof(Details), new { id = resultado.VentaId });
            }

            // Se muestra en esta misma respuesta (TempData solo aparecería en la siguiente solicitud).
            ModelState.AddModelError(string.Empty, resultado.Mensaje);
        }

        ViewBag.Formulario = await _ventas.ObtenerFormularioAsync();
        return View(model);
    }

    [Authorize(Policy = Permisos.VentasAnular)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Anular(int id, string? motivo)
    {
        var resultado = await _ventas.AnularAsync(id, motivo ?? string.Empty);
        TempData[resultado.Exito ? "Success" : "Error"] = resultado.Mensaje;

        return RedirectToAction(nameof(Details), new { id });
    }
}
