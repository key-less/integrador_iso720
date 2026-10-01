using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IRolService
{
    Task<IReadOnlyList<RolOpcionDto>> GetActivosAsync();
}
