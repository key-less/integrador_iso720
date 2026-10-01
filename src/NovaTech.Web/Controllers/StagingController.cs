using Microsoft.AspNetCore.Mvc;
using NovaTech.Domain.Constants;
using NovaTech.Web.Navegacion;

namespace NovaTech.Web.Controllers;

public class StagingController : Controller
{
    [HttpGet("Proximamente/{modulo}")]
    public IActionResult ComingSoon(string modulo)
    {
        var encontrado = ModulosProximamente.Buscar(modulo);
        if (encontrado is null) return NotFound();
        if (encontrado.SoloAdministrador && !User.IsInRole(RolesSistema.Administrador)) return Forbid();

        return View(encontrado);
    }
}
