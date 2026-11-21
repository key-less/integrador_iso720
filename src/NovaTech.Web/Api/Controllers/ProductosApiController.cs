using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;
using NovaTech.Web.Api.Contratos;

namespace NovaTech.Web.Api.Controllers;

/// <summary>Catálogo de productos.</summary>
[Route("api/productos")]
[Tags("Productos")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.ProductosVer)]
public sealed class ProductosApiController : ApiControllerBase
{
    private readonly IConsultaApiService _consultas;

    public ProductosApiController(IConsultaApiService consultas)
    {
        _consultas = consultas;
    }

    /// <summary>Lista los productos activos, con búsqueda y paginación.</summary>
    /// <param name="q">Busca en el nombre y la descripción; un SKU exacto también coincide.</param>
    /// <param name="categoriaId">Filtra por categoría.</param>
    /// <param name="soloConStock">Si es verdadero, solo los productos con existencia mayor a cero.</param>
    /// <param name="pagina">Página (empieza en 1).</param>
    /// <param name="tamanoPagina">Registros por página (1 a 50; por defecto 10).</param>
    /// <response code="200">Página de productos.</response>
    /// <response code="400">Algún parámetro está fuera de rango.</response>
    [HttpGet]
    [ProducesResponseType<PaginaApi<ProductoApi>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    public async Task<ActionResult<PaginaApi<ProductoApi>>> Listar(
        [FromQuery, StringLength(ConsultaListado.LongitudBusquedaMaxima, ErrorMessage = "La búsqueda no puede exceder los 100 caracteres.")] string? q,
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La categoría debe ser un identificador válido.")] int? categoriaId,
        [FromQuery] bool soloConStock = false,
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La página debe ser mayor que cero.")] int pagina = 1,
        [FromQuery, Range(1, ConsultaListado.TamanoPaginaMaximo, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")] int tamanoPagina = ConsultaListado.TamanoPaginaPorDefecto)
    {
        var resultado = await _consultas.ListarProductosAsync(new ConsultaProductosApi
        {
            Busqueda = q,
            CategoriaId = categoriaId,
            SoloConStock = soloConStock,
            Pagina = pagina,
            TamanoPagina = tamanoPagina
        });
        return MapeosApi.APagina(resultado, MapeosApi.AProducto);
    }

    /// <summary>Obtiene un producto por su identificador (incluye los descontinuados).</summary>
    /// <param name="id">Identificador del producto.</param>
    /// <response code="200">El producto.</response>
    /// <response code="404">No existe un producto con ese identificador.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ProductoApi>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemasApi.TipoContenido)]
    public async Task<ActionResult<ProductoApi>> Obtener(int id) =>
        await _consultas.ObtenerProductoAsync(id) is { } producto
            ? MapeosApi.AProducto(producto)
            : NoEncontrado($"No existe el producto {id}.");
}
