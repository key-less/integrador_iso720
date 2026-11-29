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
    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;
    private readonly FacturacionOptions _opciones;
    private readonly EcfOptions _ecf;
    private readonly IEmisionService _emision;

    public VentaService(ApplicationDbContext context, IUsuarioActual usuario, IOptions<FacturacionOptions> opciones, IOptions<EcfOptions> ecf, IEmisionService emision)
    {
        _context = context;
        _usuario = usuario;
        _opciones = opciones.Value;
        _ecf = ecf.Value;
        _emision = emision;
    }

    public async Task<FormularioVentaDto> ObtenerFormularioAsync()
    {
        var hoy = HoraDominicana.Hoy();

        // La suma de decimales se hace en memoria: SQLite (pruebas) no la admite en SQL y son pocas cuentas abiertas.
        var abiertas = await _context.CuentasPorCobrar
            .AsNoTracking()
            .Where(c => c.SaldoPendiente > 0)
            .Select(c => new { c.ClienteId, c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta })
            .ToListAsync();
        // "Vencida" con el mismo criterio que la emisión (PoliticaCobranza): una cuenta en litigio no bloquea el crédito.
        var saldos = abiertas
            .GroupBy(c => c.ClienteId)
            .ToDictionary(g => g.Key, g => new
            {
                Saldo = g.Sum(c => c.SaldoPendiente),
                Vencidas = g.Any(c => PoliticaCobranza.EstaVencida(c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta, hoy))
            });

        var clientes = (await _context.Clientes.AsNoTracking().OrderBy(c => c.NombreCompleto).ThenBy(c => c.Id).ToListAsync())
            .Select(c => new ClienteVentaDto(
                c.Id,
                c.NombreCompleto,
                c.NumeroDocumento,
                c.LimiteCredito,
                saldos.TryGetValue(c.Id, out var s) ? s.Saldo : 0m,
                saldos.TryGetValue(c.Id, out var v) && v.Vencidas,
                CalculoVenta.TipoPara(c.TipoDocumento)))
            .ToList();

        var productos = await _context.Productos
            .AsNoTracking()
            // Se listan también los agotados: una prefactura es una cotización y la existencia se valida al emitir.
            .Where(p => p.Inventario != null)
            .OrderBy(p => p.Nombre)
            .ThenBy(p => p.Id)
            .Select(p => new ProductoVentaDto(
                p.Id,
                p.CodigoSKU,
                p.Nombre,
                p.PrecioUnitario,
                p.Inventario!.CantidadStock))
            .ToListAsync();

        return new FormularioVentaDto(clientes, productos, _opciones.TasaItbis, PoliticaVentas.DescuentoMaximoPorcentaje(_usuario.Rol));
    }

    public Task<ResultadoVenta> RegistrarAsync(VentaCreateViewModel model) => _emision.EmitirDirectoAsync(model);

    // ----------------------------------------------------------------------------------------------------------
    // Prefactura: una venta en estado Pendiente. No descuenta inventario, no consume e-NCF y se puede borrar.
    // ----------------------------------------------------------------------------------------------------------

    private const string MensajeNoEsPrefactura = "La prefactura no existe o ya fue emitida.";

    private IQueryable<Venta> Prefacturas() =>
        _context.Ventas.IgnoreQueryFilters().AlcanceDeVentas(_usuario).Where(v => v.EstadoVenta == EstadoVenta.Pendiente);

    public async Task<ResultadoVenta> GuardarPrefacturaAsync(VentaCreateViewModel model)
    {
        if (_usuario.Id is not { } usuarioId) return new ResultadoVenta(false, "No se pudo identificar al usuario que registra la venta.");

        // Idempotencia: un doble clic en Guardar no crea dos prefacturas.
        if (await BuscarPorClaveAsync(model.ClaveOperacion) is { } previa) return previa;

        try
        {
            await using var transaccion = await _context.Database.BeginTransactionAsync();

            var construido = await ConstructorPrefactura.ConstruirAsync(_context, _usuario.Rol, model);
            if (construido.Error is not null) return new ResultadoVenta(false, construido.Error);

            var ahora = DateTime.UtcNow;
            var venta = new Venta
            {
                NumeroVenta = await Secuencias.TomarInternoAsync(_context, Secuencia.Prefactura, ahora),
                ClaveOperacion = model.ClaveOperacion,
                ClienteId = construido.Cliente!.Id,
                UsuarioId = usuarioId,
                FechaVenta = ahora,
                MetodoPago = model.MetodoPago,
                DiasCredito = model.DiasCredito,
                EstadoVenta = EstadoVenta.Pendiente
            };
            foreach (var linea in construido.Lineas!) venta.Detalles.Add(linea);
            CalculoVenta.AplicarTotales(venta, construido.Lineas, _opciones.TasaItbis);

            _context.Ventas.Add(venta);
            _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "PrefacturaGuardada", nameof(Venta), venta.NumeroVenta,
                $"Cliente {construido.Cliente.NombreCompleto}, {construido.Lineas.Count} línea(s), total {venta.TotalGeneral:N2}."));
            await _context.SaveChangesAsync();
            await transaccion.CommitAsync();

            return new ResultadoVenta(true, $"Prefactura {venta.NumeroVenta} guardada. Todavía no tiene valor fiscal.", venta.Id, venta.NumeroVenta);
        }
        catch (DbUpdateException)
        {
            _context.ChangeTracker.Clear();
            if (await BuscarPorClaveAsync(model.ClaveOperacion) is { } concurrente) return concurrente;
            throw;
        }
    }

    public async Task<ResultadoVenta> ActualizarPrefacturaAsync(int id, VentaCreateViewModel model)
    {
        if (model.RowVersion is not { Length: > 0 } version) return new ResultadoVenta(false, MensajesNegocio.VersionRegistroRequerida);

        var venta = await Prefacturas().Include(v => v.Detalles).FirstOrDefaultAsync(v => v.Id == id);
        if (venta is null) return new ResultadoVenta(false, MensajeNoEsPrefactura);

        var construido = await ConstructorPrefactura.ConstruirAsync(_context, _usuario.Rol, model);
        if (construido.Error is not null) return new ResultadoVenta(false, construido.Error);

        // Las líneas se reemplazan completas: es un borrador, no hay historial que conservar.
        _context.DetallesVenta.RemoveRange(venta.Detalles);
        foreach (var linea in construido.Lineas!)
        {
            linea.VentaId = venta.Id;
            _context.DetallesVenta.Add(linea);
        }

        venta.ClienteId = construido.Cliente!.Id;
        venta.MetodoPago = model.MetodoPago;
        venta.DiasCredito = model.DiasCredito;
        CalculoVenta.AplicarTotales(venta, construido.Lineas, _opciones.TasaItbis);
        _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "PrefacturaEditada", nameof(Venta), venta.NumeroVenta,
            $"{construido.Lineas.Count} línea(s), total {venta.TotalGeneral:N2}."));

        if (!await _context.GuardarSiVersionCoincideAsync(venta, v => v.RowVersion, version))
        {
            _context.ChangeTracker.Clear();
            return new ResultadoVenta(false, MensajesNegocio.ConflictoConcurrencia);
        }

        return new ResultadoVenta(true, $"Prefactura {venta.NumeroVenta} actualizada.", venta.Id, venta.NumeroVenta);
    }

    public async Task<ResultadoVenta> EliminarPrefacturaAsync(int id)
    {
        var venta = await Prefacturas().Include(v => v.Detalles).FirstOrDefaultAsync(v => v.Id == id);
        if (venta is null) return new ResultadoVenta(false, MensajeNoEsPrefactura);

        _context.DetallesVenta.RemoveRange(venta.Detalles);
        _context.Ventas.Remove(venta);
        _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "PrefacturaEliminada", nameof(Venta), venta.NumeroVenta,
            $"Total {venta.TotalGeneral:N2}. No había consumido inventario ni e-NCF."));

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Otra sesión la emitió entre la lectura y el borrado: una factura emitida no se borra.
            _context.ChangeTracker.Clear();
            return new ResultadoVenta(false, MensajeNoEsPrefactura);
        }

        return new ResultadoVenta(true, $"Prefactura {venta.NumeroVenta} eliminada.");
    }

    public async Task<VentaCreateViewModel?> ObtenerPrefacturaParaEdicionAsync(int id)
    {
        var venta = await Prefacturas().AsNoTracking().Include(v => v.Detalles).FirstOrDefaultAsync(v => v.Id == id);

        return venta is null
            ? null
            : new VentaCreateViewModel
            {
                ClaveOperacion = venta.ClaveOperacion ?? Guid.NewGuid(),
                ClienteId = venta.ClienteId,
                MetodoPago = venta.MetodoPago,
                DiasCredito = venta.DiasCredito > 0 ? venta.DiasCredito : _opciones.DiasCreditoPorDefecto,
                RowVersion = venta.RowVersion,
                Lineas = venta.Detalles.OrderBy(d => d.Id)
                    .Select(d => new VentaLineaViewModel { ProductoId = d.ProductoId, Cantidad = d.Cantidad, DescuentoPorcentaje = d.DescuentoPorcentaje })
                    .ToList()
            };
    }

    /// <summary>
    /// Arma la representación impresa del borrador con los precios de hoy. Si el catálogo cambió desde que se
    /// guardó, actualiza la prefactura y lo avisa: lo que se previsualiza es exactamente lo que se emitiría.
    /// </summary>
    public async Task<PrefacturaVistaPreviaDto?> ObtenerVistaPreviaAsync(int id)
    {
        var venta = await Prefacturas()
            .Include(v => v.Detalles).ThenInclude(d => d.Producto).ThenInclude(p => p.Inventario)
            .Include(v => v.Cliente)
            .Include(v => v.Usuario)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (venta is null) return null;

        var avisos = new List<string>();
        if (!venta.Cliente.IsActive) avisos.Add($"El cliente {venta.Cliente.NombreCompleto} está inactivo; no se podrá emitir.");

        var cambioPrecio = false;
        foreach (var linea in venta.Detalles.OrderBy(d => d.Id))
        {
            var producto = linea.Producto;
            if (!producto.IsActive)
            {
                avisos.Add($"{producto.CodigoSKU} - {producto.Nombre} está inactivo; no se podrá emitir.");
                continue;
            }

            cambioPrecio |= CalculoVenta.AplicarPrecio(linea, producto.PrecioUnitario);

            var existencia = producto.Inventario?.CantidadStock ?? 0;
            if (existencia < linea.Cantidad)
            {
                avisos.Add($"Existencia insuficiente de {producto.CodigoSKU} - {producto.Nombre}: hay {existencia} y la prefactura pide {linea.Cantidad}.");
            }
        }

        if (cambioPrecio)
        {
            CalculoVenta.AplicarTotales(venta, venta.Detalles, _opciones.TasaItbis);
            await _context.SaveChangesAsync();
            avisos.Insert(0, "Los precios de catálogo cambiaron desde que se guardó la prefactura; los importes se actualizaron.");
        }

        var tipo = CalculoVenta.TipoPara(venta.Cliente.TipoDocumento);
        var esCredito = venta.MetodoPago == MetodoPago.Credito;
        var documento = new DocumentoFiscalDto
        {
            Titulo = "Prefactura",
            EsPrefactura = true,
            NumeroInterno = venta.NumeroVenta,
            FechaEmision = HoraDominicana.DesdeUtc(DateTime.UtcNow),
            Emisor = _ecf.Emisor,
            Cliente = CalculoVenta.NombreFiscal(venta.Cliente),
            DocumentoCliente = venta.Cliente.NumeroDocumento,
            DireccionCliente = venta.Cliente.Direccion,
            Condicion = CalculoVenta.Condicion(venta.MetodoPago, venta.DiasCredito),
            FechaVencimientoPago = esCredito ? HoraDominicana.Hoy().AddDays(venta.DiasCredito) : null,
            Vendedor = venta.Usuario.NombreCompleto,
            Lineas = CalculoVenta.LineasDocumento(venta.Detalles, _opciones.TasaItbis, venta.ImpuestoTotal),
            SubTotal = venta.SubTotal,
            DescuentoTotal = venta.DescuentoTotal,
            TasaItbis = _opciones.TasaItbis,
            Itbis = venta.ImpuestoTotal,
            Total = venta.TotalGeneral
        };

        return new PrefacturaVistaPreviaDto(venta.Id, documento, avisos, tipo);
    }

    public Task<ResultadoPaginado<VentaListItemDto>> ListarPrefacturasAsync(VentaFiltroViewModel filtro)
    {
        filtro.Estado = EstadoVenta.Pendiente;
        return ListarAsync(filtro);
    }

    private async Task<ResultadoVenta?> BuscarPorClaveAsync(Guid clave)
    {
        var existente = await _context.Ventas
            .AsNoTracking()
            .Where(v => v.ClaveOperacion == clave)
            .Select(v => new { v.Id, v.NumeroVenta, v.UsuarioId, v.EstadoVenta })
            .FirstOrDefaultAsync();

        if (existente is null) return null;
        if (existente.UsuarioId != _usuario.Id)
        {
            return new ResultadoVenta(false, "La clave de operación ya está en uso. Genere una clave nueva.");
        }

        return existente.EstadoVenta == EstadoVenta.Pendiente
            ? new ResultadoVenta(true, $"La prefactura {existente.NumeroVenta} ya había sido guardada; no se duplicó.", existente.Id, existente.NumeroVenta, EsReintento: true)
            : new ResultadoVenta(false, "La clave de operación corresponde a una venta ya emitida. Actualice la lista de facturas.");
    }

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
                v.MetodoPago,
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
