using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

/// <summary>
/// Reconstrucción de la cartera a una fecha. El saldo de una cuenta a una fecha pasada no está guardado en ningún
/// lado: se obtiene restando al monto original los cobros y la parte de las notas de crédito aplicada hasta ese día.
/// A la fecha de hoy el resultado coincide al centavo con <see cref="CuentaPorCobrar.SaldoPendiente"/>, porque cada
/// cobro rebaja exactamente su monto y cada nota rebaja <c>Monto − SaldoAFavor</c> (lo que no pudo aplicarse).
/// La comparten la antigüedad de saldos, el estado de cuenta y los indicadores, para que den las mismas cifras.
/// </summary>
internal static class Cartera
{
    internal sealed record Abono(DateTime FechaUtc, decimal Monto);

    internal sealed record Cuenta(
        int CuentaId,
        int FacturaId,
        int ClienteId,
        string Cliente,
        string NumeroFactura,
        string? Ncf,
        DateTime EmisionUtc,
        DateTime Vencimiento,
        decimal MontoOriginal,
        decimal SaldoActual,
        EstadoCuenta Estado,
        IReadOnlyList<Abono> Abonos)
    {
        /// <summary>Saldo al cierre del día cuyo final exclusivo (UTC) se indica.</summary>
        public decimal SaldoAl(DateTime finExclusivoUtc) =>
            EmisionUtc >= finExclusivoUtc ? 0m : MontoOriginal - Abonos.Where(a => a.FechaUtc < finExclusivoUtc).Sum(a => a.Monto);
    }

    /// <summary>Carga las cuentas emitidas antes del límite, con sus cobros y notas. La suma se hace en memoria (SQLite).</summary>
    public static async Task<List<Cuenta>> CargarAsync(ApplicationDbContext context, IQueryable<CuentaPorCobrar> cuentas, DateTime finExclusivoUtc)
    {
        var filas = await cuentas
            .Where(c => c.Factura.FechaEmision < finExclusivoUtc)
            .Select(c => new
            {
                c.Id,
                c.FacturaId,
                c.ClienteId,
                Cliente = c.Cliente.NombreCompleto,
                c.Factura.NumeroFactura,
                c.Factura.NCF,
                c.Factura.FechaEmision,
                c.FechaVencimiento,
                c.MontoOriginal,
                c.SaldoPendiente,
                c.EstadoCuenta
            })
            .ToListAsync();

        var ids = filas.Select(f => f.Id).ToList();
        var facturas = filas.Select(f => f.FacturaId).ToList();
        var pagos = (await context.Pagos.AsNoTracking()
                .Where(p => ids.Contains(p.CuentaPorCobrarId))
                .Select(p => new { p.CuentaPorCobrarId, p.Fecha, p.Monto })
                .ToListAsync())
            .ToLookup(p => p.CuentaPorCobrarId, p => new Abono(p.Fecha, p.Monto));
        var notas = (await context.NotasCredito.IgnoreQueryFilters().AsNoTracking()
                .Where(n => facturas.Contains(n.FacturaId))
                .Select(n => new { n.FacturaId, n.Fecha, n.Monto, n.SaldoAFavor })
                .ToListAsync())
            .ToLookup(n => n.FacturaId, n => new Abono(n.Fecha, n.Monto - n.SaldoAFavor));

        return filas
            .Select(f => new Cuenta(f.Id, f.FacturaId, f.ClienteId, f.Cliente, f.NumeroFactura, f.NCF, f.FechaEmision, f.FechaVencimiento,
                f.MontoOriginal, f.SaldoPendiente, f.EstadoCuenta,
                pagos[f.Id].Concat(notas[f.FacturaId]).Where(a => a.Monto != 0).ToList()))
            .ToList();
    }

    /// <summary>Reparte el saldo de las cuentas por tramo de atraso a la fecha de corte.</summary>
    public static AntiguedadDto Antiguedad(IEnumerable<Cuenta> cuentas, DateOnly corte)
    {
        var fin = HoraDominicana.FinExclusivoUtc(corte);
        var dia = corte.ToDateTime(TimeOnly.MinValue);
        decimal corriente = 0, d30 = 0, d60 = 0, d90 = 0, mas = 0, litigio = 0;

        foreach (var cuenta in cuentas)
        {
            var saldo = cuenta.SaldoAl(fin);
            if (saldo <= 0) continue;

            if (cuenta.Estado == EstadoCuenta.EnLitigio)
            {
                litigio += saldo;
                continue;
            }

            switch (PoliticaCobranza.Tramo(PoliticaCobranza.DiasVencida(saldo, cuenta.Vencimiento, dia)))
            {
                case TramoAntiguedad.Corriente: corriente += saldo; break;
                case TramoAntiguedad.De1A30: d30 += saldo; break;
                case TramoAntiguedad.De31A60: d60 += saldo; break;
                case TramoAntiguedad.De61A90: d90 += saldo; break;
                default: mas += saldo; break;
            }
        }

        return new AntiguedadDto(corriente, d30, d60, d90, mas, litigio);
    }
}
