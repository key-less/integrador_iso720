using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class DashboardService : IDashboardService
{
    private const int MaximoAlertasBajoStock = 10;

    private readonly ApplicationDbContext _context;

    public DashboardService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<DashboardViewModel> ObtenerResumenAsync()
    {
        return new DashboardViewModel
        {
            TotalClientes = await _context.Clientes.CountAsync(),
            TotalProductos = await _context.Productos.CountAsync(),
            TotalCategorias = await _context.Categorias.CountAsync(),
            TotalUsuarios = await _context.Usuarios.CountAsync(),
            ProductosBajoStock = await _context.Productos
                .AsNoTracking()
                .Where(p => p.Inventario != null && p.Inventario.CantidadStock <= p.StockMinimo)
                .OrderBy(p => p.Inventario!.CantidadStock)
                .ThenBy(p => p.Nombre)
                .Select(p => new ProductoListItemDto(
                    p.Id,
                    p.CodigoSKU,
                    p.Nombre,
                    p.Categoria.Nombre,
                    p.PrecioUnitario,
                    p.CostoUnitario,
                    p.Inventario!.CantidadStock,
                    p.StockMinimo,
                    p.IsActive
                ))
                .Take(MaximoAlertasBajoStock)
                .ToListAsync()
        };
    }
}
