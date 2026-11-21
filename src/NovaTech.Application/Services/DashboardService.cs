using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class DashboardService : IDashboardService
{
    private const int MaximoAlertasBajoStock = 10;

    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;

    public DashboardService(ApplicationDbContext context, IUsuarioActual usuario)
    {
        _context = context;
        _usuario = usuario;
    }

    public async Task<DashboardViewModel> ObtenerResumenAsync()
    {
        var hoy = HoraDominicana.Hoy();
        var inicioMes = HoraDominicana.InicioUtc(new DateOnly(hoy.Year, hoy.Month, 1));

        // Las sumas de decimales se hacen en memoria (SQLite de las pruebas no las admite en SQL).
        var ventasMes = await _context.Ventas
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AlcanceDeVentas(_usuario)
            .Where(v => v.FechaVenta >= inicioMes && v.EstadoVenta != EstadoVenta.Anulada)
            .Select(v => v.TotalGeneral)
            .ToListAsync();

        var cuentasAbiertas = await _context.CuentasPorCobrar
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.SaldoPendiente > 0)
            .Select(c => new { c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta })
            .ToListAsync();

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
                .ToListAsync(),
            VentasMesCantidad = ventasMes.Count,
            VentasMesTotal = ventasMes.Sum(),
            SaldoPorCobrar = cuentasAbiertas.Sum(c => c.SaldoPendiente),
            CuentasVencidas = cuentasAbiertas.Count(c => PoliticaCobranza.EstaVencida(c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta, hoy))
        };
    }
}
