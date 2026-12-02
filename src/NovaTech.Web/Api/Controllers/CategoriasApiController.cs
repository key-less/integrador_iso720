using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;
using NovaTech.Web.Api.Contratos;

namespace NovaTech.Web.Api.Controllers;

/// <summary>Categorías del catálogo.</summary>
[Route("api/categorias")]
[Tags("Categorías")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.CategoriasVer)]
public sealed class CategoriasApiController : ApiControllerBase
{
    private readonly ICategoriaService _categorias;

    public CategoriasApiController(ICategoriaService categorias)
    {
        _categorias = categorias;
    }

    /// <summary>Lista las categorías activas, ordenadas por nombre.</summary>
    /// <remarks>Son las únicas que acepta <c>POST /api/productos</c>; la lista es corta y no se pagina.</remarks>
    /// <response code="200">Categorías activas.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CategoriaApi>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoriaApi>>> Listar()
    {
        var categorias = await _categorias.GetAllAsync(includeInactive: false);
        return categorias
            .OrderBy(c => c.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .Select(c => new CategoriaApi { Id = c.Id, Nombre = c.Nombre })
            .ToList();
    }
}
