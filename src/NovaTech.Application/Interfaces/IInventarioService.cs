using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IInventarioService
{
    Task<ResultadoPaginado<InventarioListItemDto>> ListarAsync(InventarioFiltroViewModel filtro);
    Task<InventarioListItemDto?> ObtenerPorProductoAsync(int productoId);
    Task<ResultadoMovimiento> RegistrarMovimientoAsync(MovimientoInventarioViewModel movimiento);
    Task<ResultadoPaginado<MovimientoListItemDto>> ListarMovimientosAsync(int pagina);
}
