using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Constants;
using NovaTech.Web.Api.Contratos;

namespace NovaTech.Web.Api.Controllers;

/// <summary>Registro de ventas con emisión inmediata de la factura electrónica.</summary>
[Route("api/ventas")]
[Tags("Ventas")]
// Dos atributos = las dos políticas deben cumplirse: vender y emitir la factura en la misma operación.
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.VentasCrear)]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.FacturacionEmitir)]
public sealed class VentasApiController : ApiControllerBase
{
    public const string MensajeClaveAjena =
        "La clave de operación ya se usó en otra operación que usted no puede consultar. Genere una clave nueva para esta venta.";

    private readonly IEmisionService _emision;
    private readonly IFacturacionService _facturacion;
    private readonly ILogger<VentasApiController> _logger;

    public VentasApiController(IEmisionService emision, IFacturacionService facturacion, ILogger<VentasApiController> logger)
    {
        _emision = emision;
        _facturacion = facturacion;
        _logger = logger;
    }

    /// <summary>Registra una venta y emite su factura electrónica (e-CF) en una sola transacción.</summary>
    /// <remarks>
    /// Pasa por las mismas reglas de negocio que la pantalla de ventas: precios del catálogo, descuento máximo según el rol,
    /// existencia, límite de crédito y cuentas vencidas, y numeración fiscal (e-NCF). Si algo falla no queda nada registrado.
    ///
    /// **Idempotencia**: si la solicitud se repite con la misma <c>claveOperacion</c> (un reintento después de un corte de red,
    /// por ejemplo), no se crea otra factura: se responde **200** con la venta original y <c>esReintento = true</c>.
    ///
    ///     POST /api/ventas
    ///     {
    ///       "claveOperacion": "3f2b8c4e-9a1d-4e7b-b1c2-5d6e7f809a1b",
    ///       "clienteId": 7,
    ///       "metodoPago": "Credito",
    ///       "diasCredito": 30,
    ///       "lineas": [ { "productoId": 12, "cantidad": 2, "descuentoPorcentaje": 0 } ]
    ///     }
    /// </remarks>
    /// <response code="201">Venta registrada y facturada. <c>Location</c> apunta a <c>/api/facturas/{facturaId}</c>.</response>
    /// <response code="200">Reintento: la venta ya existía con esa <c>claveOperacion</c> y no se duplicó.</response>
    /// <response code="400">La solicitud tiene errores de validación (campos faltantes, cantidades fuera de rango, productos repetidos).</response>
    /// <response code="409">Conflicto de concurrencia (<c>codigo = Concurrencia</c>), o la clave ya la usó otra operación.</response>
    /// <response code="422">Regla de negocio incumplida. <c>codigo</c> indica cuál: <c>StockInsuficiente</c>, <c>CreditoNoPermitido</c>,
    /// <c>DescuentoNoPermitido</c>, <c>ClienteNoDisponible</c> o <c>ProductoNoDisponible</c>.</response>
    /// <response code="500">No se pudo firmar el comprobante (<c>codigo = ErrorEmision</c>).</response>
    /// <response code="503">El rango de e-NCF autorizado está agotado o vencido (<c>codigo = SecuenciaAgotada</c>).</response>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<RespuestaVenta>(StatusCodes.Status201Created)]
    [ProducesResponseType<RespuestaVenta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, ProblemasApi.TipoContenido)]
    public async Task<IActionResult> Crear([FromBody] SolicitudVenta solicitud)
    {
        ResultadoVenta resultado;
        try
        {
            resultado = await _emision.EmitirDirectoAsync(MapeosApi.AVenta(solicitud));
        }
        catch (DbUpdateConcurrencyException)
        {
            // Otra transacción cambió el inventario o la cuenta al mismo tiempo; el servicio ya revirtió todo.
            return Rechazo(new ResultadoVenta(false, "Otra operación modificó los mismos datos al mismo tiempo. Repita la solicitud con la misma clave de operación.",
                Motivo: MotivoRechazoVenta.Concurrencia));
        }

        if (!resultado.Exito) return Rechazo(resultado);

        // La factura se lee con el alcance del usuario (FacturasVisibles). Si no la ve, la clave pertenecía a la venta de otra
        // persona: se responde 409 sin revelar ningún dato de esa venta.
        var factura = resultado.FacturaId is { } facturaId ? await _facturacion.ObtenerFacturaAsync(facturaId) : null;
        if (factura is null)
        {
            _logger.LogWarning("Clave de operación {Clave} reutilizada sobre una venta que el usuario no puede consultar.", solicitud.ClaveOperacion);
            return Problema(StatusCodes.Status409Conflict, MensajeClaveAjena, MotivoRechazoVenta.Concurrencia.ToString());
        }

        var respuesta = new RespuestaVenta
        {
            VentaId = resultado.VentaId ?? factura.VentaId,
            NumeroVenta = resultado.NumeroVenta ?? factura.NumeroVenta,
            FacturaId = factura.Id,
            NumeroFactura = factura.NumeroFactura,
            Encf = factura.NCF,
            Total = factura.MontoTotal,
            EstadoDgii = factura.Comprobante?.Estado,
            EsReintento = resultado.EsReintento,
            Mensaje = resultado.Mensaje
        };

        return resultado.EsReintento
            ? Ok(respuesta)
            : Created($"{ProblemasApi.PrefijoRuta}/facturas/{factura.Id}", respuesta);
    }

    private ObjectResult Rechazo(ResultadoVenta resultado)
    {
        var status = MapeoErroresApi.CodigoHttp(resultado.Motivo);
        _logger.LogInformation("Venta rechazada por la API: {Motivo} ({Status}).", resultado.Motivo, status);
        return Problema(status, resultado.Mensaje, resultado.Motivo.ToString());
    }
}
