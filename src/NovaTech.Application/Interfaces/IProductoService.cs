using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IProductoService
{
    Task<ProductoEditViewModel?> GetByIdAsync(int id);
    Task<(bool Success, string Message)> CreateAsync(ProductoCreateViewModel model);

    /// <summary>Igual que <see cref="CreateAsync"/>, pero devuelve el id creado y el motivo del rechazo (lo usa la API).</summary>
    Task<ResultadoCreacion> CrearAsync(ProductoCreateViewModel model);
    Task<(bool Success, string Message)> UpdateAsync(int id, ProductoEditViewModel model);
    Task<(bool Success, string Message)> ToggleStatusAsync(int id);
    Task<ProductoFilterViewModel> BuscarAsync(ProductoFilterViewModel filtro);
}
