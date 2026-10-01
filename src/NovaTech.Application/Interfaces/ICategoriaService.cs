using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface ICategoriaService
{
    Task<IEnumerable<CategoriaListItemDto>> GetAllAsync(bool includeInactive = false);
    Task<ResultadoPaginado<CategoriaListItemDto>> ListarAsync(ConsultaListado consulta);
    Task<CategoriaDetalleDto?> GetDetalleAsync(int id);
    Task<CategoriaEditViewModel?> GetByIdAsync(int id);
    Task<(bool Success, string Message)> CreateAsync(CategoriaCreateViewModel model);
    Task<(bool Success, string Message)> UpdateAsync(int id, CategoriaEditViewModel model);
    Task<(bool Success, string Message)> ToggleStatusAsync(int id);
}
