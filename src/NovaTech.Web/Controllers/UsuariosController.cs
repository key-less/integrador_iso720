using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;
using NovaTech.Web.Models;
using NovaTech.Web.Security;

namespace NovaTech.Web.Controllers;

[Authorize(Policy = Permisos.UsuariosGestionar)]
public class UsuariosController : Controller
{
    private readonly IUsuarioService _usuarioService;
    private readonly IRolService _rolService;

    public UsuariosController(IUsuarioService usuarioService, IRolService rolService)
    {
        _usuarioService = usuarioService;
        _rolService = rolService;
    }

    public async Task<IActionResult> Index([FromQuery] ConsultaListado consulta)
    {
        var resultado = await _usuarioService.ListarAsync(consulta);
        return View(new ListadoViewModel<UsuarioListItemDto>(consulta, resultado));
    }

    public async Task<IActionResult> Details(int id)
    {
        var detalle = await _usuarioService.GetDetalleAsync(id);
        if (detalle == null) return NotFound();

        return View(detalle);
    }

    public async Task<IActionResult> Create()
    {
        var model = new UsuarioCreateViewModel();
        await PopulateRolesDropdown(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UsuarioCreateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateRolesDropdown(model);
            return View(model);
        }

        var result = await _usuarioService.CreateAsync(model);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = result.Message;
        await PopulateRolesDropdown(model);
        return View(model);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var model = await _usuarioService.GetByIdAsync(id);
        if (model == null) return NotFound();

        await PopulateRolesDropdown(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, UsuarioEditViewModel model)
    {
        if (id != model.Id) return BadRequest();

        if (!ModelState.IsValid)
        {
            await PopulateRolesDropdown(model);
            return View(model);
        }

        var result = await _usuarioService.UpdateAsync(id, model);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = result.Message;

        if (result.Message == MensajesNegocio.ConflictoConcurrencia)
        {
            var actual = await _usuarioService.GetByIdAsync(id);
            if (actual == null) return NotFound();

            ModelState.Clear();
            model = actual;
        }

        await PopulateRolesDropdown(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var result = await _usuarioService.ToggleStatusAsync(id);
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

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Desbloquear(int id)
    {
        var result = await _usuarioService.DesbloquearAsync(id);
        TempData[result.Success ? "Success" : "Error"] = result.Message;

        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> RestablecerPassword(int id)
    {
        var detalle = await _usuarioService.GetDetalleAsync(id);
        if (detalle == null) return NotFound();

        return View(new RestablecerPasswordViewModel { Id = id, NombreUsuario = detalle.NombreCompleto });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestablecerPassword(RestablecerPasswordViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await _usuarioService.RestablecerPasswordAsync(model.Id, model.PasswordNueva);
            if (result.Success)
            {
                TempData["Success"] = result.Message;
                return RedirectToAction(nameof(Details), new { id = model.Id });
            }

            ModelState.AddModelError(string.Empty, result.Message);
        }

        var detalle = await _usuarioService.GetDetalleAsync(model.Id);
        if (detalle == null) return NotFound();

        return View(new RestablecerPasswordViewModel { Id = model.Id, NombreUsuario = detalle.NombreCompleto });
    }

    private async Task PopulateRolesDropdown(UsuarioCreateViewModel model)
    {
        model.Roles = await RolesAsync(model.RolId);
    }

    private async Task PopulateRolesDropdown(UsuarioEditViewModel model)
    {
        model.Roles = await RolesAsync(model.RolId);
    }

    private async Task<SelectList> RolesAsync(int rolSeleccionado)
    {
        var roles = await _rolService.GetActivosAsync();
        return new SelectList(roles, nameof(RolOpcionDto.Id), nameof(RolOpcionDto.Nombre), rolSeleccionado);
    }
}
