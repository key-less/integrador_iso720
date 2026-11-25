using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

    public ClientesApiController(IConsultaApiService consultas)
    {
        _consultas = consultas;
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
}
