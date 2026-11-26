using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

/// <summary>
/// Cuadre (arqueo) de caja de un día: todo lo que entró por caja, separado por método de pago y por cajero, para
/// compararlo con el efectivo, los vouchers de tarjeta y las transferencias que el cajero entrega al cierre.
/// <para>
/// Entran las ventas de contado (la factura misma es el ingreso) y los cobros de cuentas por cobrar (sus recibos).
/// Una venta de contado se cuenta aunque después se anule con una nota de crédito: el dinero sí entró ese día, y la
/// devolución aparece en la sección de notas de crédito del día en que se emitió.
/// </para>
/// <para>
/// // DECISIÓN DEL EQUIPO: el neto de caja resta solo la parte de las notas de crédito que se devuelve al cliente
/// (<c>SaldoAFavor</c>: lo que el cliente ya había pagado). La parte que se aplica a una cuenta por cobrar no mueve
/// dinero, solo rebaja la deuda, así que se informa pero no se resta.
/// </para>
/// </summary>
public class CuadreCajaService : ICuadreCajaService
{
    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;

    public CuadreCajaService(ApplicationDbContext context, IUsuarioActual usuario)
    {
        _context = context;
        _usuario = usuario;
    }

    private static readonly MetodoPago[] MetodosDeCaja = [MetodoPago.Efectivo, MetodoPago.Tarjeta, MetodoPago.Transferencia];

    public async Task<CuadreCajaDto> ObtenerAsync(DateOnly? fecha, int? usuarioId)
    {
        var dia = fecha ?? DateOnly.FromDateTime(HoraDominicana.Hoy());
        var inicio = HoraDominicana.InicioUtc(dia);
        var fin = HoraDominicana.FinExclusivoUtc(dia);

        // Quien no ve todas las ventas (por ejemplo, un cajero con un rol propio) solo cuadra su propia caja.
        if (!MatrizPermisos.Tiene(_usuario.Rol, Permisos.VentasVerTodas)) usuarioId = _usuario.Id ?? -1;

        var contado = await _context.Facturas.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.FechaEmision >= inicio && f.FechaEmision < fin && f.MetodoPago != MetodoPago.Credito)
            .Where(f => usuarioId == null || (f.UsuarioEmisorId ?? f.Venta.UsuarioId) == usuarioId)
            .Select(f => new
            {
                f.Id,
                f.FechaEmision,
                f.NumeroFactura,
                f.NCF,
                Cliente = f.Venta.Cliente.NombreCompleto,
                UsuarioId = f.UsuarioEmisorId ?? f.Venta.UsuarioId,
                Cajero = f.UsuarioEmisor != null ? f.UsuarioEmisor.NombreCompleto : f.Venta.Usuario.NombreCompleto,
                f.MetodoPago,
                f.MontoTotal
            })
            .ToListAsync();

