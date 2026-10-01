using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class CategoriaService : ICategoriaService
{
    private readonly ApplicationDbContext _context;

    public CategoriaService(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<Categoria> TodasLasCategorias => _context.Categorias.IgnoreQueryFilters();

    public async Task<IEnumerable<CategoriaListItemDto>> GetAllAsync(bool includeInactive = false)
    {
        var query = (includeInactive ? TodasLasCategorias : _context.Categorias).AsNoTracking();

        return await query
            .OrderBy(c => c.Nombre)
            .Select(c => new CategoriaListItemDto(
                c.Id,
                c.Nombre,
                c.Descripcion,
                c.Productos.Count(p => p.IsActive),
                c.IsActive
            ))
            .ToListAsync();
    }

    public async Task<ResultadoPaginado<CategoriaListItemDto>> ListarAsync(ConsultaListado consulta)
    {
        var query = TodasLasCategorias.AsNoTracking();

        if (consulta.TerminoNormalizado is { } termino)
        {
            query = query.Where(c => c.Nombre.ToLower().Contains(termino)
                                     || (c.Descripcion != null && c.Descripcion.ToLower().Contains(termino)));
        }

        return await query
            .FiltrarPorEstado(consulta.Estado)
            .OrderBy(c => c.Nombre)
            .ThenBy(c => c.Id)
            .Select(c => new CategoriaListItemDto(
                c.Id,
                c.Nombre,
                c.Descripcion,
                c.Productos.Count(p => p.IsActive),
                c.IsActive
            ))
            .PaginarAsync(consulta.Pagina, consulta.TamanoPagina);
    }

    public async Task<CategoriaDetalleDto?> GetDetalleAsync(int id)
    {
        return await TodasLasCategorias
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoriaDetalleDto(
                c.Id,
                c.Nombre,
                c.Descripcion,
                c.Productos.Count(p => p.IsActive),
                c.IsActive,
                c.CreatedAt,
                c.ModifiedAt
            ))
            .FirstOrDefaultAsync();
    }

    public async Task<CategoriaEditViewModel?> GetByIdAsync(int id)
    {
        var categoria = await TodasLasCategorias.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        if (categoria == null) return null;

        return new CategoriaEditViewModel
        {
            Id = categoria.Id,
            RowVersion = categoria.RowVersion,
            Nombre = categoria.Nombre,
            Descripcion = categoria.Descripcion
        };
    }

    public async Task<(bool Success, string Message)> CreateAsync(CategoriaCreateViewModel model)
    {
        if (await TodasLasCategorias.AnyAsync(c => c.Nombre == model.Nombre))
        {
            return (false, "Ya existe una categoría con este nombre.");
        }

        var categoria = new Categoria
        {
            Nombre = model.Nombre,
            Descripcion = model.Descripcion,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "System"
        };

        _context.Categorias.Add(categoria);
        await _context.SaveChangesAsync();

        return (true, "Categoría creada exitosamente.");
    }

    public async Task<(bool Success, string Message)> UpdateAsync(int id, CategoriaEditViewModel model)
    {
        var categoria = await TodasLasCategorias.FirstOrDefaultAsync(c => c.Id == id);
        if (categoria == null) return (false, "Categoría no encontrada.");

        if (await TodasLasCategorias.AnyAsync(c => c.Nombre == model.Nombre && c.Id != id))
        {
            return (false, "Ya existe otra categoría con este nombre.");
        }

        categoria.Nombre = model.Nombre;
        categoria.Descripcion = model.Descripcion;
        categoria.ModifiedAt = DateTime.UtcNow;
        categoria.ModifiedBy = "System";

        if (!await _context.GuardarSiVersionCoincideAsync(categoria, x => x.RowVersion, model.RowVersion))
        {
            return (false, MensajesNegocio.ConflictoConcurrencia);
        }

        return (true, "Categoría actualizada exitosamente.");
    }

    public async Task<(bool Success, string Message)> ToggleStatusAsync(int id)
    {
        var categoria = await TodasLasCategorias.FirstOrDefaultAsync(c => c.Id == id);
        if (categoria == null) return (false, "Categoría no encontrada.");

        if (categoria.IsActive && await _context.Productos.AnyAsync(p => p.CategoriaId == id))
        {
            return (false, MensajesNegocio.CategoriaConProductos);
        }

        categoria.IsActive = !categoria.IsActive;
        categoria.ModifiedAt = DateTime.UtcNow;
        categoria.ModifiedBy = "System";

        await _context.SaveChangesAsync();

        var status = categoria.IsActive ? "activada" : "desactivada";
        return (true, $"Categoría {status} exitosamente.");
    }
}
