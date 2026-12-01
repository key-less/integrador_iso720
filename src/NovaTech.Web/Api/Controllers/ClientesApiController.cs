using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;
using NovaTech.Web.Api.Contratos;

namespace NovaTech.Web.Api.Controllers;

/// <summary>Clientes y su situación de crédito.</summary>
[Route("api/clientes")]
[Tags("Clientes")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.ClientesVer)]
public sealed class ClientesApiController : ApiControllerBase
{
    private readonly IConsultaApiService _consultas;
    private readonly IClienteService _clientes;
    private readonly ILogger<ClientesApiController> _logger;

    public ClientesApiController(IConsultaApiService consultas, IClienteService clientes, ILogger<ClientesApiController> logger)
    {
        _consultas = consultas;
        _clientes = clientes;
        _logger = logger;
    }

    /// <summary>Lista los clientes activos con su crédito disponible.</summary>
    /// <param name="q">Busca en el documento, el nombre, la razón social y el email.</param>
    /// <param name="pagina">Página (empieza en 1).</param>
    /// <param name="tamanoPagina">Registros por página (1 a 50; por defecto 10).</param>
    /// <response code="200">Página de clientes.</response>
    /// <response code="400">Algún parámetro está fuera de rango.</response>
    [HttpGet]
    [ProducesResponseType<PaginaApi<ClienteApi>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    public async Task<ActionResult<PaginaApi<ClienteApi>>> Listar(
        [FromQuery, StringLength(ConsultaListado.LongitudBusquedaMaxima, ErrorMessage = "La búsqueda no puede exceder los 100 caracteres.")] string? q,
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La página debe ser mayor que cero.")] int pagina = 1,
        [FromQuery, Range(1, ConsultaListado.TamanoPaginaMaximo, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")] int tamanoPagina = ConsultaListado.TamanoPaginaPorDefecto)
    {
        var resultado = await _consultas.ListarClientesAsync(q, pagina, tamanoPagina);
        return MapeosApi.APagina(resultado, MapeosApi.ACliente);
    }

    /// <summary>Obtiene un cliente con su saldo pendiente, crédito disponible y si tiene cuentas vencidas.</summary>
    /// <param name="id">Identificador del cliente.</param>
    /// <response code="200">El cliente.</response>
    /// <response code="404">No existe un cliente con ese identificador.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ClienteApi>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemasApi.TipoContenido)]
    public async Task<ActionResult<ClienteApi>> Obtener(int id) =>
        await _consultas.ObtenerClienteAsync(id) is { } cliente
            ? MapeosApi.ACliente(cliente)
            : NoEncontrado($"No existe el cliente {id}.");

    /// <summary>Registra un cliente nuevo.</summary>
    /// <remarks>
    /// Pasa por las mismas reglas que el formulario de clientes: el documento se valida según su tipo (RNC de 9 dígitos,
    /// cédula de 11 con dígito verificador) y ni el documento ni el email pueden estar registrados, aunque sea en un
    /// cliente inactivo. Lo pueden usar el Administrador, el Supervisor y el Vendedor.
    ///
    ///     POST /api/clientes
    ///     {
    ///       "tipoDocumento": "RNC",
    ///       "numeroDocumento": "131246753",
    ///       "nombre": "Distribuidora Caribe",
    ///       "razonSocial": "Distribuidora Caribe, SRL",
    ///       "email": "compras@caribe.com.do",
    ///       "telefono": "809-555-0110",
    ///       "direccion": "Av. Winston Churchill 1099, Santo Domingo",
    ///       "limiteCredito": 250000
    ///     }
    /// </remarks>
    /// <response code="201">Cliente creado. <c>Location</c> apunta a <c>/api/clientes/{id}</c>.</response>
    /// <response code="400">Faltan campos o tienen un formato inválido (documento, email, teléfono, límite negativo).</response>
    /// <response code="403">El usuario no tiene el permiso <c>Clientes.Crear</c>.</response>
    /// <response code="409">Ya existe un cliente con ese documento o email (<c>codigo = Duplicado</c>).</response>
    [HttpPost]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.ClientesCrear)]
    [Consumes("application/json")]
    [ProducesResponseType<ClienteApi>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemasApi.TipoContenido)]
    public async Task<IActionResult> Crear([FromBody] SolicitudCliente solicitud)
    {
        ResultadoCreacion resultado;
        try
        {
            resultado = await _clientes.CrearAsync(MapeosApi.ACliente(solicitud));
        }
        catch (DbUpdateException ex)
        {
            // Dos altas simultáneas con el mismo documento o email: el índice único detiene la segunda.
            _logger.LogWarning(ex, "Alta de cliente rechazada por la base de datos.");
            return Problema(StatusCodes.Status409Conflict, MensajeAltaSimultanea, MotivoRechazoCreacion.Duplicado.ToString());
        }

        if (!resultado.Exito || resultado.Id is not { } id)
        {
            return Problema(MapeoErroresApi.CodigoHttp(resultado.Motivo), resultado.Mensaje, resultado.Motivo.ToString());
        }

        var cliente = await _consultas.ObtenerClienteAsync(id);
        return Created($"{ProblemasApi.PrefijoRuta}/clientes/{id}", MapeosApi.ACliente(cliente!));
    }

    public const string MensajeAltaSimultanea =
        "Otro cliente con el mismo documento o email se registró al mismo tiempo. Consulte el listado antes de reintentar.";
}
