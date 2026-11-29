using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IEmisionService
{
    /// <summary>Emite la factura electrónica de una prefactura guardada.</summary>
    Task<ResultadoVenta> EmitirAsync(int ventaId, decimal? totalConfirmado = null);

    /// <summary>Crea y emite en una sola transacción, sin dejar prefactura si algo falla. Lo usan los datos de demostración.</summary>
    Task<ResultadoVenta> EmitirDirectoAsync(VentaCreateViewModel model);

    /// <summary>Reintenta el envío de un comprobante que quedó pendiente.</summary>
    Task<ResultadoEnvio> ReenviarAsync(int facturaId);

    /// <summary>Genera un comprobante nuevo para una factura cuyo comprobante fue rechazado.</summary>
    Task<ResultadoVenta> ReemitirAsync(int facturaId);
}