        // IgnoreQueryFilters: el cobro no puede desaparecer del cuadre porque después se desactive el cliente.
        // Las otras dos consultas del método (contado y notas) ya lo hacen por la misma razón.
        var cobros = await _context.Pagos.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Fecha >= inicio && p.Fecha < fin)
            .Where(p => usuarioId == null || p.UsuarioId == usuarioId)
            .Select(p => new { p.Id, p.Fecha, p.NumeroRecibo, p.Referencia, p.CuentaPorCobrar.FacturaId, Factura = p.CuentaPorCobrar.Factura.NumeroFactura, Cliente = p.CuentaPorCobrar.Cliente.NombreCompleto, p.UsuarioId, p.CreatedBy, p.MetodoPago, p.Monto })
            .ToListAsync();

        var notas = await _context.NotasCredito.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.Fecha >= inicio && n.Fecha < fin)
            .Where(n => usuarioId == null || n.UsuarioId == usuarioId)
            .Select(n => new { n.Id, n.Fecha, n.NumeroNota, n.NCF, Factura = n.Factura.NumeroFactura, Cliente = n.Factura.Venta.Cliente.NombreCompleto, Cajero = n.Usuario.NombreCompleto, n.Monto, n.SaldoAFavor })
            .ToListAsync();

        var idsCajeros = cobros.Where(c => c.UsuarioId != null).Select(c => c.UsuarioId!.Value).Distinct().ToList();
        var nombres = await _context.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .Where(u => idsCajeros.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.NombreCompleto);

        var ingresos = contado
            .Select(f => new IngresoCajaDto(HoraDominicana.DesdeUtc(f.FechaEmision), TipoIngresoCaja.VentaContado, f.NumeroFactura, f.NCF,
                f.Cliente, f.UsuarioId, f.Cajero, f.MetodoPago, f.MontoTotal, f.Id, null))
            .Concat(cobros.Select(p => new IngresoCajaDto(HoraDominicana.DesdeUtc(p.Fecha), TipoIngresoCaja.CobroCuenta, p.NumeroRecibo ?? $"S/N-{p.Id}",
                $"Abono a {p.Factura}{(p.Referencia is null ? "" : $", ref. {p.Referencia}")}", p.Cliente, p.UsuarioId ?? 0,
                p.UsuarioId is { } u && nombres.TryGetValue(u, out var n) ? n : p.CreatedBy ?? "Sin cajero", p.MetodoPago, p.Monto, p.FacturaId, p.Id)))
            .OrderBy(i => i.Hora).ThenBy(i => i.Documento, StringComparer.Ordinal)
            .ToList();

        var notasCaja = notas
            .OrderBy(n => n.Fecha).ThenBy(n => n.Id)
            .Select(n => new NotaCajaDto(HoraDominicana.DesdeUtc(n.Fecha), n.Id, n.NumeroNota, n.NCF, n.Factura, n.Cliente, n.Cajero, n.Monto, n.Monto - n.SaldoAFavor, n.SaldoAFavor))
            .ToList();

        var cajeros = await _context.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .OrderBy(u => u.NombreCompleto)
            .Select(u => new OpcionCajero(u.Id, u.NombreCompleto))
            .ToListAsync();

        return new CuadreCajaDto
        {
            Fecha = dia,
            UsuarioId = usuarioId,
            Cajero = usuarioId is { } id ? cajeros.FirstOrDefault(c => c.Id == id)?.Nombre : null,
            Ingresos = ingresos,
            Notas = notasCaja,
            PorMetodo = MetodosDeCaja
                .Select(m => new TotalCajaDto(m.Texto(), ingresos.Count(i => i.Metodo == m), ingresos.Where(i => i.Metodo == m).Sum(i => i.Monto)))
                .ToList(),
            PorCajero = ingresos
                .GroupBy(i => i.Cajero)
                .Select(g => new TotalCajaDto(g.Key, g.Count(), g.Sum(i => i.Monto)))
                .OrderByDescending(t => t.Monto).ThenBy(t => t.Concepto, StringComparer.CurrentCulture)
                .ToList(),
            Cajeros = MatrizPermisos.Tiene(_usuario.Rol, Permisos.VentasVerTodas) ? cajeros : cajeros.Where(c => c.Id == _usuario.Id).ToList(),
            GeneradoEnUtc = DateTime.UtcNow,
            GeneradoPor = string.IsNullOrWhiteSpace(_usuario.Nombre) ? "Sistema" : _usuario.Nombre
        };
    }

    /// <summary>El cuadre como reporte tabular, para el PDF del exportador común: un grupo por método de pago y las notas de crédito.</summary>
    public static ReporteTabular ComoReporte(CuadreCajaDto c)
    {
        var grupos = MetodosDeCaja
            .Select(m => (Metodo: m, Filas: c.Ingresos.Where(i => i.Metodo == m).ToList()))
            .Where(g => g.Filas.Count > 0)
            .Select(g => new GrupoReporte(
                g.Metodo.Texto(),
                g.Filas.Select(i => (object?[])[i.Hora.ToString("HH:mm"), i.Tipo.Texto(), i.Documento, i.Referencia, i.Cliente, i.Cajero, i.Monto]).ToList(),
                [$"Subtotal {g.Metodo.Texto().ToLowerInvariant()} ({g.Filas.Count})", null, null, null, null, null, g.Filas.Sum(i => i.Monto)]))
            .ToList();

        if (c.Notas.Count > 0)
        {
            grupos.Add(new GrupoReporte(
                "Notas de crédito del día (devolución al cliente)",
                c.Notas.Select(n => (object?[])[n.Hora.ToString("HH:mm"), "Nota de crédito", n.NumeroNota,
                    $"{n.Ncf} sobre {n.NumeroFactura}; {n.Monto:N2} (aplicado a CxC {n.AplicadoACuenta:N2})", n.Cliente, n.Cajero, -n.Devolucion]).ToList(),
                [$"Devoluciones ({c.Notas.Count})", null, null, null, null, null, -c.TotalDevoluciones]));
        }

        return new ReporteTabular
        {
            Titulo = "Cuadre de caja",
            Descripcion = "Ventas de contado y cobros de cuentas por cobrar del día, por método de pago, con las notas de crédito y el neto en caja.",
            GeneradoEnUtc = c.GeneradoEnUtc,
            GeneradoPor = c.GeneradoPor,
            Filtros = [new("Fecha", c.Fecha.ToString("dd/MM/yyyy")), new("Cajero", c.Cajero ?? "Todos")],
            Resumen = c.PorMetodo.Select(m => new FiltroAplicado(m.Concepto, $"{m.Monto:N2} ({m.Cantidad})"))
                .Concat(c.PorCajero.Select(p => new FiltroAplicado($"Cajero: {p.Concepto}", $"{p.Monto:N2} ({p.Cantidad})")))
                .Concat(
                [
                    new("Ventas de contado", c.TotalVentasContado.ToString("N2")),
                    new("Cobros de CxC", c.TotalCobrosCuenta.ToString("N2")),
                    new("Total cobrado", $"{c.TotalCobrado:N2} ({c.CantidadDocumentos} documentos)"),
                    new("Notas de crédito", $"{c.TotalNotas:N2} ({c.Notas.Count}); devoluciones {c.TotalDevoluciones:N2}"),
                    new("Neto en caja", c.Neto.ToString("N2"))
                ])
                .ToList(),
            Columnas = [new("Hora"), new("Tipo"), new("Documento"), new("Detalle"), new("Cliente"), new("Cajero"), new("Monto", TipoColumna.Moneda)],
            Grupos = grupos,
            TotalGeneral = ["Neto en caja", null, null, null, null, null, c.Neto]
        };
    }
}
