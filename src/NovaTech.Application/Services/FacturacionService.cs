using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Ecf;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Options;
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
    private readonly FacturacionOptions _facturacion;
    private readonly EcfOptions _ecf;

    public FacturacionService(ApplicationDbContext context, IUsuarioActual usuario, IOptions<FacturacionOptions> facturacion, IOptions<EcfOptions> ecf)
    {
        _context = context;
        _usuario = usuario;
        _facturacion = facturacion.Value;
        _ecf = ecf.Value;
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
                f.MontoTotal,
                f.Comprobantes.OrderByDescending(c => c.Id).Select(c => (EstadoDgii?)c.EstadoDgii).FirstOrDefault()))
            .PaginarAsync(filtro.Pagina, filtro.TamanoPagina);
    }

    public async Task<FacturaDetalleDto?> ObtenerFacturaAsync(int id)
    {
        var factura = await FacturasVisibles()
            .Include(f => f.Venta).ThenInclude(v => v.Detalles).ThenInclude(d => d.Producto)
            .Include(f => f.Venta).ThenInclude(v => v.Cliente)
            .Include(f => f.Venta).ThenInclude(v => v.Usuario)
            .Include(f => f.CuentaPorCobrar!).ThenInclude(c => c.Pagos)
            .Include(f => f.Comprobantes)
            .Include(f => f.NotasCredito)
            .AsSplitQuery()
            .FirstOrDefaultAsync(f => f.Id == id);
        if (factura is null) return null;

        var venta = factura.Venta;
        var historial = factura.Comprobantes.OrderByDescending(c => c.Id).ToList();
        var vigente = historial.FirstOrDefault();
        var fecha = HoraDominicana.DesdeUtc(factura.FechaEmision);
        var esCredito = factura.MetodoPago == MetodoPago.Credito;
        var url = vigente is null
            ? null
            : GeneradorQr.UrlConsulta(new DatosTimbre(_ecf.Emisor.Rnc, venta.Cliente.NumeroDocumento, vigente.ENcf, DateOnly.FromDateTime(fecha),
                factura.MontoTotal, vigente.FechaFirma, vigente.CodigoSeguridad, vigente.EsResumen));

        var documento = new DocumentoFiscalDto
        {
            Titulo = vigente?.TipoEcf.Texto() ?? "Factura",
            NumeroInterno = factura.NumeroFactura,
            ENcf = factura.NCF,
            VencimientoSecuencia = vigente is { TipoEcf: TipoEcf.CreditoFiscal } ? vigente.FechaVencimientoSecuencia : null,
            FechaEmision = fecha,
            Emisor = _ecf.Emisor,
            Cliente = CalculoVenta.NombreFiscal(venta.Cliente),
            DocumentoCliente = venta.Cliente.NumeroDocumento,
            DireccionCliente = venta.Cliente.Direccion,
            Condicion = CalculoVenta.Condicion(factura.MetodoPago, (factura.FechaVencimiento.Date - fecha.Date).Days),
            FechaVencimientoPago = esCredito ? factura.FechaVencimiento : null,
            Vendedor = venta.Usuario.NombreCompleto,
            Lineas = CalculoVenta.LineasDocumento(venta.Detalles, _facturacion.TasaItbis),
            SubTotal = venta.SubTotal,
            DescuentoTotal = venta.DescuentoTotal,
            TasaItbis = _facturacion.TasaItbis,
            Itbis = venta.ImpuestoTotal,
            Total = factura.MontoTotal,
            CodigoSeguridad = vigente?.CodigoSeguridad,
            FechaFirma = vigente?.FechaFirma,
            EstadoDgii = vigente?.EstadoDgii,
            UrlConsulta = url,
            QrPng = url is null ? null : GeneradorQr.Png(url),
            EsHistorico = vigente is null
        };

        return new FacturaDetalleDto(
            factura.Id,
            venta.Id,
            venta.NumeroVenta,
            factura.NumeroFactura,
            factura.NCF,
            factura.EstadoFactura,
            factura.MetodoPago,
            factura.MontoTotal,
            factura.CuentaPorCobrar?.SaldoPendiente,
            vigente is null ? null : ADto(vigente),
            historial.Select(ADto).ToList(),
            (factura.CuentaPorCobrar?.Pagos ?? []).OrderBy(p => p.Fecha).ThenBy(p => p.Id)
                .Select(p => new PagoDto(p.Fecha, p.Monto, p.MetodoPago, p.Referencia, p.CreatedBy)).ToList(),
            factura.NotasCredito.OrderBy(n => n.Id)
                .Select(n => new NotaCreditoResumenDto(n.Id, n.NumeroNota, n.NCF, n.Fecha, n.Monto, n.EsTotal, n.Motivo)).ToList(),
            documento);
    }

    internal static ComprobanteDto ADto(ComprobanteElectronico c) =>
        new(c.Id, c.TipoEcf, c.ENcf, c.EstadoDgii, c.TrackId, c.MensajeDgii, c.FechaFirma, c.EsResumen);

    /// <summary>XML firmado del comprobante vigente de la factura, con el mismo alcance por usuario que la consulta.</summary>
    public async Task<ArchivoXml?> ObtenerXmlAsync(int id) =>
        await FacturasVisibles()
            .Where(f => f.Id == id)
            .SelectMany(f => f.Comprobantes)
            .OrderByDescending(c => c.Id)
            .Select(c => new ArchivoXml(c.ENcf + ".xml", c.XmlFirmado))
            .FirstOrDefaultAsync();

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
        if (pago.MetodoPago == MetodoPago.Credito) return new ResultadoPago(false, "Un cobro no puede registrarse con método de pago Crédito.");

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

        var referencia = string.IsNullOrWhiteSpace(pago.Referencia) ? null : pago.Referencia.Trim();
        _context.Pagos.Add(new Pago { CuentaPorCobrarId = cuenta.Id, Fecha = ahora, Monto = monto, MetodoPago = pago.MetodoPago, Referencia = referencia, UsuarioId = _usuario.Id });
        _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "PagoRegistrado", nameof(CuentaPorCobrar), cuenta.Id.ToString(),
            $"Factura {cuenta.Factura}, pago {monto:N2} ({pago.MetodoPago}{(referencia is null ? "" : $", ref. {referencia}")}), saldo restante {saldo:N2}."));
        await _context.SaveChangesAsync();
        await transaccion.CommitAsync();

        return new ResultadoPago(true, saldo == 0 ? "Pago registrado. La cuenta quedó saldada." : $"Pago registrado. Saldo restante: {saldo:N2}.", saldo);
    }

    internal static int DiasVencida(decimal saldo, DateTime vencimiento, DateTime hoy) =>
        saldo > 0 && vencimiento.Date < hoy ? (hoy - vencimiento.Date).Days : 0;
}
