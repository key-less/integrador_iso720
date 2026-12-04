using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

/// <summary>
/// Lecturas de catálogo y clientes para la API REST. Los listados devuelven por defecto solo registros activos (lo que
/// se puede vender); el de productos acepta <see cref="FiltroEstado"/> para ver también los descontinuados. El detalle
/// por id incluye inactivos, para que un cliente de la API pueda mostrar, por ejemplo, un producto descontinuado que
/// aparece en una factura vieja.
/// </summary>
public class ConsultaApiService : IConsultaApiService
{
    private const string SinCategoria = "Sin Categoría";

    private readonly ApplicationDbContext _context;

    public ConsultaApiService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ResultadoPaginado<ProductoConsultaDto>> ListarProductosAsync(ConsultaProductosApi consulta)
    {
        var query = _context.Productos.IgnoreQueryFilters().AsNoTracking().FiltrarPorEstado(consulta.Estado);

        if (ConsultaListado.LimitarTermino(consulta.Busqueda) is { } termino)
        {
            var skuBuscado = termino.ToUpper();
            var textoBuscado = termino.ToLower();
            query = query.Where(p => p.CodigoSKU.ToUpper() == skuBuscado
                                     || p.Nombre.ToLower().Contains(textoBuscado)
                                     || (p.Descripcion != null && p.Descripcion.ToLower().Contains(textoBuscado)));
        }

        if (consulta.CategoriaId is { } categoriaId) query = query.Where(p => p.CategoriaId == categoriaId);
        query = consulta.Existencia switch
        {
            FiltroExistencia.ConStock => query.Where(p => p.Inventario != null && p.Inventario.CantidadStock > 0),
            FiltroExistencia.Agotados => query.Where(p => p.Inventario == null || p.Inventario.CantidadStock <= 0),
            FiltroExistencia.BajoMinimo => query.Where(p => p.Inventario != null && p.Inventario.CantidadStock > 0
                                                            && p.Inventario.CantidadStock <= p.StockMinimo),
            _ => query
        };

        return await query
            .OrderBy(p => p.Nombre)
            .ThenBy(p => p.Id)
            .Select(Proyeccion)
            .PaginarAsync(consulta.Pagina, consulta.TamanoPagina);
    }

    public async Task<ProductoConsultaDto?> ObtenerProductoAsync(int id) =>
        await _context.Productos.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Id == id)
            .Select(Proyeccion)
            .FirstOrDefaultAsync();

    private static readonly System.Linq.Expressions.Expression<Func<Producto, ProductoConsultaDto>> Proyeccion = p => new ProductoConsultaDto(
        p.Id,
        p.CodigoSKU,
        p.Nombre,
        p.Descripcion,
        p.Categoria != null ? p.Categoria.Nombre : SinCategoria,
        p.PrecioUnitario,
        p.Inventario != null ? p.Inventario.CantidadStock : 0,
        p.StockMinimo,
        p.IsActive);

    public async Task<ResultadoPaginado<ClienteConsultaDto>> ListarClientesAsync(string? busqueda, int pagina, int tamanoPagina)
    {
        var query = _context.Clientes.AsNoTracking();

        if (ConsultaListado.LimitarTermino(busqueda)?.ToLower() is { } termino)
        {
            query = query.Where(c => c.NumeroDocumento.ToLower().Contains(termino)
                                     || c.NombreCompleto.ToLower().Contains(termino)
                                     || (c.RazonSocial != null && c.RazonSocial.ToLower().Contains(termino))
                                     || c.Email.ToLower().Contains(termino));
        }

        var paginaClientes = await query
            .OrderBy(c => c.NombreCompleto)
            .ThenBy(c => c.Id)
            .PaginarAsync(pagina, tamanoPagina);

        var credito = await CreditoAsync(paginaClientes.Items.Select(c => c.Id).ToList());
        return new ResultadoPaginado<ClienteConsultaDto>
        {
            Items = paginaClientes.Items.Select(c => ADto(c, credito)).ToList(),
            TotalRegistros = paginaClientes.TotalRegistros,
            PaginaActual = paginaClientes.PaginaActual,
            TotalPaginas = paginaClientes.TotalPaginas,
            TamanoPagina = paginaClientes.TamanoPagina
        };
    }

    public async Task<ClienteConsultaDto?> ObtenerClienteAsync(int id)
    {
        var cliente = await _context.Clientes.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        return cliente is null ? null : ADto(cliente, await CreditoAsync([id]));
    }

    public async Task<int?> ObtenerClienteDeVentaAsync(int ventaId) =>
        await _context.Ventas.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.Id == ventaId)
            .Select(v => (int?)v.ClienteId)
            .FirstOrDefaultAsync();

    private sealed record Credito(decimal Saldo, bool Vencidas);

    /// <summary>
    /// Saldo abierto y si hay cuentas vencidas, con el mismo criterio que usa la emisión para aprobar crédito.
    /// La suma se hace en memoria: SQLite (pruebas) no suma decimales en SQL y son pocas cuentas abiertas.
    /// </summary>
    private async Task<Dictionary<int, Credito>> CreditoAsync(IReadOnlyCollection<int> clienteIds)
    {
        var hoy = HoraDominicana.Hoy();
        var abiertas = await _context.CuentasPorCobrar.IgnoreQueryFilters().AsNoTracking()
            .Where(c => clienteIds.Contains(c.ClienteId) && c.SaldoPendiente > 0)
            .Select(c => new { c.ClienteId, c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta })
            .ToListAsync();

        return abiertas
            .GroupBy(c => c.ClienteId)
            .ToDictionary(g => g.Key, g => new Credito(g.Sum(c => c.SaldoPendiente),
                g.Any(c => PoliticaCobranza.EstaVencida(c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta, hoy))));
    }

    private static ClienteConsultaDto ADto(Cliente c, IReadOnlyDictionary<int, Credito> credito)
    {
        var situacion = credito.TryGetValue(c.Id, out var s) ? s : new Credito(0m, false);
        return new ClienteConsultaDto(c.Id, c.TipoDocumento, c.NumeroDocumento, c.NombreCompleto, c.RazonSocial, c.Email, c.Telefono, c.Direccion,
            c.LimiteCredito, situacion.Saldo, situacion.Vencidas, CalculoVenta.TipoPara(c.TipoDocumento));
    }
}
