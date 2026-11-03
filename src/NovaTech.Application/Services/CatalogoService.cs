using Microsoft.EntityFrameworkCore;
using NovaTech.Application.Interfaces;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class CatalogoService : ICatalogoService
{
    private readonly ApplicationDbContext _context;

    public CatalogoService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<OpcionCatalogo>> ClientesAsync() =>
        await _context.Clientes.IgnoreQueryFilters().AsNoTracking().OrderBy(c => c.NombreCompleto).Select(c => new OpcionCatalogo(c.Id, c.NombreCompleto)).ToListAsync();

    public async Task<IReadOnlyList<OpcionCatalogo>> ProductosAsync() =>
        await _context.Productos.IgnoreQueryFilters().AsNoTracking().OrderBy(p => p.Nombre).Select(p => new OpcionCatalogo(p.Id, p.CodigoSKU + " - " + p.Nombre)).ToListAsync();

    public async Task<IReadOnlyList<OpcionCatalogo>> CategoriasAsync() =>
        await _context.Categorias.IgnoreQueryFilters().AsNoTracking().OrderBy(c => c.Nombre).Select(c => new OpcionCatalogo(c.Id, c.Nombre)).ToListAsync();

    public async Task<IReadOnlyList<OpcionCatalogo>> VendedoresAsync() =>
        await _context.Usuarios.IgnoreQueryFilters().AsNoTracking().OrderBy(u => u.NombreCompleto).Select(u => new OpcionCatalogo(u.Id, u.NombreCompleto)).ToListAsync();
}
