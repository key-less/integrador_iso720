using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IUsuarioService
{
    Task<ResultadoPaginado<UsuarioListItemDto>> ListarAsync(ConsultaListado consulta);
    Task<UsuarioDetalleDto?> GetDetalleAsync(int id);
    Task<UsuarioEditViewModel?> GetByIdAsync(int id);
    Task<(bool Success, string Message)> CreateAsync(UsuarioCreateViewModel model);
    Task<(bool Success, string Message)> UpdateAsync(int id, UsuarioEditViewModel model);
    Task<(bool Success, string Message)> ToggleStatusAsync(int id);
    Task<UsuarioAutenticadoDto?> AutenticarAsync(string email, string password);
    Task<UsuarioAutenticadoDto?> ObtenerSesionActivaAsync(int id);
}
