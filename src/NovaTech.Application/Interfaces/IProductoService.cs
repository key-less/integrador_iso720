using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IProductoService
{
    Task<ProductoEditViewModel?> GetByIdAsync(int id);
    Task<(bool Success, string Message)> CreateAsync(ProductoCreateViewModel model);
    Task<(bool Success, string Message)> UpdateAsync(int id, ProductoEditViewModel model);
    Task<(bool Success, string Message)> ToggleStatusAsync(int id);
    Task<ProductoFilterViewModel> BuscarAsync(ProductoFilterViewModel filtro);
}
