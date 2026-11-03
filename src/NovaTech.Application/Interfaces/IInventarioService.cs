using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IInventarioService
{
    Task<ResultadoPaginado<InventarioListItemDto>> ListarAsync(InventarioFiltroViewModel filtro);
}
