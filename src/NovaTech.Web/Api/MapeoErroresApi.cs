using NovaTech.Application.DTOs;

namespace NovaTech.Web.Api;

/// <summary>
/// Única traducción de un rechazo de negocio (<see cref="MotivoRechazoVenta"/>) a un código HTTP. Si el equipo decide
/// otro criterio, se cambia aquí y nada más: los controladores no deciden códigos por su cuenta.
/// </summary>
public static class MapeoErroresApi
{
    // DECISIÓN DEL EQUIPO: criterio propuesto, pendiente de revisión.
    //  - 400: la solicitud está mal armada (lo normal es que la validación del modelo la detenga antes).
    //  - 409: el estado del recurso cambió mientras se procesaba (doble emisión, concurrencia optimista).
    //  - 422: la solicitud está bien formada pero viola una regla de negocio (stock, crédito, descuento,
    //         cliente o producto inexistente o inactivo). El cliente puede corregir y reintentar.
    //  - 503: el rango de e-NCF autorizado por la DGII está agotado o vencido. No es culpa de quien llama
    //         y se resuelve del lado de la empresa (solicitar un rango nuevo); reintentar más tarde tiene sentido.
    //  - 500: no se pudo firmar el comprobante (certificado ausente o inválido): falla de configuración del servidor.
    public static int CodigoHttp(MotivoRechazoVenta motivo) => motivo switch
    {
        MotivoRechazoVenta.Validacion => StatusCodes.Status400BadRequest,
        MotivoRechazoVenta.ClienteNoDisponible => StatusCodes.Status422UnprocessableEntity,
        MotivoRechazoVenta.ProductoNoDisponible => StatusCodes.Status422UnprocessableEntity,
        MotivoRechazoVenta.StockInsuficiente => StatusCodes.Status422UnprocessableEntity,
        MotivoRechazoVenta.CreditoNoPermitido => StatusCodes.Status422UnprocessableEntity,
        MotivoRechazoVenta.DescuentoNoPermitido => StatusCodes.Status422UnprocessableEntity,
        MotivoRechazoVenta.Concurrencia => StatusCodes.Status409Conflict,
        // Tiene el permiso de autorizar pero la venta es suya (cuatro ojos), o el servicio detectó que le falta el permiso.
        MotivoRechazoVenta.AutorizacionNoPermitida => StatusCodes.Status403Forbidden,
        MotivoRechazoVenta.SecuenciaAgotada => StatusCodes.Status503ServiceUnavailable,
        MotivoRechazoVenta.ErrorEmision => StatusCodes.Status500InternalServerError,
        // Un rechazo sin motivo es un descuido del servicio: se trata como regla de negocio para no responder 200.
        _ => StatusCodes.Status422UnprocessableEntity
    };

    /// <summary>Alta de clientes y productos: 400 datos mal formados, 409 ya existe, 422 regla de negocio.</summary>
    public static int CodigoHttp(MotivoRechazoCreacion motivo) => motivo switch
    {
        MotivoRechazoCreacion.Validacion => StatusCodes.Status400BadRequest,
        MotivoRechazoCreacion.Duplicado => StatusCodes.Status409Conflict,
        MotivoRechazoCreacion.CategoriaNoDisponible => StatusCodes.Status422UnprocessableEntity,
        MotivoRechazoCreacion.PrecioMenorQueCosto => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status422UnprocessableEntity
    };
}
