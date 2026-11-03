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
}
