using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Options;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

/// <summary>
/// Estado de cuenta del cliente, como el que envía cualquier sistema contable: balance inicial, los documentos del
/// período en orden cronológico con saldo corrido, el balance final y la antigüedad de lo adeudado.
/// <para>
/// // DECISIÓN DEL EQUIPO: se incluyen también las facturas de contado, como cargo y abono el mismo día (neto cero).
/// Así el estado de cuenta es el historial completo de documentos fiscales del cliente y una nota de crédito sobre una
/// venta de contado aparece junto a la factura que corrige. El balance final es lo que el cliente debe; si es negativo,
/// es un saldo a su favor (notas de crédito sobre facturas ya pagadas).
/// </para>
/// </summary>
public class EstadoCuentaService : IEstadoCuentaService
{
    /// <summary>Período por defecto: el mes en curso y los dos anteriores.</summary>
    public const int MesesPorDefecto = 3;

    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;
    private readonly EcfOptions _ecf;

    public EstadoCuentaService(ApplicationDbContext context, IUsuarioActual usuario, IOptions<EcfOptions> ecf)
    {
        _context = context;
        _usuario = usuario;
        _ecf = ecf.Value;
    }

    private bool VeTodo => MatrizPermisos.Tiene(_usuario.Rol, Permisos.VentasVerTodas);

    private string GeneradoPor => string.IsNullOrWhiteSpace(_usuario.Nombre) ? "Sistema" : _usuario.Nombre;

    public async Task<EstadoCuentaDto?> ObtenerAsync(int clienteId, DateOnly? desde, DateOnly? hasta)
    {
        var cliente = await _context.Clientes.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(c => c.Id == clienteId);
        if (cliente is null) return null;

        var hoy = DateOnly.FromDateTime(HoraDominicana.Hoy());
        var fin = hasta ?? hoy;
        var inicio = desde ?? new DateOnly(fin.Year, fin.Month, 1).AddMonths(-(MesesPorDefecto - 1));
        if (inicio > fin) (inicio, fin) = (fin, inicio);
        var inicioUtc = HoraDominicana.InicioUtc(inicio);
        var finUtc = HoraDominicana.FinExclusivoUtc(fin);

        // Alcance: un vendedor solo ve las facturas de sus ventas (mismo criterio que el listado de facturas).
        var facturasQuery = _context.Facturas.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.Venta.ClienteId == clienteId && f.FechaEmision < finUtc);
        if (!VeTodo)
        {
            var yo = _usuario.Id ?? -1;
            facturasQuery = facturasQuery.Where(f => f.Venta.UsuarioId == yo);
        }

        var facturas = await facturasQuery
            .Select(f => new { f.Id, f.NumeroFactura, f.NCF, f.FechaEmision, f.FechaVencimiento, f.MontoTotal, f.MetodoPago })
            .ToListAsync();
        var ids = facturas.Select(f => f.Id).ToList();

        var pagos = await _context.Pagos.AsNoTracking()
            .Where(p => ids.Contains(p.CuentaPorCobrar.FacturaId) && p.Fecha < finUtc)
            .Select(p => new { p.Id, p.NumeroRecibo, p.Fecha, p.Monto, p.MetodoPago, p.Referencia, p.CuentaPorCobrar.FacturaId })
            .ToListAsync();
        var notas = await _context.NotasCredito.IgnoreQueryFilters().AsNoTracking()
            .Where(n => ids.Contains(n.FacturaId) && n.Fecha < finUtc)
            .Select(n => new { n.Id, n.NumeroNota, n.NCF, n.Fecha, n.Monto, n.SaldoAFavor, n.EsTotal, n.FacturaId })
            .ToListAsync();
        var numeroFactura = facturas.ToDictionary(f => f.Id, f => f.NumeroFactura);

        // Orden contable: por fecha y, a igual fecha, primero el cargo y después los abonos que lo cancelan.
        var movimientos = facturas
            .SelectMany(f => f.MetodoPago == MetodoPago.Credito
                ? new[] { Movimiento(f.FechaEmision, 0, TipoMovimientoCuenta.Factura, f.NumeroFactura, f.NCF, $"Factura a crédito, vence {f.FechaVencimiento:dd/MM/yyyy}", f.MontoTotal, 0m, f.Id) }
                : new[]
                {
                    Movimiento(f.FechaEmision, 0, TipoMovimientoCuenta.Factura, f.NumeroFactura, f.NCF, "Factura de contado", f.MontoTotal, 0m, f.Id),
                    Movimiento(f.FechaEmision, 1, TipoMovimientoCuenta.PagoContado, f.NumeroFactura, f.NCF, $"Pagada al contado ({f.MetodoPago.Texto()})", 0m, f.MontoTotal, f.Id)
                })
            .Concat(pagos.Select(p => Movimiento(p.Fecha, 2, TipoMovimientoCuenta.Recibo, p.NumeroRecibo ?? $"S/N-{p.Id}", null,
                $"Abono a {numeroFactura[p.FacturaId]} ({p.MetodoPago.Texto()}{(p.Referencia is null ? "" : $", ref. {p.Referencia}")})", 0m, p.Monto, p.FacturaId, pagoId: p.Id)))
            .Concat(notas.Select(n => Movimiento(n.Fecha, 3, TipoMovimientoCuenta.NotaCredito, n.NumeroNota, n.NCF,
                $"{(n.EsTotal ? "Anula" : "Corrige")} {numeroFactura[n.FacturaId]}{(n.SaldoAFavor > 0 ? $"; {n.SaldoAFavor:N2} a favor del cliente" : "")}", 0m, n.Monto, n.FacturaId, notaId: n.Id)))
            .OrderBy(m => m.FechaUtc).ThenBy(m => m.Orden).ThenBy(m => m.FacturaId).ThenBy(m => m.Documento, StringComparer.Ordinal)
            .ToList();

