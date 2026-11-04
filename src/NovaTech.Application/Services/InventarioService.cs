using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class InventarioService : IInventarioService
{
    private const string AccionEntrada = "EntradaInventario";
    private const string AccionSalida = "SalidaInventario";

    private readonly ApplicationDbContext _context;

    private readonly IUsuarioActual _usuario;

    public InventarioService(ApplicationDbContext context, IUsuarioActual usuario)
    {
        _context = context;
        _usuario = usuario;
    }

    public async Task<InventarioListItemDto?> ObtenerPorProductoAsync(int productoId) =>
        await Proyectar(_context.Inventarios.AsNoTracking().Where(i => i.ProductoId == productoId)).FirstOrDefaultAsync();

    public async Task<ResultadoMovimiento> RegistrarMovimientoAsync(MovimientoInventarioViewModel movimiento)
    {
        var motivo = movimiento.Motivo?.Trim() ?? string.Empty;
        if (motivo.Length is 0 or > 200) return new ResultadoMovimiento(false, "El motivo es obligatorio (máximo 200 caracteres).");
        if (movimiento.Cantidad is < 1 or > 100000) return new ResultadoMovimiento(false, "La cantidad debe estar entre 1 y 100000.");

        var producto = await _context.Productos
            .AsNoTracking()
            .Where(p => p.Id == movimiento.ProductoId)
            .Select(p => new { p.CodigoSKU, p.Nombre })
            .FirstOrDefaultAsync();
        if (producto is null) return new ResultadoMovimiento(false, "El producto no existe o está inactivo.");

        await using var transaccion = await _context.Database.BeginTransactionAsync();
        var ahora = DateTime.UtcNow;
        var esSalida = movimiento.Tipo == TipoMovimientoInventario.Salida;
        var delta = esSalida ? -movimiento.Cantidad : movimiento.Cantidad;
        var cantidad = movimiento.Cantidad;

        // UPDATE condicionado, igual que en la venta: una salida no puede dejar la existencia por debajo de lo reservado.
        var query = _context.Inventarios.Where(i => i.ProductoId == movimiento.ProductoId);
        if (esSalida) query = query.Where(i => i.CantidadStock - i.CantidadReservada >= cantidad);

        var filas = await query.ExecuteUpdateAsync(s => s
            .SetProperty(i => i.CantidadStock, i => i.CantidadStock + delta)
            .SetProperty(i => i.UltimaActualizacion, ahora)
            .SetProperty(i => i.ModifiedAt, ahora)
            .SetProperty(i => i.ModifiedBy, _usuario.Nombre));

        if (filas == 0)
        {
            await transaccion.RollbackAsync();
            return new ResultadoMovimiento(false, $"Existencia insuficiente de {producto.CodigoSKU} - {producto.Nombre}.");
        }

        var existencia = await _context.Inventarios.AsNoTracking()
            .Where(i => i.ProductoId == movimiento.ProductoId)
            .Select(i => i.CantidadStock)
            .SingleAsync();

        _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, esSalida ? AccionSalida : AccionEntrada, nameof(Inventario), movimiento.ProductoId.ToString(),
            $"{producto.CodigoSKU}: {(esSalida ? "-" : "+")}{cantidad} unidades, existencia {existencia}. Motivo: {motivo}"));
        await _context.SaveChangesAsync();
        await transaccion.CommitAsync();

        return new ResultadoMovimiento(true, $"{(esSalida ? "Salida" : "Entrada")} registrada. Existencia de {producto.CodigoSKU}: {existencia}.");
    }

    public async Task<ResultadoPaginado<MovimientoListItemDto>> ListarMovimientosAsync(int pagina) =>
        await _context.RegistrosAuditoria
            .AsNoTracking()
            .Where(a => a.Accion == AccionEntrada || a.Accion == AccionSalida || a.Accion == "VentaRegistrada" || a.Accion == "VentaAnulada")
            .OrderByDescending(a => a.FechaUtc)
            .ThenByDescending(a => a.Id)
            .Select(a => new MovimientoListItemDto(a.FechaUtc, a.UsuarioNombre, a.Accion, a.Detalle))
            .PaginarAsync(pagina, ConsultaListado.TamanoPaginaPorDefecto);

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

        return await Proyectar(query.OrderBy(i => i.Producto.Nombre).ThenBy(i => i.Id))
            .PaginarAsync(filtro.Pagina, filtro.TamanoPagina);
    }

    private static IQueryable<InventarioListItemDto> Proyectar(IQueryable<Inventario> query) =>
        query.Select(i => new InventarioListItemDto(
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
                : i.CantidadStock <= i.Producto.StockMinimo ? EstadoExistencia.Bajo : EstadoExistencia.Normal));
}
