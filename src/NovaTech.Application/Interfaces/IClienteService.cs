using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IClienteService
{
    Task<ResultadoPaginado<ClienteListItemDto>> ListarAsync(ConsultaListado consulta);
    Task<ClienteEditViewModel?> GetByIdAsync(int id);
    Task<(bool Success, string Message)> CreateAsync(ClienteCreateViewModel model);

    /// <summary>Igual que <see cref="CreateAsync"/>, pero devuelve el id creado y el motivo del rechazo (lo usa la API).</summary>
    Task<ResultadoCreacion> CrearAsync(ClienteCreateViewModel model);
    Task<(bool Success, string Message)> UpdateAsync(int id, ClienteEditViewModel model);
    Task<(bool Success, string Message)> ToggleStatusAsync(int id);
}
