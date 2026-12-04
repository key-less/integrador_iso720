using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;
using NovaTech.Web.Api.Contratos;
using NovaTech.Web.Security;

namespace NovaTech.Web.Api.Controllers;

/// <summary>Catálogo de productos.</summary>
[Route("api/productos")]
[Tags("Productos")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.ProductosVer)]
public sealed class ProductosApiController : ApiControllerBase
{
    private readonly IConsultaApiService _consultas;
    private readonly IProductoService _productos;
    private readonly ILogger<ProductosApiController> _logger;

    private bool VeExistencias => User.TienePermiso(Permisos.InventarioVer);

    public ProductosApiController(IConsultaApiService consultas, IProductoService productos, ILogger<ProductosApiController> logger)
    {
        _consultas = consultas;
        _productos = productos;
        _logger = logger;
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
        return MapeosApi.APagina(resultado, p => MapeosApi.AProducto(p, VeExistencias));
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
            ? MapeosApi.AProducto(producto, VeExistencias)
            : NoEncontrado($"No existe el producto {id}.");

    /// <summary>Registra un producto nuevo en el catálogo.</summary>
    /// <remarks>
    /// Pasa por las mismas reglas que el formulario de productos: SKU único (aunque el otro producto esté descontinuado),
    /// categoría activa y precio no menor que el costo. El producto nace con existencia 0; el stock se carga con una
    /// entrada de inventario. Lo pueden usar el Administrador y el Supervisor.
    ///
    ///     POST /api/productos
    ///     {
    ///       "categoriaId": 3,
    ///       "sku": "RAM-DDR5-32",
    ///       "nombre": "Memoria RAM DDR5 32 GB",
    ///       "descripcion": "Kit 2x16 GB 5600 MHz",
    ///       "precio": 8500,
    ///       "costo": 6200,
    ///       "stockMinimo": 5
    ///     }
    /// </remarks>
    /// <response code="201">Producto creado. <c>Location</c> apunta a <c>/api/productos/{id}</c>.</response>
    /// <response code="400">Faltan campos o están fuera de rango.</response>
    /// <response code="403">El usuario no tiene el permiso <c>Productos.Crear</c>.</response>
    /// <response code="409">Ya existe un producto con ese SKU (<c>codigo = Duplicado</c>).</response>
    /// <response code="422">Regla de negocio incumplida: <c>CategoriaNoDisponible</c> o <c>PrecioMenorQueCosto</c>.</response>
    [HttpPost]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.ProductosCrear)]
    [Consumes("application/json")]
    [ProducesResponseType<ProductoApi>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, ProblemasApi.TipoContenido)]
    public async Task<IActionResult> Crear([FromBody] SolicitudProducto solicitud)
    {
        ResultadoCreacion resultado;
        try
        {
            resultado = await _productos.CrearAsync(MapeosApi.AProducto(solicitud));
        }
        catch (DbUpdateException ex)
        {
            // Dos altas simultáneas con el mismo SKU: el índice único detiene la segunda.
            _logger.LogWarning(ex, "Alta de producto rechazada por la base de datos.");
            return Problema(StatusCodes.Status409Conflict, MensajeAltaSimultanea, MotivoRechazoCreacion.Duplicado.ToString());
        }

        if (!resultado.Exito || resultado.Id is not { } id)
        {
            return Problema(MapeoErroresApi.CodigoHttp(resultado.Motivo), resultado.Mensaje, resultado.Motivo.ToString());
        }

        var producto = await _consultas.ObtenerProductoAsync(id);
        return Created($"{ProblemasApi.PrefijoRuta}/productos/{id}", MapeosApi.AProducto(producto!, VeExistencias));
    }

    public const string MensajeAltaSimultanea =
        "Otro producto con el mismo SKU se registró al mismo tiempo. Consulte el catálogo antes de reintentar.";
}
