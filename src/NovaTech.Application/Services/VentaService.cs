using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Options;
using NovaTech.Application.Validation;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class VentaService : IVentaService
{
    private const int IntentosNumeracion = 3;

    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;
    private readonly FacturacionOptions _opciones;

    public VentaService(ApplicationDbContext context, IUsuarioActual usuario, IOptions<FacturacionOptions> opciones)
    {
        _context = context;
        _usuario = usuario;
        _opciones = opciones.Value;
    }

    public async Task<FormularioVentaDto> ObtenerFormularioAsync()
    {
        var hoy = HoraDominicana.Hoy();

        // La suma de decimales se hace en memoria: SQLite (pruebas) no la admite en SQL y son pocas cuentas abiertas.
        var abiertas = await _context.CuentasPorCobrar
            .AsNoTracking()
            .Where(c => c.SaldoPendiente > 0)
            .Select(c => new { c.ClienteId, c.SaldoPendiente, c.FechaVencimiento })
            .ToListAsync();
        var saldos = abiertas
            .GroupBy(c => c.ClienteId)
            .ToDictionary(g => g.Key, g => new { Saldo = g.Sum(c => c.SaldoPendiente), Vencidas = g.Any(c => c.FechaVencimiento < hoy) });

        var clientes = (await _context.Clientes.AsNoTracking().OrderBy(c => c.NombreCompleto).ThenBy(c => c.Id).ToListAsync())
            .Select(c => new ClienteVentaDto(
                c.Id,
                c.NombreCompleto,
                c.NumeroDocumento,
                c.LimiteCredito,
                saldos.TryGetValue(c.Id, out var s) ? s.Saldo : 0m,
                saldos.TryGetValue(c.Id, out var v) && v.Vencidas))
            .ToList();

        var productos = await _context.Productos
            .AsNoTracking()
            .Where(p => p.Inventario != null && p.Inventario.CantidadStock - p.Inventario.CantidadReservada > 0)
            .OrderBy(p => p.Nombre)
            .ThenBy(p => p.Id)
            .Select(p => new ProductoVentaDto(
                p.Id,
                p.CodigoSKU,
                p.Nombre,
                p.PrecioUnitario,
                p.Inventario!.CantidadStock - p.Inventario.CantidadReservada))
            .ToListAsync();

        return new FormularioVentaDto(clientes, productos, _opciones.TasaItbis, PoliticaVentas.DescuentoMaximoPorcentaje(_usuario.Rol));
    }

    public async Task<ResultadoVenta> RegistrarAsync(VentaCreateViewModel model)
    {
        if (_usuario.Id is not { } usuarioId)
        {
            return new ResultadoVenta(false, "No se pudo identificar al usuario que registra la venta.");
        }

        // Idempotencia, primera barrera: si esta clave ya generó una venta, se devuelve esa venta sin repetir nada.
        if (await BuscarPorClaveAsync(model.ClaveOperacion) is { } previa)
        {
            return previa;
        }

        for (var intento = 1; intento <= IntentosNumeracion; intento++)
        {
            _context.ChangeTracker.Clear();
            try
            {
                return await EjecutarVentaAsync(model, usuarioId);
            }
            catch (DbUpdateException) when (intento < IntentosNumeracion)
            {
                // Dos ventas simultáneas pudieron calcular el mismo número consecutivo. La transacción ya se
                // revirtió (inventario incluido); se vuelve a intentar con numeración nueva. Si en cambio la
                // causa fue la clave de operación, la comprobación siguiente devuelve la venta ya registrada.
                if (await BuscarPorClaveAsync(model.ClaveOperacion) is { } concurrente)
                {
                    return concurrente;
                }
            }
            catch (DbUpdateException)
            {
                if (await BuscarPorClaveAsync(model.ClaveOperacion) is { } concurrente)
                {
                    return concurrente;
                }

                throw;
            }
        }

        return new ResultadoVenta(false, "No se pudo registrar la venta. Intente nuevamente.");
    }

    private async Task<ResultadoVenta> EjecutarVentaAsync(VentaCreateViewModel model, int usuarioId)
    {
        // ---- 1. Validaciones previas (no tocan datos) -------------------------------------------------------
        if (model.Lineas.Count == 0 || model.Lineas.Any(l => l.Cantidad < 1 || l.DescuentoPorcentaje < 0))
        {
            return new ResultadoVenta(false, "La venta debe tener al menos un producto con cantidad mayor a cero.");
        }

        var cliente = await _context.Clientes.FirstOrDefaultAsync(c => c.Id == model.ClienteId);
        if (cliente is null)
        {
            return new ResultadoVenta(false, "El cliente seleccionado no existe o está inactivo.");
        }

        var idsProducto = model.Lineas.Select(l => l.ProductoId).Distinct().ToList();
        var productos = await _context.Productos.Where(p => idsProducto.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        if (productos.Count != idsProducto.Count)
        {
            return new ResultadoVenta(false, "Uno de los productos seleccionados no existe o está inactivo.");
        }

        var descuentoMaximo = PoliticaVentas.DescuentoMaximoPorcentaje(_usuario.Rol);
        var excedido = model.Lineas.FirstOrDefault(l => l.DescuentoPorcentaje > descuentoMaximo);
        if (excedido is not null)
        {
            return new ResultadoVenta(false,
                $"El descuento de {productos[excedido.ProductoId].CodigoSKU} supera el {descuentoMaximo:0.##} % autorizado para su rol.");
        }

        // ---- 2. Cálculo de totales (el precio sale de la base de datos, nunca del formulario) ---------------
        var lineas = model.Lineas
            .OrderBy(l => l.ProductoId) // orden estable: evita interbloqueos entre ventas simultáneas
            .Select(l => CalcularLinea(l, productos[l.ProductoId]))
            .ToList();

        var subTotal = lineas.Sum(l => l.SubTotalLinea);
        var descuentoTotal = lineas.Sum(l => l.Descuento);
        var impuesto = Redondear(subTotal * _opciones.TasaItbis);
        var total = subTotal + impuesto;

        var esCredito = model.MetodoPago == MetodoPago.Credito;
        if (esCredito)
        {
            var hoy = HoraDominicana.Hoy();
            var cuentasAbiertas = await _context.CuentasPorCobrar
                .Where(c => c.ClienteId == cliente.Id && c.SaldoPendiente > 0)
                .Select(c => new { c.SaldoPendiente, c.FechaVencimiento })
                .ToListAsync();
            var saldoPendiente = cuentasAbiertas.Sum(c => c.SaldoPendiente);
            var tieneVencidas = cuentasAbiertas.Any(c => c.FechaVencimiento < hoy);

            if (!PoliticaVentas.CreditoPermitido(cliente.LimiteCredito, saldoPendiente, total, tieneVencidas))
            {
                return new ResultadoVenta(false, tieneVencidas
                    ? "El cliente tiene cuentas vencidas; debe ponerse al día antes de recibir más crédito."
                    : $"La venta excede el crédito disponible del cliente (límite {cliente.LimiteCredito:N2}, pendiente {saldoPendiente:N2}).");
            }
        }

        // ---- 3. Proceso transaccional: todo se confirma o nada ----------------------------------------------
        await using var transaccion = await _context.Database.BeginTransactionAsync();
        var ahora = DateTime.UtcNow;

        foreach (var linea in lineas)
        {
            // UPDATE condicionado: la verificación de existencia y el descuento son una sola operación atómica
            // en la base de datos, así que dos ventas simultáneas por la última unidad no pueden ganar ambas.
            var cantidad = linea.Cantidad;
            var filas = await _context.Inventarios
                .Where(i => i.ProductoId == linea.ProductoId && i.CantidadStock - i.CantidadReservada >= cantidad)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.CantidadStock, i => i.CantidadStock - cantidad)
                    .SetProperty(i => i.UltimaActualizacion, ahora)
                    .SetProperty(i => i.ModifiedAt, ahora)
                    .SetProperty(i => i.ModifiedBy, _usuario.Nombre));

            if (filas == 0)
            {
                await transaccion.RollbackAsync();
                var producto = productos[linea.ProductoId];
                return new ResultadoVenta(false, $"Existencia insuficiente de {producto.CodigoSKU} - {producto.Nombre}. La venta no fue registrada.");
            }
        }

        var anio = ahora.Year.ToString(CultureInfo.InvariantCulture);
        var venta = new Venta
        {
            NumeroVenta = await SiguienteNumeroAsync(_context.Ventas.Select(v => v.NumeroVenta), $"V-{anio}-", 6),
            ClaveOperacion = model.ClaveOperacion,
            ClienteId = cliente.Id,
            UsuarioId = usuarioId,
            FechaVenta = ahora,
            SubTotal = subTotal,
            DescuentoTotal = descuentoTotal,
            ImpuestoTotal = impuesto,
            TotalGeneral = total,
            EstadoVenta = EstadoVenta.Facturada
        };

        foreach (var linea in lineas)
        {
            venta.Detalles.Add(linea);
        }

        var prefijoNcf = cliente.TipoDocumento == TipoDocumento.RNC ? "B01" : "B02";
        var factura = new Factura
        {
            Venta = venta,
            NumeroFactura = await SiguienteNumeroAsync(_context.Facturas.Select(f => f.NumeroFactura), $"F-{anio}-", 6),
            NCF = await SiguienteNumeroAsync(_context.Facturas.Where(f => f.NCF != null).Select(f => f.NCF!), prefijoNcf, 8),
            FechaEmision = ahora,
            FechaVencimiento = esCredito ? HoraDominicana.Hoy(ahora).AddDays(model.DiasCredito) : HoraDominicana.Hoy(ahora),
            MontoTotal = total,
            MetodoPago = model.MetodoPago,
            EstadoFactura = esCredito ? EstadoFactura.Emitida : EstadoFactura.Pagada
        };
        _context.Facturas.Add(factura);

        if (esCredito)
        {
            _context.CuentasPorCobrar.Add(new CuentaPorCobrar
            {
                Factura = factura,
                ClienteId = cliente.Id,
                MontoOriginal = total,
                SaldoPendiente = total,
                FechaVencimiento = factura.FechaVencimiento,
                EstadoCuenta = EstadoCuenta.AlDia
            });
        }

        _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "VentaRegistrada", nameof(Venta), venta.NumeroVenta,
            $"Factura {factura.NumeroFactura}, cliente {cliente.NombreCompleto}, {lineas.Count} línea(s), total {total:N2}, {model.MetodoPago}."));

        await _context.SaveChangesAsync();
        await transaccion.CommitAsync();

        return new ResultadoVenta(true, $"Venta {venta.NumeroVenta} registrada y facturada ({factura.NumeroFactura}).", venta.Id, venta.NumeroVenta, factura.NumeroFactura);
    }

    public async Task<ResultadoVenta> AnularAsync(int id, string motivo)
    {
        motivo = motivo?.Trim() ?? string.Empty;
        if (motivo.Length is 0 or > 200) return new ResultadoVenta(false, "El motivo de la anulación es obligatorio (máximo 200 caracteres).");

        var venta = await _context.Ventas
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AlcanceDeVentas(_usuario)
            .Where(v => v.Id == id)
            .Select(v => new
            {
                v.Id,
                v.NumeroVenta,
                v.EstadoVenta,
                NumeroFactura = v.Factura != null ? v.Factura.NumeroFactura : null,
                Lineas = v.Detalles.Select(d => new { d.ProductoId, d.Cantidad }).ToList()
            })
            .FirstOrDefaultAsync();

        if (venta is null) return new ResultadoVenta(false, "La venta no existe.");
        if (venta.EstadoVenta == EstadoVenta.Anulada) return new ResultadoVenta(false, $"La venta {venta.NumeroVenta} ya estaba anulada.");

        var cuenta = await _context.CuentasPorCobrar
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.Factura.VentaId == id)
            .Select(c => new { c.Id, c.UltimoPago })
            .FirstOrDefaultAsync();

        const string mensajeConCobros = "La venta tiene cobros registrados y no se puede anular; primero debe resolverse el dinero recibido.";
        if (cuenta?.UltimoPago is not null) return new ResultadoVenta(false, mensajeConCobros);

        await using var transaccion = await _context.Database.BeginTransactionAsync();
        var ahora = DateTime.UtcNow;

        // UPDATE condicionado: de dos anulaciones simultáneas solo una afecta la fila y devuelve el inventario.
        var filas = await _context.Ventas
            .IgnoreQueryFilters()
            .Where(v => v.Id == id && v.EstadoVenta != EstadoVenta.Anulada)
            .ExecuteUpdateAsync(s => s
                .SetProperty(v => v.EstadoVenta, EstadoVenta.Anulada)
                .SetProperty(v => v.ModifiedAt, ahora)
                .SetProperty(v => v.ModifiedBy, _usuario.Nombre));

        if (filas == 0)
        {
            await transaccion.RollbackAsync();
            return new ResultadoVenta(false, $"La venta {venta.NumeroVenta} ya estaba anulada.");
        }

        await _context.Facturas
            .IgnoreQueryFilters()
            .Where(f => f.VentaId == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(f => f.EstadoFactura, EstadoFactura.Anulada)
                .SetProperty(f => f.ModifiedAt, ahora)
                .SetProperty(f => f.ModifiedBy, _usuario.Nombre));

        if (cuenta is not null)
        {
            // Sin cobros previos (condición repetida en el UPDATE por si entra uno ahora): el saldo deja de contar para el crédito del cliente.
            var cuentas = await _context.CuentasPorCobrar
                .IgnoreQueryFilters()
                .Where(c => c.Id == cuenta.Id && c.UltimoPago == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.SaldoPendiente, 0m)
                    .SetProperty(c => c.EstadoCuenta, EstadoCuenta.Saldada)
                    .SetProperty(c => c.ModifiedAt, ahora)
                    .SetProperty(c => c.ModifiedBy, _usuario.Nombre));

            if (cuentas == 0)
            {
                await transaccion.RollbackAsync();
                return new ResultadoVenta(false, mensajeConCobros);
            }
        }

        foreach (var linea in venta.Lineas.OrderBy(l => l.ProductoId))
        {
            var cantidad = linea.Cantidad;
            await _context.Inventarios
                .Where(i => i.ProductoId == linea.ProductoId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.CantidadStock, i => i.CantidadStock + cantidad)
                    .SetProperty(i => i.UltimaActualizacion, ahora)
                    .SetProperty(i => i.ModifiedAt, ahora)
                    .SetProperty(i => i.ModifiedBy, _usuario.Nombre));
        }

        _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "VentaAnulada", nameof(Venta), venta.NumeroVenta,
            $"Factura {venta.NumeroFactura}, {venta.Lineas.Sum(l => l.Cantidad)} unidad(es) devueltas al inventario. Motivo: {motivo}"));
        await _context.SaveChangesAsync();
        await transaccion.CommitAsync();

        return new ResultadoVenta(true, $"Venta {venta.NumeroVenta} anulada; el inventario fue devuelto.", venta.Id, venta.NumeroVenta, venta.NumeroFactura);
    }

    private DetalleVenta CalcularLinea(VentaLineaViewModel linea, Producto producto)
    {
        var bruto = Redondear(linea.Cantidad * producto.PrecioUnitario);
        var descuento = Redondear(bruto * linea.DescuentoPorcentaje / 100m);

        return new DetalleVenta
        {
            ProductoId = producto.Id,
            Cantidad = linea.Cantidad,
            PrecioUnitario = producto.PrecioUnitario,
            Descuento = descuento,
            SubTotalLinea = bruto - descuento
        };
    }

    private async Task<ResultadoVenta?> BuscarPorClaveAsync(Guid clave)
    {
        var existente = await _context.Ventas
            .AsNoTracking()
            .Where(v => v.ClaveOperacion == clave)
            .Select(v => new { v.Id, v.NumeroVenta, NumeroFactura = v.Factura != null ? v.Factura.NumeroFactura : null })
            .FirstOrDefaultAsync();

        return existente is null
            ? null
            : new ResultadoVenta(true, $"La venta {existente.NumeroVenta} ya había sido registrada; no se duplicó.", existente.Id, existente.NumeroVenta, existente.NumeroFactura, EsReintento: true);
    }

    /// <summary>Siguiente consecutivo con ceros a la izquierda; el orden alfabético coincide con el numérico.</summary>
    private static async Task<string> SiguienteNumeroAsync(IQueryable<string> numerosExistentes, string prefijo, int digitos)
    {
        var ultimo = await numerosExistentes
            .Where(n => n.StartsWith(prefijo))
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync();

        var siguiente = ultimo is not null && long.TryParse(ultimo.AsSpan(prefijo.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n + 1 : 1;
        return prefijo + siguiente.ToString(CultureInfo.InvariantCulture).PadLeft(digitos, '0');
    }

    private static decimal Redondear(decimal valor) => decimal.Round(valor, 2, MidpointRounding.AwayFromZero);

    public async Task<ResultadoPaginado<VentaListItemDto>> ListarAsync(VentaFiltroViewModel filtro)
    {
        // IgnoreQueryFilters: una venta histórica no debe desaparecer porque el cliente o el vendedor se desactivó.
        var query = _context.Ventas.IgnoreQueryFilters().AsNoTracking().AlcanceDeVentas(_usuario);

        if (filtro.Desde is { } desde)
        {
            var inicio = HoraDominicana.InicioUtc(desde);
            query = query.Where(v => v.FechaVenta >= inicio);
        }

        if (filtro.Hasta is { } hasta)
        {
            var finExclusivo = HoraDominicana.FinExclusivoUtc(hasta);
            query = query.Where(v => v.FechaVenta < finExclusivo);
        }

        if (filtro.ClienteId is { } clienteId) query = query.Where(v => v.ClienteId == clienteId);
        if (filtro.VendedorId is { } vendedorId) query = query.Where(v => v.UsuarioId == vendedorId);
        if (filtro.Estado is { } estado) query = query.Where(v => v.EstadoVenta == estado);

        if (ConsultaListado.LimitarTermino(filtro.Busqueda)?.ToLower() is { } termino)
        {
            query = query.Where(v => v.NumeroVenta.ToLower().Contains(termino)
                                     || v.Cliente.NombreCompleto.ToLower().Contains(termino)
                                     || (v.Factura != null && v.Factura.NumeroFactura.ToLower().Contains(termino)));
        }

        return await query
            .OrderByDescending(v => v.FechaVenta)
            .ThenByDescending(v => v.Id)
            .Select(v => new VentaListItemDto(
                v.Id,
                v.NumeroVenta,
                v.Factura != null ? v.Factura.NumeroFactura : null,
                v.FechaVenta,
                v.Cliente.NombreCompleto,
                v.Usuario.NombreCompleto,
                v.Factura != null ? v.Factura.MetodoPago : null,
                v.EstadoVenta,
                v.TotalGeneral))
            .PaginarAsync(filtro.Pagina, filtro.TamanoPagina);
    }

    public async Task<VentaDetalleDto?> ObtenerDetalleAsync(int id)
    {
        var venta = await _context.Ventas
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AlcanceDeVentas(_usuario)
            .Where(v => v.Id == id)
            .Select(v => new
            {
                v.Id,
                v.NumeroVenta,
                v.FechaVenta,
                Cliente = v.Cliente.NombreCompleto,
                Documento = v.Cliente.NumeroDocumento,
                Vendedor = v.Usuario.NombreCompleto,
                v.EstadoVenta,
                v.SubTotal,
                v.DescuentoTotal,
                v.ImpuestoTotal,
                v.TotalGeneral,
                FacturaId = v.Factura != null ? (int?)v.Factura.Id : null,
                NumeroFactura = v.Factura != null ? v.Factura.NumeroFactura : null,
                Lineas = v.Detalles
                    .OrderBy(d => d.Id)
                    .Select(d => new VentaLineaDetalleDto(d.Producto.CodigoSKU, d.Producto.Nombre, d.Cantidad, d.PrecioUnitario, d.Descuento, d.SubTotalLinea))
                    .ToList()
            })
            .FirstOrDefaultAsync();

        return venta is null
            ? null
            : new VentaDetalleDto(venta.Id, venta.NumeroVenta, venta.FechaVenta, venta.Cliente, venta.Documento, venta.Vendedor, venta.EstadoVenta,
                venta.SubTotal, venta.DescuentoTotal, venta.ImpuestoTotal, venta.TotalGeneral, venta.FacturaId, venta.NumeroFactura, venta.Lineas);
    }
}

/// <summary>
/// Control de acceso a nivel de fila: quien no tiene el permiso de ver todas las ventas solo ve las propias.
/// Se aplica dentro de la consulta, no en la vista, para que un ID manipulado en la URL no revele datos ajenos.
/// </summary>
internal static class AlcanceVentasExtensions
{
    public static IQueryable<Venta> AlcanceDeVentas(this IQueryable<Venta> query, IUsuarioActual usuario)
    {
        if (MatrizPermisos.Tiene(usuario.Rol, Permisos.VentasVerTodas)) return query;

        var id = usuario.Id ?? -1;
        return query.Where(v => v.UsuarioId == id);
    }
}
