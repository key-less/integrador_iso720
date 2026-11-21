using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace NovaTech.Web.Api.Controllers;

/// <summary>
/// Base de los controladores de la API REST. Concentra lo que comparten todos:
/// <list type="bullet">
/// <item><b>Solo Bearer</b>: el esquema se declara explícitamente. Sin esto, la FallbackPolicy usaría la cookie del MVC,
/// un cliente sin token recibiría un 302 al login y, peor, una cookie robada por CSRF serviría para llamar la API.</item>
/// <item><b>Sin antiforgery</b>: el filtro global <c>AutoValidateAntiforgeryToken</c> protege a los formularios que viajan
/// con cookie. La API no acepta cookie (solo el encabezado <c>Authorization</c>, que un sitio ajeno no puede poner),
/// así que no hay CSRF posible y exigir el token antiforgery solo rompería a los clientes legítimos.</item>
/// <item><b>CORS</b>: solo la política <c>Spa</c> (orígenes configurados).</item>
/// </list>
/// </summary>
[ApiController]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[IgnoreAntiforgeryToken]
[EnableCors(ConfiguracionApi.PoliticaCors)]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Error en <c>application/problem+json</c>, con el mismo formato que los que genera el resto de la API.</summary>
    protected ObjectResult Problema(int status, string detalle, string? codigo = null) =>
        new(ProblemasApi.Crear(HttpContext, status, detalle, codigo))
        {
            StatusCode = status,
            ContentTypes = { ProblemasApi.TipoContenido }
        };

    protected ObjectResult NoEncontrado(string detalle) => Problema(StatusCodes.Status404NotFound, detalle);
}
