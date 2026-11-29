using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.Services;
using NovaTech.Web.Security;

namespace NovaTech.Web.Controllers;

[Authorize(Policy = PoliticasAutorizacion.AdminOnly)]
public sealed class ParametrosSistemaController(ParametrosSistemaService parametros) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await parametros.ConsultarAsync(cancellationToken));
}
