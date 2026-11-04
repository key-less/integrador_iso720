using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;

namespace NovaTech.Web.Controllers;

[Authorize(Policy = Permisos.InventarioVer)]
public class InventarioController : Controller
{
    private readonly IInventarioService _inventario;
    private readonly ICatalogoService _catalogo;

    public InventarioController(IInventarioService inventario, ICatalogoService catalogo)
    {
        _inventario = inventario;
        _catalogo = catalogo;
    }

    public async Task<IActionResult> Index(InventarioFiltroViewModel filtro)
    {
        ViewBag.Categorias = await _catalogo.CategoriasAsync();
        ViewBag.Filtro = filtro;
        return View(await _inventario.ListarAsync(filtro));
    }

    [Authorize(Policy = Permisos.InventarioGestionar)]
    public async Task<IActionResult> Movimientos(int pagina = 1) => View(await _inventario.ListarMovimientosAsync(pagina));

    [Authorize(Policy = Permisos.InventarioGestionar)]
    public async Task<IActionResult> Movimiento(int id)
    {
        var producto = await _inventario.ObtenerPorProductoAsync(id);
        if (producto is null) return NotFound();

        ViewBag.Producto = producto;
        return View(new MovimientoInventarioViewModel { ProductoId = id });
    }

    [Authorize(Policy = Permisos.InventarioGestionar)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Movimiento(MovimientoInventarioViewModel model)
    {
        if (ModelState.IsValid)
        {
            var resultado = await _inventario.RegistrarMovimientoAsync(model);
            if (resultado.Exito)
            {
                TempData["Success"] = resultado.Mensaje;
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(string.Empty, resultado.Mensaje);
        }

        var producto = await _inventario.ObtenerPorProductoAsync(model.ProductoId);
        if (producto is null) return NotFound();

        ViewBag.Producto = producto;
        return View(model);
    }
}
