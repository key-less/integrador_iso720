using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IVentaService
{
    Task<FormularioVentaDto> ObtenerFormularioAsync();

    // ---- Prefactura: borrador sin valor fiscal, editable y eliminable ----
    Task<ResultadoVenta> GuardarPrefacturaAsync(VentaCreateViewModel model);
    Task<ResultadoVenta> ActualizarPrefacturaAsync(int id, VentaCreateViewModel model);
    Task<ResultadoVenta> EliminarPrefacturaAsync(int id);
    Task<VentaCreateViewModel?> ObtenerPrefacturaParaEdicionAsync(int id);
    Task<PrefacturaVistaPreviaDto?> ObtenerVistaPreviaAsync(int id);
    Task<ResultadoPaginado<VentaListItemDto>> ListarPrefacturasAsync(VentaFiltroViewModel filtro);

    /// <summary>
    /// Venta del punto de venta: queda pendiente de autorización sin descontar inventario. Rechaza de entrada lo que
    /// no se podría autorizar por falta de existencia, sin revelar la cantidad disponible. Idempotente por clave.
    /// </summary>
    Task<ResultadoVenta> SolicitarAsync(VentaCreateViewModel model);

    /// <summary>Rechaza una venta pendiente con un motivo. Exige <c>Ventas.Autorizar</c>; no toca el inventario.</summary>
    Task<ResultadoVenta> RechazarAsync(int id, string motivo);

    /// <summary>Registra y factura de una vez, sin autorización. Solo la usa la semilla de datos históricos de demostración.</summary>
    Task<ResultadoVenta> RegistrarAsync(VentaCreateViewModel model);

    Task<ResultadoPaginado<VentaListItemDto>> ListarAsync(VentaFiltroViewModel filtro);
    Task<VentaDetalleDto?> ObtenerDetalleAsync(int id);
}
