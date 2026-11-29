using Microsoft.AspNetCore.Mvc;
using NovaTech.Domain.Constants;
using NovaTech.Web.Security;

namespace NovaTech.Web.Controllers;

public class StagingController : Controller
{
    [HttpGet("Proximamente/{modulo}")]
    public IActionResult ComingSoon(string modulo) => modulo.ToLowerInvariant() switch
    {
        "historial-creditos" when User.TienePermiso(Permisos.ClientesVer) && User.TienePermiso(Permisos.FacturacionVer)
            => RedirectToAction(nameof(FacturacionController.EstadoCuenta), "Facturacion"),
        "parametros-sistema" when User.IsInRole(RolesSistema.Administrador)
            => RedirectToAction(nameof(ParametrosSistemaController.Index), "ParametrosSistema"),
        "historial-creditos" or "parametros-sistema" => Forbid(),
        _ => NotFound()
    };
}
