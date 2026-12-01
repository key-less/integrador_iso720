using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class ProductoService : IProductoService
{
    private readonly ApplicationDbContext _context;

    public ProductoService(ApplicationDbContext context)
    {
        _context = context;
    }

    public const string CategoriaNoDisponible = "La categoría no existe o está inactiva.";

    private IQueryable<Producto> TodosLosProductos => _context.Productos.IgnoreQueryFilters();

    public async Task<ProductoEditViewModel?> GetByIdAsync(int id)
    {
        var producto = await TodosLosProductos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (producto == null) return null;

        return new ProductoEditViewModel
        {
            Id = producto.Id,
            RowVersion = producto.RowVersion,
            CategoriaId = producto.CategoriaId,
            CodigoSKU = producto.CodigoSKU,
            Nombre = producto.Nombre,
            Descripcion = producto.Descripcion,
            PrecioUnitario = producto.PrecioUnitario,
            CostoUnitario = producto.CostoUnitario,
            StockMinimo = producto.StockMinimo
        };
    }

    public async Task<(bool Success, string Message)> CreateAsync(ProductoCreateViewModel model)
    {
        var resultado = await CrearAsync(model);
        return (resultado.Exito, resultado.Mensaje);
    }

    public async Task<ResultadoCreacion> CrearAsync(ProductoCreateViewModel model)
    {
        if (model.PrecioUnitario < model.CostoUnitario)
        {
            return ResultadoCreacion.Rechazado(MotivoRechazoCreacion.PrecioMenorQueCosto, MensajesNegocio.PrecioMenorQueCosto);
        }

        // El filtro global excluye las categorías inactivas. Sin esta comprobación, una categoría inexistente
        // terminaba en una violación de clave foránea (error 500) al guardar.
        if (!await _context.Categorias.AnyAsync(c => c.Id == model.CategoriaId))
        {
            return ResultadoCreacion.Rechazado(MotivoRechazoCreacion.CategoriaNoDisponible, CategoriaNoDisponible);
        }

        if (await TodosLosProductos.AnyAsync(p => p.CodigoSKU == model.CodigoSKU))
        {
            return ResultadoCreacion.Rechazado(MotivoRechazoCreacion.Duplicado, "Ya existe un producto con este código SKU.");
        }

        var producto = new Producto
        {
            CategoriaId = model.CategoriaId,
            CodigoSKU = model.CodigoSKU,
            Nombre = model.Nombre,
            Descripcion = model.Descripcion,
            PrecioUnitario = model.PrecioUnitario,
            CostoUnitario = model.CostoUnitario,
            StockMinimo = model.StockMinimo,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "System",
            Inventario = new Inventario
            {
                CantidadStock = 0,
                UbicacionAlmacen = "Principal",
                UltimaActualizacion = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = "System"
            }
        };

        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();

        return ResultadoCreacion.Creado(producto.Id, "Producto creado exitosamente.");
    }

    public async Task<(bool Success, string Message)> UpdateAsync(int id, ProductoEditViewModel model)
    {
        if (model.PrecioUnitario < model.CostoUnitario)
        {
            return (false, MensajesNegocio.PrecioMenorQueCosto);
        }

        var producto = await TodosLosProductos.FirstOrDefaultAsync(p => p.Id == id);
        if (producto == null) return (false, "Producto no encontrado.");

        if (producto.CodigoSKU != model.CodigoSKU)
        {
            return (false, "No se permite cambiar el código SKU.");
        }

        producto.CategoriaId = model.CategoriaId;
        producto.Nombre = model.Nombre;
        producto.Descripcion = model.Descripcion;
        producto.PrecioUnitario = model.PrecioUnitario;
        producto.CostoUnitario = model.CostoUnitario;
        producto.StockMinimo = model.StockMinimo;
        producto.ModifiedAt = DateTime.UtcNow;
        producto.ModifiedBy = "System";

        if (!await _context.GuardarSiVersionCoincideAsync(producto, x => x.RowVersion, model.RowVersion))
        {
            return (false, MensajesNegocio.ConflictoConcurrencia);
        }

        return (true, "Producto actualizado exitosamente.");
    }

    public async Task<(bool Success, string Message)> ToggleStatusAsync(int id)
    {
        var producto = await TodosLosProductos.FirstOrDefaultAsync(p => p.Id == id);
        if (producto == null) return (false, "Producto no encontrado.");

        if (producto.IsActive && await TieneVentasPendientesAsync(id))
        {
            return (false, MensajesNegocio.ProductoConVentasPendientes);
        }

        producto.IsActive = !producto.IsActive;
        producto.ModifiedAt = DateTime.UtcNow;
        producto.ModifiedBy = "System";

        await _context.SaveChangesAsync();

        var status = producto.IsActive ? "activado" : "desactivado";
        return (true, $"Producto {status} exitosamente.");
    }

    public async Task<ProductoFilterViewModel> BuscarAsync(ProductoFilterViewModel filtro)
    {
        var query = TodosLosProductos.AsNoTracking();

        if (ConsultaListado.LimitarTermino(filtro.TerminoBusqueda) is { } termino)
        {
            var skuBuscado = termino.ToUpper();
            var textoBuscado = termino.ToLower();
            query = query.Where(p => p.CodigoSKU.ToUpper() == skuBuscado
                                     || p.Nombre.ToLower().Contains(textoBuscado)
                                     || (p.Descripcion != null && p.Descripcion.ToLower().Contains(textoBuscado)));
        }

        if (filtro.CategoriaId.HasValue)
        {
            query = query.Where(p => p.CategoriaId == filtro.CategoriaId.Value);
        }

        if (filtro.PrecioMinimo.HasValue)
        {
            query = query.Where(p => p.PrecioUnitario >= filtro.PrecioMinimo.Value);
        }

        if (filtro.PrecioMaximo.HasValue)
        {
            query = query.Where(p => p.PrecioUnitario <= filtro.PrecioMaximo.Value);
        }

        if (filtro.SoloConStock == true)
        {
            query = query.Where(p => p.Inventario != null && p.Inventario.CantidadStock > 0);
        }

        var pagina = await query
            .FiltrarPorEstado(filtro.Estado)
            .OrderBy(p => p.Nombre)
            .ThenBy(p => p.Id)
            .Select(p => new ProductoListItemDto(
                p.Id,
                p.CodigoSKU,
                p.Nombre,
                p.Categoria != null ? p.Categoria.Nombre : "Sin Categoría",
                p.PrecioUnitario,
                p.CostoUnitario,
                p.Inventario != null ? p.Inventario.CantidadStock : 0,
                p.StockMinimo,
                p.IsActive
            ))
            .PaginarAsync(filtro.PaginaActual, filtro.TamanoPagina);

        filtro.Resultados = pagina.Items;
        filtro.TotalRegistros = pagina.TotalRegistros;
        filtro.TotalPaginas = pagina.TotalPaginas;
        filtro.PaginaActual = pagina.PaginaActual;
        filtro.TamanoPagina = pagina.TamanoPagina;

        return filtro;
    }

    private Task<bool> TieneVentasPendientesAsync(int productoId) =>
        _context.DetallesVenta.AnyAsync(d => d.ProductoId == productoId && d.Venta.EstadoVenta == EstadoVenta.Pendiente);
}
