namespace NovaTech.Domain.Enums;

// El vencimiento no es un estado de la factura: lo lleva la cuenta por cobrar (EstadoCuenta.Vencida).
public enum EstadoFactura
{
    Emitida,
    Pagada,
    Anulada
}
