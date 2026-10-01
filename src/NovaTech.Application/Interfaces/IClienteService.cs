using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IClienteService
{
    Task<ResultadoPaginado<ClienteListItemDto>> ListarAsync(ConsultaListado consulta);
    Task<ClienteEditViewModel?> GetByIdAsync(int id);
    Task<(bool Success, string Message)> CreateAsync(ClienteCreateViewModel model);
    Task<(bool Success, string Message)> UpdateAsync(int id, ClienteEditViewModel model);
    Task<(bool Success, string Message)> ToggleStatusAsync(int id);
}
