using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class InventarioService : IInventarioService
{
    private readonly ApplicationDbContext _context;

    public InventarioService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ResultadoPaginado<InventarioListItemDto>> ListarAsync(InventarioFiltroViewModel filtro)
    {
        var query = _context.Inventarios.AsNoTracking().AsQueryable();

        if (filtro.CategoriaId is { } categoriaId) query = query.Where(i => i.Producto.CategoriaId == categoriaId);

        if (ConsultaListado.LimitarTermino(filtro.Busqueda)?.ToLower() is { } termino)
        {
            query = query.Where(i => i.Producto.Nombre.ToLower().Contains(termino) || i.Producto.CodigoSKU.ToLower().Contains(termino));
        }

        query = filtro.Estado switch
        {
            EstadoExistencia.Agotado => query.Where(i => i.CantidadStock - i.CantidadReservada <= 0),
            EstadoExistencia.Bajo => query.Where(i => i.CantidadStock - i.CantidadReservada > 0 && i.CantidadStock <= i.Producto.StockMinimo),
            EstadoExistencia.Normal => query.Where(i => i.CantidadStock - i.CantidadReservada > 0 && i.CantidadStock > i.Producto.StockMinimo),
            _ => query
        };

        return await query
            .OrderBy(i => i.Producto.Nombre)
            .ThenBy(i => i.Id)
            .Select(i => new InventarioListItemDto(
                i.ProductoId,
                i.Producto.CodigoSKU,
                i.Producto.Nombre,
                i.Producto.Categoria.Nombre,
                i.CantidadStock,
                i.CantidadReservada,
                i.CantidadStock - i.CantidadReservada,
                i.Producto.StockMinimo,
                i.UbicacionAlmacen,
                i.Producto.CostoUnitario,
                i.CantidadStock - i.CantidadReservada <= 0
                    ? EstadoExistencia.Agotado
                    : i.CantidadStock <= i.Producto.StockMinimo ? EstadoExistencia.Bajo : EstadoExistencia.Normal))
            .PaginarAsync(filtro.Pagina, filtro.TamanoPagina);
    }
}
