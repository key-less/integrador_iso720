using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class RolService : IRolService
{
    private readonly ApplicationDbContext _context;

    public RolService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<RolOpcionDto>> GetActivosAsync()
    {
        return await _context.Roles
            .AsNoTracking()
            .OrderBy(r => r.Nombre)
            .Select(r => new RolOpcionDto(r.Id, r.Nombre))
            .ToListAsync();
    }
}
