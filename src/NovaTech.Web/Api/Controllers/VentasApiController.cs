using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Enums;
using NovaTech.Web.Api.Contratos;

namespace NovaTech.Web.Api.Controllers;

/// <summary>
/// Ventas con autorización de cuatro ojos: quien vende envía la venta y queda pendiente; otra persona con
/// <c>Ventas.Autorizar</c> la autoriza (se descuenta el inventario y se emite la factura electrónica) o la rechaza.
/// </summary>
[Route("api/ventas")]
[Tags("Ventas")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.VentasVerPropias)]
public sealed class VentasApiController : ApiControllerBase
{
    private readonly IVentaService _ventas;
    private readonly IEmisionService _emision;
    private readonly IFacturacionService _facturacion;
    private readonly IUsuarioActual _usuario;
    private readonly ILogger<VentasApiController> _logger;

    public VentasApiController(IVentaService ventas, IEmisionService emision, IFacturacionService facturacion, IUsuarioActual usuario,
        ILogger<VentasApiController> logger)
    {
        _ventas = ventas;
        _emision = emision;
        _facturacion = facturacion;
        _usuario = usuario;
        _logger = logger;
    }

    /// <summary>Envía una venta. Queda pendiente de autorización: todavía no descuenta inventario ni emite factura.</summary>
    /// <remarks>
    /// Pasa por las mismas reglas que la pantalla de ventas: precios del catálogo, descuento máximo según el rol, cliente y
    /// productos activos. Si algún producto no tiene existencia suficiente se rechaza de entrada, sin revelar cuántas
    /// unidades hay. El crédito y la existencia se vuelven a verificar, con los datos de ese momento, al autorizarla.
    ///
    /// **Idempotencia**: si la solicitud se repite con la misma <c>claveOperacion</c>, no se crea otra venta: se responde
    /// **200** con la venta original y <c>esReintento = true</c>, sin importar si ya fue autorizada o rechazada.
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
    /// <response code="202">Venta enviada y pendiente de autorización. <c>Location</c> apunta a <c>/api/ventas/{ventaId}</c>.</response>
    /// <response code="200">Reintento: la venta ya existía con esa <c>claveOperacion</c> y no se duplicó.</response>
    /// <response code="400">La solicitud tiene errores de validación (campos faltantes, cantidades fuera de rango, productos repetidos).</response>
    /// <response code="409">La clave ya la usó otra operación (<c>codigo = Concurrencia</c>).</response>
    /// <response code="422">Regla de negocio incumplida: <c>StockInsuficiente</c>, <c>DescuentoNoPermitido</c>,
    /// <c>ClienteNoDisponible</c> o <c>ProductoNoDisponible</c>.</response>
    [HttpPost]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.VentasCrear)]
    [Consumes("application/json")]
    [ProducesResponseType<RespuestaSolicitudVenta>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<RespuestaSolicitudVenta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, ProblemasApi.TipoContenido)]
    public async Task<IActionResult> Crear([FromBody] SolicitudVenta solicitud)
    {
        var resultado = await _ventas.SolicitarAsync(MapeosApi.AVenta(solicitud));
        if (!resultado.Exito) return Rechazo(resultado);

        // El servicio solo devuelve éxito con una venta propia, que el usuario siempre puede consultar.
        var venta = (await _ventas.ObtenerDetalleAsync(resultado.VentaId!.Value))!;

        var respuesta = new RespuestaSolicitudVenta
        {
            VentaId = venta.Id,
            NumeroVenta = venta.NumeroVenta,
            Estado = venta.EstadoVenta,
            Total = venta.TotalGeneral,
            EsReintento = resultado.EsReintento,
            Mensaje = resultado.Mensaje
        };

        return resultado.EsReintento
            ? Ok(respuesta)
            : Accepted($"{ProblemasApi.PrefijoRuta}/ventas/{venta.Id}", respuesta);
    }

    /// <summary>
    /// Lista las ventas visibles para el usuario: las propias, o todas si tiene <c>Ventas.VerTodas</c>. Con
    /// <c>estado=Pendiente</c> es la bandeja de autorización.
    /// </summary>
    /// <param name="estado"><c>Pendiente</c>, <c>Facturada</c>, <c>Rechazada</c> o <c>Anulada</c>. Sin valor, todas.</param>
    /// <param name="pagina">Página (empieza en 1).</param>
    /// <param name="tamanoPagina">Registros por página (1 a 50; por defecto 10).</param>
    /// <response code="200">Página de ventas, de la más reciente a la más antigua.</response>
    /// <response code="400">Algún parámetro está fuera de rango.</response>
    [HttpGet]
    [ProducesResponseType<PaginaApi<VentaResumenApi>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    public async Task<ActionResult<PaginaApi<VentaResumenApi>>> Listar(
        [FromQuery] EstadoVenta? estado,
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La página debe ser mayor que cero.")] int pagina = 1,
        [FromQuery, Range(1, ConsultaListado.TamanoPaginaMaximo, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")] int tamanoPagina = ConsultaListado.TamanoPaginaPorDefecto)
    {
        if (estado is { } valor && !Enum.IsDefined(valor))
        {
            ModelState.AddModelError(nameof(estado), "El estado debe ser Pendiente, Facturada, Rechazada o Anulada.");
            return ValidationProblem(ModelState);
        }

        var resultado = await _ventas.ListarAsync(new VentaFiltroViewModel { Estado = estado, Pagina = pagina, TamanoPagina = tamanoPagina });
        return MapeosApi.APagina(resultado, MapeosApi.AVentaResumen);
    }

    /// <summary>Obtiene una venta con sus líneas, su estado de autorización y si el usuario puede autorizarla o rechazarla.</summary>
    /// <param name="id">Identificador de la venta.</param>
    /// <response code="200">La venta.</response>
    /// <response code="404">No existe o pertenece a otro vendedor.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType<VentaApi>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemasApi.TipoContenido)]
    public async Task<ActionResult<VentaApi>> Obtener(int id) =>
        await _ventas.ObtenerDetalleAsync(id) is { } venta
            ? AVenta(venta)
            : NoEncontrado($"No existe la venta {id}.");

    /// <summary>Autoriza una venta pendiente: descuenta el inventario y emite la factura electrónica (e-CF) en una sola transacción.</summary>
    /// <remarks>
    /// Nadie autoriza su propia venta, aunque tenga el permiso. La existencia y el crédito se validan con los datos de este
    /// momento; si algo falla no se descuenta nada y la venta sigue pendiente.
    /// </remarks>
    /// <param name="id">Identificador de la venta pendiente.</param>
    /// <param name="solicitud">Opcional: el total que vio quien autoriza.</param>
    /// <response code="200">Venta autorizada y facturada.</response>
    /// <response code="400">El total cambió desde que se revisó (<c>codigo = Validacion</c>).</response>
    /// <response code="403">No tiene el permiso, o la venta es suya (<c>codigo = AutorizacionNoPermitida</c>).</response>
    /// <response code="404">No existe la venta.</response>
    /// <response code="409">La venta ya no está pendiente: otra persona la autorizó o la rechazó (<c>codigo = Concurrencia</c>).</response>
    /// <response code="422">Regla de negocio incumplida: <c>StockInsuficiente</c>, <c>CreditoNoPermitido</c>, <c>DescuentoNoPermitido</c>,
    /// <c>ClienteNoDisponible</c> o <c>ProductoNoDisponible</c>.</response>
    /// <response code="500">No se pudo firmar el comprobante (<c>codigo = ErrorEmision</c>).</response>
    /// <response code="503">El rango de e-NCF autorizado está agotado o vencido (<c>codigo = SecuenciaAgotada</c>).</response>
    [HttpPost("{id:int}/autorizar")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.VentasAutorizar)]
    [ProducesResponseType<RespuestaVenta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, ProblemasApi.TipoContenido)]
    public async Task<IActionResult> Autorizar(int id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] SolicitudAutorizacion? solicitud)
    {
        if (await _ventas.ObtenerDetalleAsync(id) is null) return NoEncontrado($"No existe la venta {id}.");

        ResultadoVenta resultado;
        try
        {
            resultado = await _emision.EmitirAsync(id, solicitud?.TotalConfirmado);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Otra transacción cambió el inventario o la cuenta al mismo tiempo; el servicio ya revirtió todo.
            return Rechazo(new ResultadoVenta(false, "Otra operación modificó los mismos datos al mismo tiempo. Intente autorizar de nuevo.",
                Motivo: MotivoRechazoVenta.Concurrencia));
        }

        if (!resultado.Exito) return Rechazo(resultado);

        var factura = (await _facturacion.ObtenerFacturaAsync(resultado.FacturaId!.Value))!;
        return Ok(new RespuestaVenta
        {
            VentaId = factura.VentaId,
            NumeroVenta = factura.NumeroVenta,
            FacturaId = factura.Id,
            NumeroFactura = factura.NumeroFactura,
            Encf = factura.NCF,
            Total = factura.MontoTotal,
            EstadoDgii = factura.Comprobante?.Estado,
            Mensaje = resultado.Mensaje
        });
    }

    /// <summary>Rechaza una venta pendiente con un motivo que verá quien la hizo. El inventario no se toca.</summary>
    /// <param name="id">Identificador de la venta pendiente.</param>
    /// <param name="solicitud">Motivo del rechazo (5 a 500 caracteres).</param>
    /// <response code="200">Venta rechazada.</response>
    /// <response code="400">Falta el motivo o es muy corto.</response>
    /// <response code="403">Su rol no puede rechazar ventas.</response>
    /// <response code="404">No existe la venta.</response>
    /// <response code="409">La venta ya no está pendiente (<c>codigo = Concurrencia</c>).</response>
    [HttpPost("{id:int}/rechazar")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = Permisos.VentasAutorizar)]
    [Consumes("application/json")]
    [ProducesResponseType<VentaApi>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemasApi.TipoContenido)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemasApi.TipoContenido)]
    public async Task<IActionResult> Rechazar(int id, [FromBody] SolicitudRechazo solicitud)
    {
        if (await _ventas.ObtenerDetalleAsync(id) is null) return NoEncontrado($"No existe la venta {id}.");

        var resultado = await _ventas.RechazarAsync(id, solicitud.Motivo!);
        if (!resultado.Exito) return Rechazo(resultado);

        return Ok(AVenta((await _ventas.ObtenerDetalleAsync(id))!));
    }

    private VentaApi AVenta(VentaDetalleDto venta)
    {
        var pendiente = venta.EstadoVenta == EstadoVenta.Pendiente;
        return MapeosApi.AVenta(venta,
            puedeAutorizar: pendiente && PoliticaAutorizacion.ImpedimentoParaAutorizar(_usuario, venta.VendedorId) is null,
            puedeRechazar: pendiente && PoliticaAutorizacion.PuedeRevisar(_usuario));
    }

    private ObjectResult Rechazo(ResultadoVenta resultado)
    {
        var status = MapeoErroresApi.CodigoHttp(resultado.Motivo);
        _logger.LogInformation("Operación de venta rechazada por la API: {Motivo} ({Status}).", resultado.Motivo, status);
        return Problema(status, resultado.Mensaje, resultado.Motivo.ToString());
    }
}
