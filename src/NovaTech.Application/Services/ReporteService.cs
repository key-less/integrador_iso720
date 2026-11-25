using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class ReporteService : IReporteService
{
    /// <summary>Tope de filas de detalle por reporte: protege la base de datos y la memoria ante rangos enormes.</summary>
    public const int MaximoFilasDetalle = 5000;

    private static readonly string[] Meses =
        ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;

    public ReporteService(ApplicationDbContext context, IUsuarioActual usuario)
    {
        _context = context;
        _usuario = usuario;
    }

    private string GeneradoPor => string.IsNullOrWhiteSpace(_usuario.Nombre) ? "Sistema" : _usuario.Nombre;

    private bool VeTodasLasVentas => MatrizPermisos.Tiene(_usuario.Rol, Permisos.VentasVerTodas);

    private string? AlcanceVentas => VeTodasLasVentas ? null : $"Solo las ventas registradas por {GeneradoPor}";

    // ------------------------------------------------------------------------------------------------------
    // 1. Ventas por período
    // ------------------------------------------------------------------------------------------------------
    public async Task<ReporteTabular> VentasPorPeriodoAsync(ReporteVentasFiltro filtro)
    {
        var (desde, hasta) = RangoPorDefecto(filtro);
        var inicio = HoraDominicana.InicioUtc(desde);
        var fin = HoraDominicana.FinExclusivoUtc(hasta);

        var query = _context.Ventas.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.Factura != null && v.FechaVenta >= inicio && v.FechaVenta < fin);

        if (!VeTodasLasVentas)
        {
            var yo = _usuario.Id ?? -1;
            query = query.Where(v => v.UsuarioId == yo);
        }

        if (filtro.ClienteId is { } clienteId) query = query.Where(v => v.ClienteId == clienteId);
        if (filtro.VendedorId is { } vendedorId && VeTodasLasVentas) query = query.Where(v => v.UsuarioId == vendedorId);
        if (filtro.ProductoId is { } productoId) query = query.Where(v => v.Detalles.Any(d => d.ProductoId == productoId));
        query = filtro.Estado is { } estado
            ? query.Where(v => v.Factura!.EstadoFactura == estado)
            : query.Where(v => v.Factura!.EstadoFactura != EstadoFactura.Anulada);

        var filas = await query
            .OrderBy(v => v.FechaVenta).ThenBy(v => v.Id)
            .Take(MaximoFilasDetalle + 1)
            .Select(v => new
            {
                v.NumeroVenta,
                Factura = v.Factura!.NumeroFactura,
                v.FechaVenta,
                Cliente = v.Cliente.NombreCompleto,
                Vendedor = v.Usuario.NombreCompleto,
                Pago = v.Factura!.MetodoPago,
                Estado = v.Factura!.EstadoFactura,
                v.SubTotal,
                v.ImpuestoTotal,
                v.TotalGeneral
            })
            .ToListAsync();

        var truncado = filas.Count > MaximoFilasDetalle;
        if (truncado) filas.RemoveAt(filas.Count - 1);

        var datos = filas.Select(f => new
        {
            f.NumeroVenta,
            f.Factura,
            Fecha = HoraDominicana.DesdeUtc(f.FechaVenta),
            f.Cliente,
            f.Vendedor,
            Pago = f.Pago.Texto(),
            Estado = f.Estado.Texto(),
            f.SubTotal,
            f.ImpuestoTotal,
            f.TotalGeneral
        }).ToList();

        var grupos = datos
            .GroupBy(d => filtro.Agrupacion switch
            {
                AgrupacionVentas.Vendedor => d.Vendedor,
                AgrupacionVentas.Mes => NombreMes(d.Fecha),
                _ => d.Cliente
            })
            .Select(g => new
            {
                Titulo = g.Key,
                Orden = filtro.Agrupacion == AgrupacionVentas.Mes ? g.Min(x => x.Fecha) : DateTime.MinValue,
                Filas = g.OrderBy(x => x.Fecha).ToList()
            })
            .OrderBy(g => g.Orden).ThenBy(g => g.Titulo, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => new GrupoReporte(
                g.Titulo,
                g.Filas.Select(x => (object?[])[x.NumeroVenta, x.Factura, x.Fecha, x.Cliente, x.Vendedor, x.Pago, x.Estado, x.SubTotal, x.ImpuestoTotal, x.TotalGeneral]).ToList(),
                [$"Subtotal ({g.Filas.Count})", null, null, null, null, null, null, g.Filas.Sum(x => x.SubTotal), g.Filas.Sum(x => x.ImpuestoTotal), g.Filas.Sum(x => x.TotalGeneral)]))
            .ToList();

        var grafico = datos
            .GroupBy(d => new DateTime(d.Fecha.Year, d.Fecha.Month, 1))
            .OrderBy(g => g.Key)
            .Select(g => new PuntoGrafico($"{Meses[g.Key.Month - 1][..3]} {g.Key.Year}", g.Sum(x => x.TotalGeneral)))
            .ToList();

        return new ReporteTabular
        {
            Titulo = "Ventas por período",
            Descripcion = truncado
                ? $"Se muestran las primeras {MaximoFilasDetalle:N0} ventas; acote el rango de fechas para ver el resto."
                : "Ventas facturadas, agrupadas con subtotales por " + filtro.Agrupacion.ToString().ToLowerInvariant() + ".",
            GeneradoEnUtc = DateTime.UtcNow,
            GeneradoPor = GeneradoPor,
            Alcance = AlcanceVentas,
            Filtros = await FiltrosAsync(desde, hasta, filtro.ClienteId, filtro.ProductoId, null,
                ("Estado", filtro.Estado?.ToString() ?? "Todas (excepto anuladas)"),
                ("Agrupado por", filtro.Agrupacion.ToString())),
            Columnas =
            [
                new("Venta"), new("Factura"), new("Fecha", TipoColumna.Fecha), new("Cliente"), new("Vendedor"),
                new("Pago"), new("Estado"), new("Subtotal", TipoColumna.Moneda), new("ITBIS", TipoColumna.Moneda), new("Total", TipoColumna.Moneda)
            ],
            Grupos = grupos,
            TotalGeneral = [$"Total general ({datos.Count})", null, null, null, null, null, null, datos.Sum(x => x.SubTotal), datos.Sum(x => x.ImpuestoTotal), datos.Sum(x => x.TotalGeneral)],
            Grafico = grafico,
            TituloGrafico = "Ventas por mes (total facturado)"
        };
    }

    // ------------------------------------------------------------------------------------------------------
    // 2. Inventario disponible
    // ------------------------------------------------------------------------------------------------------
    public async Task<ReporteTabular> InventarioDisponibleAsync(ReporteInventarioFiltro filtro)
    {
        var query = _context.Inventarios.AsNoTracking().AsQueryable();

        if (filtro.CategoriaId is { } categoriaId) query = query.Where(i => i.Producto.CategoriaId == categoriaId);
        if (ConsultaListado.LimitarTermino(filtro.Busqueda)?.ToLower() is { } termino)
        {
            query = query.Where(i => i.Producto.Nombre.ToLower().Contains(termino) || i.Producto.CodigoSKU.ToLower().Contains(termino));
        }

        query = filtro.Estado switch
        {
            EstadoExistencia.Agotado => query.Where(i => i.CantidadStock <= 0),
            EstadoExistencia.Bajo => query.Where(i => i.CantidadStock > 0 && i.CantidadStock <= i.Producto.StockMinimo),
            EstadoExistencia.Normal => query.Where(i => i.CantidadStock > 0 && i.CantidadStock > i.Producto.StockMinimo),
            _ => query
        };

        var filas = await query
            .OrderBy(i => i.Producto.Categoria.Nombre).ThenBy(i => i.Producto.Nombre).ThenBy(i => i.Id)
            .Take(MaximoFilasDetalle)
            .Select(i => new
            {
                Categoria = i.Producto.Categoria.Nombre,
                i.Producto.CodigoSKU,
                Producto = i.Producto.Nombre,
                i.CantidadStock,
                i.Producto.StockMinimo,
                i.Producto.CostoUnitario
            })
            .ToListAsync();

        static string Estado(int stock, int minimo) =>
            stock <= 0 ? "Agotado" : stock <= minimo ? "Bajo mínimo" : "Normal";

        var grupos = filas
            .GroupBy(f => f.Categoria)
            .Select(g => new GrupoReporte(
                g.Key,
                g.Select(f => (object?[])[f.CodigoSKU, f.Producto, f.CantidadStock, f.StockMinimo, f.CostoUnitario,
                    f.CantidadStock * f.CostoUnitario, Estado(f.CantidadStock, f.StockMinimo)]).ToList(),
                [$"Subtotal ({g.Count()})", null, g.Sum(f => f.CantidadStock), null, null,
                    g.Sum(f => f.CantidadStock * f.CostoUnitario), null]))
            .ToList();

        var categoria = filtro.CategoriaId is { } cid
            ? await _context.Categorias.IgnoreQueryFilters().Where(c => c.Id == cid).Select(c => c.Nombre).FirstOrDefaultAsync()
            : null;

        return new ReporteTabular
        {
            Titulo = "Inventario disponible",
            Descripcion = "Existencias por categoría, con el valor del inventario a costo.",
            GeneradoEnUtc = DateTime.UtcNow,
            GeneradoPor = GeneradoPor,
            Filtros =
            [
                new("Categoría", categoria ?? "Todas"),
                new("Producto o SKU", string.IsNullOrWhiteSpace(filtro.Busqueda) ? "Todos" : filtro.Busqueda.Trim()),
                new("Existencia", filtro.Estado switch { EstadoExistencia.Agotado => "Agotado", EstadoExistencia.Bajo => "Bajo mínimo", EstadoExistencia.Normal => "Normal", _ => "Todas" })
            ],
            Columnas =
            [
                new("SKU"), new("Producto"), new("Existencia", TipoColumna.Entero),
                new("Mínimo", TipoColumna.Entero), new("Costo unit.", TipoColumna.Moneda), new("Valor a costo", TipoColumna.Moneda), new("Estado")
            ],
            Grupos = grupos,
            TotalGeneral = [$"Total general ({filas.Count})", null, filas.Sum(f => f.CantidadStock), null, null,
                filas.Sum(f => f.CantidadStock * f.CostoUnitario), null],
            Grafico = grupos.Select(g => new PuntoGrafico(g.Titulo!, (decimal)g.Subtotales![5]!)).ToList(),
            TituloGrafico = "Valor del inventario a costo por categoría"
        };
    }

    // ------------------------------------------------------------------------------------------------------
    // 3. Productos más vendidos
    // ------------------------------------------------------------------------------------------------------
    public async Task<ReporteTabular> ProductosMasVendidosAsync(ReporteProductosVendidosFiltro filtro)
    {
        var (desde, hasta) = RangoPorDefecto(filtro);
        var inicio = HoraDominicana.InicioUtc(desde);
        var fin = HoraDominicana.FinExclusivoUtc(hasta);
        var top = Math.Clamp(filtro.Top, 1, ReporteProductosVendidosFiltro.TopMaximo);

        var detalles = _context.DetallesVenta.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.Venta.Factura != null
                        && d.Venta.Factura.EstadoFactura != EstadoFactura.Anulada
                        && d.Venta.FechaVenta >= inicio && d.Venta.FechaVenta < fin);

        if (!VeTodasLasVentas)
        {
            var yo = _usuario.Id ?? -1;
            detalles = detalles.Where(d => d.Venta.UsuarioId == yo);
        }

        if (filtro.ClienteId is { } clienteId) detalles = detalles.Where(d => d.Venta.ClienteId == clienteId);
        if (filtro.ProductoId is { } productoId) detalles = detalles.Where(d => d.ProductoId == productoId);
        if (filtro.CategoriaId is { } categoriaId) detalles = detalles.Where(d => d.Producto.CategoriaId == categoriaId);

        // Agregación en memoria sobre 3 columnas: SQLite (pruebas) no suma decimales en SQL.
        var lineas = await detalles.Select(d => new { d.ProductoId, d.Cantidad, d.SubTotalLinea }).ToListAsync();
        var montoTotal = lineas.Sum(l => l.SubTotalLinea);

        // Los empates en unidades se desempatan por producto, para que el ranking sea determinista.
        var ranking = lineas
            .GroupBy(l => l.ProductoId)
            .Select(g => new { ProductoId = g.Key, Cantidad = g.Sum(l => l.Cantidad), Monto = g.Sum(l => l.SubTotalLinea) })
            .OrderByDescending(x => x.Cantidad).ThenByDescending(x => x.Monto).ThenBy(x => x.ProductoId)
            .Take(top)
            .ToList();

        var ids = ranking.Select(r => r.ProductoId).ToList();
        var productos = await _context.Productos.IgnoreQueryFilters().AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.CodigoSKU, p.Nombre, Categoria = p.Categoria.Nombre })
            .ToDictionaryAsync(p => p.Id);

        var filas = ranking
            .Select((r, i) => (object?[])[
                i + 1, productos[r.ProductoId].CodigoSKU, productos[r.ProductoId].Nombre, productos[r.ProductoId].Categoria,
                r.Cantidad, r.Monto, montoTotal == 0 ? 0m : r.Monto / montoTotal])
            .ToList();

        return new ReporteTabular
        {
            Titulo = "Productos más vendidos",
            Descripcion = $"Los {top} productos con más unidades vendidas; el porcentaje es sobre el total vendido en el período.",
            GeneradoEnUtc = DateTime.UtcNow,
            GeneradoPor = GeneradoPor,
            Alcance = AlcanceVentas,
            Filtros = await FiltrosAsync(desde, hasta, filtro.ClienteId, filtro.ProductoId, filtro.CategoriaId, ("Cantidad de productos", top.ToString(CultureInfo.InvariantCulture))),
            Columnas =
            [
                new("#", TipoColumna.Entero), new("SKU"), new("Producto"), new("Categoría"),
                new("Unidades", TipoColumna.Entero), new("Monto vendido", TipoColumna.Moneda), new("% del total", TipoColumna.Porcentaje)
            ],
            Grupos = [new GrupoReporte(null, filas, null)],
            TotalGeneral = ["Total del ranking", null, null, null, ranking.Sum(r => r.Cantidad), ranking.Sum(r => r.Monto), montoTotal == 0 ? 0m : ranking.Sum(r => r.Monto) / montoTotal],
            Grafico = ranking.Select(r => new PuntoGrafico(productos[r.ProductoId].CodigoSKU, r.Cantidad)).ToList(),
            TituloGrafico = "Unidades vendidas por producto"
        };
    }

    // ------------------------------------------------------------------------------------------------------
    // 4. Cuentas por cobrar
    // ------------------------------------------------------------------------------------------------------
    public async Task<ReporteTabular> CuentasPorCobrarAsync(ReporteCuentasPorCobrarFiltro filtro)
    {
        var hoy = HoraDominicana.Hoy();
        var query = _context.CuentasPorCobrar.IgnoreQueryFilters().AsNoTracking().Where(c => c.Factura.EstadoFactura != EstadoFactura.Anulada);

        if (filtro.Desde is { } desde) { var inicio = HoraDominicana.InicioUtc(desde); query = query.Where(c => c.Factura.FechaEmision >= inicio); }
        if (filtro.Hasta is { } hasta) { var fin = HoraDominicana.FinExclusivoUtc(hasta); query = query.Where(c => c.Factura.FechaEmision < fin); }
        if (filtro.ClienteId is { } clienteId) query = query.Where(c => c.ClienteId == clienteId);
        if (filtro.ProductoId is { } productoId) query = query.Where(c => c.Factura.Venta.Detalles.Any(d => d.ProductoId == productoId));

        // El estado "Vencida" se deriva de la fecha (no depende de que algún proceso haya actualizado la columna).
        query = filtro.Estado switch
        {
            EstadoCuenta.Saldada => query.Where(c => c.SaldoPendiente == 0),
            EstadoCuenta.Vencida => query.Where(c => c.SaldoPendiente > 0 && c.EstadoCuenta != EstadoCuenta.EnLitigio && c.FechaVencimiento < hoy),
            EstadoCuenta.AlDia => query.Where(c => c.SaldoPendiente > 0 && c.EstadoCuenta != EstadoCuenta.EnLitigio && c.FechaVencimiento >= hoy),
            EstadoCuenta.EnLitigio => query.Where(c => c.SaldoPendiente > 0 && c.EstadoCuenta == EstadoCuenta.EnLitigio),
            _ => query.Where(c => c.SaldoPendiente > 0)
        };

        var filas = await query
            .OrderBy(c => c.Cliente.NombreCompleto).ThenBy(c => c.FechaVencimiento).ThenBy(c => c.Id)
            .Take(MaximoFilasDetalle)
            .Select(c => new
            {
                Cliente = c.Cliente.NombreCompleto,
                Factura = c.Factura.NumeroFactura,
                c.Factura.NCF,
                Emision = c.Factura.FechaEmision,
                c.FechaVencimiento,
                c.MontoOriginal,
                c.SaldoPendiente,
                c.EstadoCuenta
            })
            .ToListAsync();

        var datos = filas.Select(f =>
        {
            var dias = FacturacionService.DiasVencida(f.SaldoPendiente, f.FechaVencimiento, hoy);
            var estado = f.SaldoPendiente == 0 ? "Saldada" : f.EstadoCuenta == EstadoCuenta.EnLitigio ? "En litigio" : dias > 0 ? "Vencida" : "Al día";
            return new { f.Cliente, f.Factura, NCF = f.NCF ?? "-", Emision = HoraDominicana.DesdeUtc(f.Emision), f.FechaVencimiento, Dias = dias, f.MontoOriginal, f.SaldoPendiente, Estado = estado };
        }).ToList();

        var grupos = datos
            .GroupBy(d => d.Cliente)
            .Select(g => new GrupoReporte(
                g.Key,
                g.Select(d => (object?[])[d.Factura, d.NCF, d.Emision, d.FechaVencimiento, d.Dias, d.MontoOriginal, d.SaldoPendiente, d.Estado]).ToList(),
                [$"Subtotal ({g.Count()})", null, null, null, null, g.Sum(d => d.MontoOriginal), g.Sum(d => d.SaldoPendiente), null]))
            .ToList();

        static string Tramo(int dias) => dias <= 0 ? "Al día" : dias <= 30 ? "1-30 días" : dias <= 60 ? "31-60 días" : dias <= 90 ? "61-90 días" : "Más de 90 días";
        string[] tramos = ["Al día", "1-30 días", "31-60 días", "61-90 días", "Más de 90 días"];
        var grafico = tramos
            .Select(t => new PuntoGrafico(t, datos.Where(d => Tramo(d.Dias) == t).Sum(d => d.SaldoPendiente)))
            .ToList();

        return new ReporteTabular
        {
            Titulo = "Cuentas por cobrar",
            Descripcion = "Saldos pendientes por cliente, con días de atraso y antigüedad de la deuda.",
            GeneradoEnUtc = DateTime.UtcNow,
            GeneradoPor = GeneradoPor,
            Filtros = await FiltrosAsync(filtro.Desde, filtro.Hasta, filtro.ClienteId, filtro.ProductoId, null,
                ("Estado", filtro.Estado switch { EstadoCuenta.AlDia => "Al día", EstadoCuenta.Vencida => "Vencida", EstadoCuenta.Saldada => "Saldada", EstadoCuenta.EnLitigio => "En litigio", _ => "Con saldo pendiente" })),
            Columnas =
            [
                new("Factura"), new("NCF"), new("Emisión", TipoColumna.Fecha), new("Vence", TipoColumna.Fecha), new("Días atraso", TipoColumna.Entero),
                new("Monto original", TipoColumna.Moneda), new("Saldo", TipoColumna.Moneda), new("Estado")
            ],
            Grupos = grupos,
            TotalGeneral = [$"Total general ({datos.Count})", null, null, null, null, datos.Sum(d => d.MontoOriginal), datos.Sum(d => d.SaldoPendiente), null],
            Grafico = grafico,
            TituloGrafico = "Saldo pendiente por antigüedad"
        };
    }

    // ------------------------------------------------------------------------------------------------------
    // 5. Antigüedad de saldos
    // ------------------------------------------------------------------------------------------------------
    public async Task<ReporteTabular> AntiguedadSaldosAsync(ReporteAntiguedadFiltro filtro)
    {
        var corte = filtro.FechaCorte ?? DateOnly.FromDateTime(HoraDominicana.Hoy());
        var fin = HoraDominicana.FinExclusivoUtc(corte);

        // No se excluyen las facturas anuladas: la nota de crédito que las anula es un abono con fecha, y Cartera ya
        // la descuenta desde ese día. Defecto de la revisión adversarial de la Parte 3: con el filtro por estado
        // actual, una fecha de corte anterior a la anulación perdía una deuda que en ese momento sí existía, y el
        // reporte no cuadraba con la antigüedad del estado de cuenta del mismo cliente al mismo corte.
        var query = _context.CuentasPorCobrar.IgnoreQueryFilters().AsNoTracking();
        if (filtro.ClienteId is { } clienteId) query = query.Where(c => c.ClienteId == clienteId);

        // Se recalcula el saldo a la fecha de corte: el saldo guardado es el de hoy, no el del día consultado.
        var cuentas = await Cartera.CargarAsync(_context, query, fin);
        var porCliente = cuentas
            .GroupBy(c => new { c.ClienteId, c.Cliente })
            .Select(g => new { g.Key.Cliente, Antiguedad = Cartera.Antiguedad(g, corte) })
            .Where(x => x.Antiguedad.Total > 0)
            .OrderByDescending(x => x.Antiguedad.Total)
            .ThenBy(x => x.Cliente)
            .ToList();

        var total = porCliente.Sum(x => x.Antiguedad.Total);
        var corriente = porCliente.Sum(x => x.Antiguedad.Corriente);
        var de1A30 = porCliente.Sum(x => x.Antiguedad.De1A30);
        var de31A60 = porCliente.Sum(x => x.Antiguedad.De31A60);
        var de61A90 = porCliente.Sum(x => x.Antiguedad.De61A90);
        var masDe90 = porCliente.Sum(x => x.Antiguedad.MasDe90);
        var litigio = porCliente.Sum(x => x.Antiguedad.EnLitigio);
        var vencido = de1A30 + de31A60 + de61A90 + masDe90;

        var filas = porCliente.Select(x =>
        {
            var a = x.Antiguedad;
            return (object?[])[x.Cliente, a.Corriente, a.De1A30, a.De31A60, a.De61A90, a.MasDe90, a.EnLitigio, a.Total,
                total == 0 ? 0m : a.Total / total];
        }).ToList();

        var clienteFiltro = filtro.ClienteId is { } cid
            ? await _context.Clientes.IgnoreQueryFilters().Where(c => c.Id == cid).Select(c => c.NombreCompleto).FirstOrDefaultAsync() ?? "Desconocido"
            : "Todos";

        return new ReporteTabular
        {
            Titulo = "Antigüedad de saldos",
            Descripcion = $"Saldo pendiente por cliente al {corte:dd/MM/yyyy}, repartido por días de atraso. El total incluye el saldo en litigio.",
            GeneradoEnUtc = DateTime.UtcNow,
            GeneradoPor = GeneradoPor,
            Filtros = [new("Fecha de corte", corte.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)), new("Cliente", clienteFiltro)],
            Resumen =
            [
                new("Cartera total", total.ToString("N2")),
                new("Vencido", vencido.ToString("N2")),
                new("Porcentaje vencido", total == 0 ? "0.0 %" : (vencido / total).ToString("P1", CultureInfo.GetCultureInfo("es-DO"))),
                new("En litigio", litigio.ToString("N2")),
                new("Clientes con saldo", porCliente.Count.ToString(CultureInfo.InvariantCulture))
            ],
            Columnas =
            [
                new("Cliente"), new("Corriente", TipoColumna.Moneda), new("1-30 días", TipoColumna.Moneda),
                new("31-60 días", TipoColumna.Moneda), new("61-90 días", TipoColumna.Moneda), new("Más de 90 días", TipoColumna.Moneda),
                new("En litigio", TipoColumna.Moneda), new("Total", TipoColumna.Moneda), new("% del total", TipoColumna.Porcentaje)
            ],
            Grupos = [new GrupoReporte(null, filas, null)],
            TotalGeneral = [$"Total general ({porCliente.Count} clientes)", corriente, de1A30, de31A60, de61A90, masDe90, litigio, total, total == 0 ? 0m : 1m],
            Grafico =
            [
                new PuntoGrafico("Corriente", corriente), new PuntoGrafico("1-30 días", de1A30),
                new PuntoGrafico("31-60 días", de31A60), new PuntoGrafico("61-90 días", de61A90),
                new PuntoGrafico("Más de 90 días", masDe90), new PuntoGrafico("En litigio", litigio)
            ],
            TituloGrafico = "Cartera por tramo de antigüedad"
        };
    }

    // ------------------------------------------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------------------------------------------
    private static (DateOnly Desde, DateOnly Hasta) RangoPorDefecto(ReporteFiltroBase filtro)
    {
        var hoy = DateOnly.FromDateTime(HoraDominicana.Hoy());
        var hasta = filtro.Hasta ?? hoy;
        var desde = filtro.Desde ?? new DateOnly(hasta.Year, hasta.Month, 1);
        return (desde, hasta);
    }

    private static string NombreMes(DateTime fecha) => $"{char.ToUpperInvariant(Meses[fecha.Month - 1][0])}{Meses[fecha.Month - 1][1..]} {fecha.Year}";

    private async Task<IReadOnlyList<FiltroAplicado>> FiltrosAsync(
        DateOnly? desde, DateOnly? hasta, int? clienteId, int? productoId, int? categoriaId, params (string Etiqueta, string Valor)[] adicionales)
    {
        var filtros = new List<FiltroAplicado>
        {
            new("Fecha inicial", desde?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "Sin límite"),
            new("Fecha final", hasta?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "Sin límite"),
            new("Cliente", clienteId is { } c ? await _context.Clientes.IgnoreQueryFilters().Where(x => x.Id == c).Select(x => x.NombreCompleto).FirstOrDefaultAsync() ?? "Desconocido" : "Todos"),
            new("Producto", productoId is { } p ? await _context.Productos.IgnoreQueryFilters().Where(x => x.Id == p).Select(x => x.Nombre).FirstOrDefaultAsync() ?? "Desconocido" : "Todos")
        };

        if (categoriaId is { } k)
        {
            filtros.Add(new("Categoría", await _context.Categorias.IgnoreQueryFilters().Where(x => x.Id == k).Select(x => x.Nombre).FirstOrDefaultAsync() ?? "Desconocida"));
        }

        filtros.AddRange(adicionales.Select(a => new FiltroAplicado(a.Etiqueta, a.Valor)));
        return filtros;
    }
}
