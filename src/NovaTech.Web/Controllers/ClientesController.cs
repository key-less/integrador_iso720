using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;
using NovaTech.Web.Models;

namespace NovaTech.Web.Controllers;

[Authorize(Policy = Permisos.ClientesVer)]
public class ClientesController : Controller
{
    private readonly IClienteService _clienteService;

    public ClientesController(IClienteService clienteService)
    {
        _clienteService = clienteService;
    }

    public async Task<IActionResult> Index([FromQuery] ConsultaListado consulta)
    {
        var resultado = await _clienteService.ListarAsync(consulta);
        return View(new ListadoViewModel<ClienteListItemDto>(consulta, resultado));
    }

    [Authorize(Policy = Permisos.ClientesCrear)]
    public IActionResult Create()
    {
        return View(new ClienteCreateViewModel());
    }

    [Authorize(Policy = Permisos.ClientesCrear)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ClienteCreateViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _clienteService.CreateAsync(model);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = result.Message;
        return View(model);
    }

    [Authorize(Policy = Permisos.ClientesEditar)]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await _clienteService.GetByIdAsync(id);
        if (model == null) return NotFound();

        return View(model);
    }

    [Authorize(Policy = Permisos.ClientesEditar)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ClienteEditViewModel model)
    {
        if (id != model.Id) return BadRequest();

        if (!ModelState.IsValid)
            return View(model);

        var result = await _clienteService.UpdateAsync(id, model);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["Error"] = result.Message;

        if (result.Message == MensajesNegocio.ConflictoConcurrencia)
        {
            var actual = await _clienteService.GetByIdAsync(id);
            if (actual == null) return NotFound();

            ModelState.Clear();
            model = actual;
        }

        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var model = await _clienteService.GetByIdAsync(id);
        if (model == null) return NotFound();

        return View(model);
    }

    [Authorize(Policy = Permisos.ClientesDesactivar)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var result = await _clienteService.ToggleStatusAsync(id);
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
