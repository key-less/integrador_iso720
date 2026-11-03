using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Domain.Constants;

namespace NovaTech.Web.Controllers;

/// <summary>Consulta de la matriz de roles y permisos vigente (solo lectura: la matriz vive en código y se versiona).</summary>
[Authorize(Policy = Permisos.RolesVer)]
public class PermisosController : Controller
{
    public IActionResult Index() => View();
}
