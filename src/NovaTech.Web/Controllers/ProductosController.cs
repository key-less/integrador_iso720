using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;

namespace NovaTech.Web.Controllers;

[Authorize(Policy = Permisos.ProductosVer)]
public class ProductosController : Controller
{
    private readonly IProductoService _productoService;
    private readonly ICategoriaService _categoriaService;

    public ProductosController(IProductoService productoService, ICategoriaService categoriaService)
    {
        _productoService = productoService;
        _categoriaService = categoriaService;
    }

    public async Task<IActionResult> Index(ProductoFilterViewModel filtro)
    {
        var result = await _productoService.BuscarAsync(filtro);
        var categorias = await _categoriaService.GetAllAsync(includeInactive: false);
        result.Categorias = new SelectList(categorias, "Id", "Nombre", filtro.CategoriaId);

        return View(result);
    }

    [Authorize(Policy = Permisos.ProductosCrear)]
    public async Task<IActionResult> Create()
    {
        var model = new ProductoCreateViewModel();
        await PopulateCategoriasDropdown(model);
        return View(model);
    }

    [Authorize(Policy = Permisos.ProductosCrear)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductoCreateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateCategoriasDropdown(model);
            return View(model);
        }

        var result = await _productoService.CreateAsync(model);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = result.Message;
        await PopulateCategoriasDropdown(model);
        return View(model);
    }

    [Authorize(Policy = Permisos.ProductosEditar)]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await _productoService.GetByIdAsync(id);
        if (model == null) return NotFound();

        await PopulateCategoriasDropdown(model);
        return View(model);
    }

    [Authorize(Policy = Permisos.ProductosEditar)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProductoEditViewModel model)
    {
        if (id != model.Id) return BadRequest();

        if (!ModelState.IsValid)
        {
            await PopulateCategoriasDropdown(model);
            return View(model);
        }

        var result = await _productoService.UpdateAsync(id, model);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = result.Message;

        if (result.Message == MensajesNegocio.ConflictoConcurrencia)
        {
            var actual = await _productoService.GetByIdAsync(id);
            if (actual == null) return NotFound();

            ModelState.Clear();
            model = actual;
        }

        await PopulateCategoriasDropdown(model);
        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var model = await _productoService.GetByIdAsync(id);
        if (model == null) return NotFound();

        return View(model);
    }

    [Authorize(Policy = Permisos.ProductosDesactivar)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var result = await _productoService.ToggleStatusAsync(id);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = result.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateCategoriasDropdown(ProductoCreateViewModel model)
    {
        var categorias = await _categoriaService.GetAllAsync(includeInactive: false);
        model.Categorias = new SelectList(categorias, "Id", "Nombre", model.CategoriaId);
    }
}
