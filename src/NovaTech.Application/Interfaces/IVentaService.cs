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

    /// <summary>Registra y factura de una vez (sin pasar por prefactura).</summary>
    Task<ResultadoVenta> RegistrarAsync(VentaCreateViewModel model);

    Task<ResultadoPaginado<VentaListItemDto>> ListarAsync(VentaFiltroViewModel filtro);
    Task<VentaDetalleDto?> ObtenerDetalleAsync(int id);
}
