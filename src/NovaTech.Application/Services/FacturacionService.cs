using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class FacturacionService : IFacturacionService
{
    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;

    public FacturacionService(ApplicationDbContext context, IUsuarioActual usuario)
    {
        _context = context;
        _usuario = usuario;
    }

    private IQueryable<Factura> FacturasVisibles()
    {
        // IgnoreQueryFilters: una factura emitida no desaparece porque el cliente o el vendedor se desactivó.
        var query = _context.Facturas.IgnoreQueryFilters().AsNoTracking();
        if (MatrizPermisos.Tiene(_usuario.Rol, Permisos.VentasVerTodas)) return query;

        var id = _usuario.Id ?? -1;
        return query.Where(f => f.Venta.UsuarioId == id);
    }

    public async Task<ResultadoPaginado<FacturaListItemDto>> ListarFacturasAsync(FacturaFiltroViewModel filtro)
    {
        var query = FacturasVisibles();

        if (filtro.Desde is { } desde)
        {
            var inicio = HoraDominicana.InicioUtc(desde);
            query = query.Where(f => f.FechaEmision >= inicio);
        }

        if (filtro.Hasta is { } hasta)
        {
            var finExclusivo = HoraDominicana.FinExclusivoUtc(hasta);
            query = query.Where(f => f.FechaEmision < finExclusivo);
        }

        if (filtro.ClienteId is { } clienteId) query = query.Where(f => f.Venta.ClienteId == clienteId);
        if (filtro.Estado is { } estado) query = query.Where(f => f.EstadoFactura == estado);

        if (ConsultaListado.LimitarTermino(filtro.Busqueda)?.ToLower() is { } termino)
        {
            query = query.Where(f => f.NumeroFactura.ToLower().Contains(termino)
                                     || (f.NCF != null && f.NCF.ToLower().Contains(termino))
                                     || f.Venta.Cliente.NombreCompleto.ToLower().Contains(termino));
        }

        return await query
            .OrderByDescending(f => f.FechaEmision)
            .ThenByDescending(f => f.Id)
            .Select(f => new FacturaListItemDto(
                f.Id,
                f.NumeroFactura,
                f.NCF,
                f.FechaEmision,
                f.Venta.Cliente.NombreCompleto,
                f.Venta.Usuario.NombreCompleto,
                f.MetodoPago,
                f.EstadoFactura,
                f.MontoTotal))
            .PaginarAsync(filtro.Pagina, filtro.TamanoPagina);
    }

    public async Task<FacturaDetalleDto?> ObtenerFacturaAsync(int id)
    {
        var factura = await FacturasVisibles()
            .Where(f => f.Id == id)
            .Select(f => new
            {
                f.Id,
                f.NumeroFactura,
                f.NCF,
                f.FechaEmision,
                f.FechaVencimiento,
                f.MetodoPago,
                f.EstadoFactura,
                Cliente = f.Venta.Cliente.NombreCompleto,
                Documento = f.Venta.Cliente.NumeroDocumento,
                Direccion = f.Venta.Cliente.Direccion,
                Vendedor = f.Venta.Usuario.NombreCompleto,
                f.Venta.NumeroVenta,
                f.Venta.SubTotal,
                f.Venta.DescuentoTotal,
                f.Venta.ImpuestoTotal,
                f.MontoTotal,
                Saldo = f.CuentaPorCobrar != null ? (decimal?)f.CuentaPorCobrar.SaldoPendiente : null,
                Lineas = f.Venta.Detalles
                    .OrderBy(d => d.Id)
                    .Select(d => new VentaLineaDetalleDto(d.Producto.CodigoSKU, d.Producto.Nombre, d.Cantidad, d.PrecioUnitario, d.Descuento, d.SubTotalLinea))
                    .ToList()
            })
            .FirstOrDefaultAsync();

        return factura is null
            ? null
            : new FacturaDetalleDto(factura.Id, factura.NumeroFactura, factura.NCF, factura.FechaEmision, factura.FechaVencimiento,
                factura.MetodoPago, factura.EstadoFactura, factura.Cliente, factura.Documento, factura.Direccion, factura.Vendedor,
                factura.NumeroVenta, factura.SubTotal, factura.DescuentoTotal, factura.ImpuestoTotal, factura.MontoTotal, factura.Saldo, factura.Lineas);
    }

    public async Task<ResultadoPaginado<CuentaPorCobrarListItemDto>> ListarCuentasPorCobrarAsync(CuentaPorCobrarFiltroViewModel filtro)
    {
        await ActualizarEstadosAsync();

        var query = _context.CuentasPorCobrar.IgnoreQueryFilters().AsNoTracking().Where(c => c.Factura.EstadoFactura != EstadoFactura.Anulada);
        if (filtro.ClienteId is { } clienteId) query = query.Where(c => c.ClienteId == clienteId);
        if (filtro.Estado is { } estado) query = query.Where(c => c.EstadoCuenta == estado);

        var pagina = await query
            .OrderBy(c => c.SaldoPendiente == 0)
            .ThenBy(c => c.FechaVencimiento)
            .ThenBy(c => c.Id)
            .Select(c => new CuentaPorCobrarListItemDto(
                c.Id,
                c.FacturaId,
                c.Factura.NumeroFactura,
                c.Cliente.NombreCompleto,
                c.Factura.FechaEmision,
                c.FechaVencimiento,
                c.MontoOriginal,
                c.SaldoPendiente,
                c.EstadoCuenta,
                0,
                c.UltimoPago))
            .PaginarAsync(filtro.Pagina, filtro.TamanoPagina);

        var hoy = HoraDominicana.Hoy();
        return new ResultadoPaginado<CuentaPorCobrarListItemDto>
        {
            Items = pagina.Items.Select(c => c with { DiasVencida = DiasVencida(c.SaldoPendiente, c.FechaVencimiento, hoy) }).ToList(),
            TotalRegistros = pagina.TotalRegistros,
            PaginaActual = pagina.PaginaActual,
            TotalPaginas = pagina.TotalPaginas,
            TamanoPagina = pagina.TamanoPagina
        };
    }

    /// <summary>
    /// Pone al día los estados de las cuentas con una sola instrucción set-based (ExecuteUpdate): no hace falta
    /// cargar cada cuenta ni un proceso nocturno, porque el estado se corrige al consultar.
    /// </summary>
    private async Task ActualizarEstadosAsync()
    {
        var hoy = HoraDominicana.Hoy();
        await _context.CuentasPorCobrar
            .Where(c => c.SaldoPendiente > 0 && c.EstadoCuenta == EstadoCuenta.AlDia && c.FechaVencimiento < hoy)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.EstadoCuenta, EstadoCuenta.Vencida));
    }

    public async Task<ResultadoPago> RegistrarPagoAsync(PagoCuentaViewModel pago)
    {
        var monto = decimal.Round(pago.Monto, 2, MidpointRounding.AwayFromZero);
        if (monto <= 0) return new ResultadoPago(false, "El monto del pago debe ser mayor a 0.");

        var cuenta = await _context.CuentasPorCobrar
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.Id == pago.CuentaId)
            .Select(c => new { c.Id, c.FacturaId, c.SaldoPendiente, Factura = c.Factura.NumeroFactura })
            .FirstOrDefaultAsync();

        if (cuenta is null) return new ResultadoPago(false, "La cuenta por cobrar no existe.");
        if (cuenta.SaldoPendiente <= 0) return new ResultadoPago(false, "La cuenta ya está saldada.");
        if (monto > cuenta.SaldoPendiente) return new ResultadoPago(false, $"El pago excede el saldo pendiente ({cuenta.SaldoPendiente:N2}).");

        await using var transaccion = await _context.Database.BeginTransactionAsync();
        var ahora = DateTime.UtcNow;

        // UPDATE condicionado al saldo: si otro cobro llegó primero, esta instrucción no afecta ninguna fila.
        var filas = await _context.CuentasPorCobrar
            .Where(c => c.Id == cuenta.Id && c.SaldoPendiente >= monto)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.SaldoPendiente, c => c.SaldoPendiente - monto)
                .SetProperty(c => c.UltimoPago, ahora)
                .SetProperty(c => c.ModifiedAt, ahora)
                .SetProperty(c => c.ModifiedBy, _usuario.Nombre));

        if (filas == 0)
        {
            await transaccion.RollbackAsync();
            return new ResultadoPago(false, "El saldo cambió mientras se procesaba el pago. Revise la cuenta e intente de nuevo.");
        }

        var saldo = await _context.CuentasPorCobrar.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == cuenta.Id).Select(c => c.SaldoPendiente).SingleAsync();
        if (saldo == 0)
        {
            await _context.CuentasPorCobrar.Where(c => c.Id == cuenta.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.EstadoCuenta, EstadoCuenta.Saldada));
            await _context.Facturas.IgnoreQueryFilters().Where(f => f.Id == cuenta.FacturaId)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.EstadoFactura, EstadoFactura.Pagada));
        }

        _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "PagoRegistrado", nameof(CuentaPorCobrar), cuenta.Id.ToString(),
            $"Factura {cuenta.Factura}, pago {monto:N2}, saldo restante {saldo:N2}."));
        await _context.SaveChangesAsync();
        await transaccion.CommitAsync();

        return new ResultadoPago(true, saldo == 0 ? "Pago registrado. La cuenta quedó saldada." : $"Pago registrado. Saldo restante: {saldo:N2}.", saldo);
    }

    internal static int DiasVencida(decimal saldo, DateTime vencimiento, DateTime hoy) =>
        saldo > 0 && vencimiento.Date < hoy ? (hoy - vencimiento.Date).Days : 0;
}
