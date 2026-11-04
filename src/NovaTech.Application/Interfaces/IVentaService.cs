using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IVentaService
{
    Task<FormularioVentaDto> ObtenerFormularioAsync();
    Task<ResultadoVenta> RegistrarAsync(VentaCreateViewModel model);
    Task<ResultadoPaginado<VentaListItemDto>> ListarAsync(VentaFiltroViewModel filtro);
    Task<VentaDetalleDto?> ObtenerDetalleAsync(int id);
    Task<ResultadoVenta> AnularAsync(int id, string motivo);
}