        var anteriores = movimientos.Where(m => m.FechaUtc < inicioUtc).ToList();
        var balanceInicial = anteriores.Sum(m => m.Cargo - m.Abono);
        var saldo = balanceInicial;
        var periodo = new List<MovimientoCuentaDto>();
        foreach (var m in movimientos.Where(m => m.FechaUtc >= inicioUtc))
        {
            saldo += m.Cargo - m.Abono;
            periodo.Add(new MovimientoCuentaDto(HoraDominicana.DesdeUtc(m.FechaUtc), m.Tipo, m.Documento, m.Ncf, m.Concepto, m.Cargo, m.Abono, saldo,
                m.FacturaId, m.PagoId, m.NotaId));
        }

        var cuentas = await Cartera.CargarAsync(_context,
            _context.CuentasPorCobrar.IgnoreQueryFilters().AsNoTracking().Where(c => ids.Contains(c.FacturaId)), finUtc);

        return new EstadoCuentaDto
        {
            ClienteId = cliente.Id,
            Cliente = CalculoVenta.NombreFiscal(cliente),
            Documento = cliente.NumeroDocumento,
            TipoDocumento = cliente.TipoDocumento,
            Direccion = cliente.Direccion,
            Email = cliente.Email,
            Telefono = cliente.Telefono,
            LimiteCredito = cliente.LimiteCredito,
            Emisor = _ecf.Emisor,
            Desde = inicio,
            Hasta = fin,
            BalanceInicial = balanceInicial,
            Movimientos = periodo,
            Antiguedad = Cartera.Antiguedad(cuentas, fin),
            SaldoAFavor = notas.Sum(n => n.SaldoAFavor),
            Alcance = VeTodo ? null : $"Solo las facturas registradas por {GeneradoPor}",
            GeneradoEnUtc = DateTime.UtcNow,
            GeneradoPor = GeneradoPor
        };
    }

    private sealed record Fila(DateTime FechaUtc, int Orden, TipoMovimientoCuenta Tipo, string Documento, string? Ncf, string Concepto,
        decimal Cargo, decimal Abono, int FacturaId, int? PagoId, int? NotaId);

    private static Fila Movimiento(DateTime fechaUtc, int orden, TipoMovimientoCuenta tipo, string documento, string? ncf, string concepto,
        decimal cargo, decimal abono, int facturaId, int? pagoId = null, int? notaId = null) =>
        new(fechaUtc, orden, tipo, documento, ncf, concepto, cargo, abono, facturaId, pagoId, notaId);

    /// <summary>El mismo estado de cuenta como reporte tabular, para exportarlo a Excel con el exportador común.</summary>
    public static ReporteTabular ComoReporte(EstadoCuentaDto e)
    {
        var a = e.Antiguedad;
        return new ReporteTabular
        {
            Titulo = "Estado de cuenta",
            Descripcion = $"{e.Cliente} ({e.Documento}). Movimientos del {e.Desde:dd/MM/yyyy} al {e.Hasta:dd/MM/yyyy}, con saldo corrido.",
            GeneradoEnUtc = e.GeneradoEnUtc,
            GeneradoPor = e.GeneradoPor,
            Alcance = e.Alcance,
            Filtros =
            [
                new("Cliente", e.Cliente),
                new("RNC / Cédula", e.Documento),
                new("Fecha inicial", e.Desde.ToString("dd/MM/yyyy")),
                new("Fecha final", e.Hasta.ToString("dd/MM/yyyy"))
            ],
            Resumen =
            [
                new("Balance inicial", e.BalanceInicial.ToString("N2")),
                new("Cargos del período", e.TotalCargos.ToString("N2")),
                new("Abonos del período", e.TotalAbonos.ToString("N2")),
                new("Balance final", e.BalanceFinal.ToString("N2")),
                new("Corriente", a.Corriente.ToString("N2")),
                new("1-30 días", a.De1A30.ToString("N2")),
                new("31-60 días", a.De31A60.ToString("N2")),
                new("61-90 días", a.De61A90.ToString("N2")),
                new("Más de 90 días", a.MasDe90.ToString("N2")),
                new("En litigio", a.EnLitigio.ToString("N2"))
            ],
            Columnas =
            [
                new("Fecha", TipoColumna.Fecha), new("Documento"), new("NCF"), new("Tipo"), new("Concepto"),
                new("Cargo", TipoColumna.Moneda), new("Abono", TipoColumna.Moneda), new("Saldo", TipoColumna.Moneda)
            ],
            Grupos =
            [
                new GrupoReporte(null,
                    e.Movimientos.Select(m => (object?[])[m.Fecha, m.Documento, m.Ncf ?? "-", m.Tipo.Texto(), m.Concepto,
                        m.Cargo == 0 ? null : m.Cargo, m.Abono == 0 ? null : m.Abono, m.Saldo]).Prepend(
                        [null, null, null, null, "Balance inicial", null, null, e.BalanceInicial]).ToList(),
                    null)
            ],
            TotalGeneral = [$"Totales ({e.Movimientos.Count} movimientos)", null, null, null, "Balance final", e.TotalCargos, e.TotalAbonos, e.BalanceFinal]
        };
    }
}
