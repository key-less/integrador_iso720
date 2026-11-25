using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;
using NovaTech.Web.Api.Contratos;

namespace NovaTech.Web.Api.Controllers;

/// <summary>Consulta de facturas electrónicas.</summary>
/// <remarks>
/// El alcance lo aplica <see cref="IFacturacionService"/>: un vendedor solo ve sus propias facturas. Una factura ajena
/// responde 404 (igual que una inexistente) para no confirmar que existe.
/// </remarks>
[Route("api/facturas")]
[Tags("Facturas")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.FacturacionVer)]
public sealed class FacturasApiController : ApiControllerBase
{
    private readonly IFacturacionService _facturacion;
    private readonly IConsultaApiService _consultas;
    private readonly IExportadorFactura _exportador;

    public FacturasApiController(IFacturacionService facturacion, IConsultaApiService consultas, IExportadorFactura exportador)
    {
        _facturacion = facturacion;
        _consultas = consultas;
        _exportador = exportador;
    }

    /// <summary>Obtiene una factura con sus líneas, comprobante electrónico, cobros y notas de crédito.</summary>
    /// <param name="id">Identificador de la factura (el <c>facturaId</c> que devuelve <c>POST /api/ventas</c>).</param>
    /// <response code="200">La factura.</response>
    /// <response code="404">No existe, o pertenece a otro vendedor.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType<FacturaApi>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemasApi.TipoContenido)]
    public async Task<ActionResult<FacturaApi>> Obtener(int id)
    {
        var factura = await _facturacion.ObtenerFacturaAsync(id);
        if (factura is null) return NoEncontrada(id);

        // El cliente se consulta solo después de comprobar que el usuario puede ver la factura.
        var clienteId = await _consultas.ObtenerClienteDeVentaAsync(factura.VentaId) ?? 0;
        return MapeosApi.AFactura(factura, clienteId);
    }

    /// <summary>Descarga la representación impresa de la factura (PDF tamaño carta con el código QR de la DGII).</summary>
    /// <param name="id">Identificador de la factura.</param>
    /// <response code="200">El PDF.</response>
    /// <response code="404">No existe, o pertenece a otro vendedor.</response>
    [HttpGet("{id:int}/pdf")]
    [Produces("application/pdf", "application/problem+json")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemasApi.TipoContenido)]
    public async Task<IActionResult> Pdf(int id)
    {
        var factura = await _facturacion.ObtenerFacturaAsync(id);
        if (factura is null) return NoEncontrada(id);

        return File(_exportador.ExportarPdf(factura.Documento), "application/pdf", $"{factura.NCF ?? factura.NumeroFactura}.pdf");
    }

    private ObjectResult NoEncontrada(int id) => NoEncontrado($"No existe la factura {id} o no tiene permiso para consultarla.");
}
