using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;
using NovaTech.Web.Models;

namespace NovaTech.Web.Controllers;

[Authorize(Policy = Permisos.CategoriasVer)]
public class CategoriasController : Controller
{
    private readonly ICategoriaService _categoriaService;

    public CategoriasController(ICategoriaService categoriaService)
    {
        _categoriaService = categoriaService;
    }

    public async Task<IActionResult> Index([FromQuery] ConsultaListado consulta)
    {
        var resultado = await _categoriaService.ListarAsync(consulta);
        return View(new ListadoViewModel<CategoriaListItemDto>(consulta, resultado));
    }

    public async Task<IActionResult> Details(int id)
    {
        var detalle = await _categoriaService.GetDetalleAsync(id);
        if (detalle == null) return NotFound();

        return View(detalle);
    }

    [Authorize(Policy = Permisos.CategoriasGestionar)]
    public IActionResult Create()
    {
        return View(new CategoriaCreateViewModel());
    }

    [Authorize(Policy = Permisos.CategoriasGestionar)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoriaCreateViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _categoriaService.CreateAsync(model);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = result.Message;
        return View(model);
    }

    [Authorize(Policy = Permisos.CategoriasGestionar)]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await _categoriaService.GetByIdAsync(id);
        if (model == null) return NotFound();

        return View(model);
    }

    [Authorize(Policy = Permisos.CategoriasGestionar)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CategoriaEditViewModel model)
    {
        if (id != model.Id) return BadRequest();

        if (!ModelState.IsValid)
            return View(model);

        var result = await _categoriaService.UpdateAsync(id, model);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = result.Message;

        if (result.Message == MensajesNegocio.ConflictoConcurrencia)
        {
            var actual = await _categoriaService.GetByIdAsync(id);
            if (actual == null) return NotFound();

            ModelState.Clear();
            model = actual;
        }

        return View(model);
    }

    [Authorize(Policy = Permisos.CategoriasGestionar)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var result = await _categoriaService.ToggleStatusAsync(id);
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
}
