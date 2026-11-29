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

/// <summary>
/// Una factura electrónica emitida no se borra ni se edita: se corrige con una nota de crédito (e-CF tipo 34)
/// que referencia su e-NCF. La nota devuelve el inventario y rebaja lo que el cliente debe.
/// </summary>
public class NotaCreditoService : INotaCreditoService
{
    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;
    private readonly EmisionService _emision;
    private readonly FacturacionOptions _facturacion;
    private readonly EcfOptions _ecf;

    public NotaCreditoService(ApplicationDbContext context, IUsuarioActual usuario, EmisionService emision,
        IOptions<FacturacionOptions> facturacion, IOptions<EcfOptions> ecf)
    {
        _context = context;
        _usuario = usuario;
        _emision = emision;
        _facturacion = facturacion.Value;
        _ecf = ecf.Value;
    }

    private bool PuedeVer(int vendedorId) =>
        MatrizPermisos.Tiene(_usuario.Rol, Permisos.VentasVerTodas) || vendedorId == _usuario.Id;

    private IQueryable<Factura> FacturaCompleta() => _context.Facturas.IgnoreQueryFilters()
        .Include(f => f.Venta).ThenInclude(v => v.Detalles).ThenInclude(d => d.Producto)
        .Include(f => f.Venta).ThenInclude(v => v.Cliente)
        .Include(f => f.Comprobantes)
        .Include(f => f.NotasCredito).ThenInclude(n => n.Detalles);

    public async Task<FormularioNotaCreditoDto?> ObtenerFormularioAsync(int facturaId)
    {
        var factura = await FacturaCompleta().AsNoTracking().FirstOrDefaultAsync(f => f.Id == facturaId);
        if (factura is null || !PuedeVer(factura.Venta.UsuarioId)) return null;

        var acreditado = CantidadesAcreditadas(factura);
        var lineas = factura.Venta.Detalles.OrderBy(d => d.Id)
            .Select(d => new LineaAcreditableDto(d.Id, d.Producto.CodigoSKU, d.Producto.Nombre, d.Cantidad,
                acreditado.GetValueOrDefault(d.Id), CalculoVenta.Redondear(d.SubTotalLinea / d.Cantidad)))
            .ToList();

        return new FormularioNotaCreditoDto(factura.Id, factura.NumeroFactura, factura.NCF, CalculoVenta.NombreFiscal(factura.Venta.Cliente),
            factura.MontoTotal, factura.NotasCredito.Sum(n => n.Monto), lineas);
    }

    public async Task<ResultadoNota> EmitirAsync(NotaCreditoViewModel model)
    {
        var motivo = model.Motivo?.Trim() ?? string.Empty;
        if (motivo.Length is 0 or > 200) return new ResultadoNota(false, "El motivo de la nota de crédito es obligatorio (máximo 200 caracteres).");
        if (_usuario.Id is not { } usuarioId) return new ResultadoNota(false, "No se pudo identificar al usuario que emite la nota de crédito.");

        NotaCredito nota;
        int comprobanteId;
        await using (var transaccion = await _context.Database.BeginTransactionAsync())
        {
            var ahora = DateTime.UtcNow;

            // Bloquea la fila de la factura: dos notas simultáneas sobre la misma factura se atienden en fila,
            // y la segunda ya ve lo que acreditó la primera.
            var bloqueadas = await _context.Facturas.IgnoreQueryFilters().Where(f => f.Id == model.FacturaId)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.ModifiedAt, ahora).SetProperty(f => f.ModifiedBy, _usuario.Nombre));
            _context.ChangeTracker.Clear();

            var factura = bloqueadas == 0 ? null : await FacturaCompleta().FirstAsync(f => f.Id == model.FacturaId);
            if (factura is null || !PuedeVer(factura.Venta.UsuarioId)) return new ResultadoNota(false, "La factura no existe.");
            if (factura.EstadoFactura == EstadoFactura.Anulada) return new ResultadoNota(false, $"La factura {factura.NumeroFactura} ya está anulada.");

            var vigente = factura.Comprobantes.OrderByDescending(c => c.Id).FirstOrDefault();
            if (vigente is not null && vigente.EstadoDgii is not (EstadoDgii.Aceptado or EstadoDgii.AceptadoCondicional))
            {
                return new ResultadoNota(false, $"Solo se emite nota de crédito sobre un comprobante aceptado por la DGII (estado actual: {vigente.EstadoDgii.Texto()}).");
            }

            // ---- Qué se devuelve ------------------------------------------------------------------------------
            var acreditado = CantidadesAcreditadas(factura);
            var importesPrevios = factura.NotasCredito.SelectMany(n => n.Detalles).GroupBy(d => d.DetalleVentaId).ToDictionary(g => g.Key, g => g.Sum(d => d.Importe));
            var pedido = model.EsTotal
                ? factura.Venta.Detalles.ToDictionary(d => d.Id, d => d.Cantidad - acreditado.GetValueOrDefault(d.Id))
                : model.Lineas.Where(l => l.Cantidad > 0).GroupBy(l => l.DetalleVentaId).ToDictionary(g => g.Key, g => g.Sum(l => l.Cantidad));

            var devoluciones = new List<(DetalleVenta Linea, int Cantidad, decimal Importe)>();
            foreach (var (detalleId, cantidad) in pedido.Where(p => p.Value > 0).OrderBy(p => p.Key))
            {
                var linea = factura.Venta.Detalles.FirstOrDefault(d => d.Id == detalleId);
                if (linea is null) return new ResultadoNota(false, "Una de las líneas indicadas no pertenece a la factura.");

                var disponible = linea.Cantidad - acreditado.GetValueOrDefault(detalleId);
                if (cantidad > disponible)
                {
                    return new ResultadoNota(false, $"De {linea.Producto.CodigoSKU} solo quedan {disponible} unidad(es) por acreditar.");
                }

                // Al devolver lo último de la línea se acredita el resto exacto, para que los redondeos no dejen centavos sueltos.
                var importe = cantidad == disponible
                    ? linea.SubTotalLinea - importesPrevios.GetValueOrDefault(detalleId)
                    : CalculoVenta.Redondear(linea.SubTotalLinea / linea.Cantidad * cantidad);
                devoluciones.Add((linea, cantidad, importe));
            }

            if (devoluciones.Count == 0) return new ResultadoNota(false, "Indique al menos una cantidad a devolver; la factura no tiene nada pendiente de acreditar.");

            var montoPrevio = factura.NotasCredito.Sum(n => n.Monto);
            var cubreTodo = factura.Venta.Detalles.All(d =>
                acreditado.GetValueOrDefault(d.Id) + devoluciones.Where(x => x.Linea.Id == d.Id).Sum(x => x.Cantidad) == d.Cantidad);

            var itbis = cubreTodo
                ? factura.Venta.ImpuestoTotal - factura.NotasCredito.Sum(n => n.MontoItbis)
                : CalculoVenta.Redondear(devoluciones.Sum(d => d.Importe) * _facturacion.TasaItbis);
            var monto = cubreTodo ? factura.MontoTotal - montoPrevio : devoluciones.Sum(d => d.Importe) + itbis;
            monto = Math.Min(monto, factura.MontoTotal - montoPrevio);
            if (monto <= 0) return new ResultadoNota(false, "La factura ya fue acreditada por completo.");
            itbis = Math.Clamp(itbis, 0m, monto);

            // ---- Inventario: lo devuelto vuelve a estar a la venta --------------------------------------------
            foreach (var (linea, cantidad, _) in devoluciones.OrderBy(d => d.Linea.ProductoId))
            {
                await _context.Inventarios.Where(i => i.ProductoId == linea.ProductoId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(i => i.CantidadStock, i => i.CantidadStock + cantidad)
                        .SetProperty(i => i.UltimaActualizacion, ahora)
                        .SetProperty(i => i.ModifiedAt, ahora)
                        .SetProperty(i => i.ModifiedBy, _usuario.Nombre));
            }

            // ---- Cuenta por cobrar: la nota rebaja la deuda; lo que el cliente ya pagó queda a su favor --------
            var saldoAFavor = monto;
            var cuenta = await _context.CuentasPorCobrar.IgnoreQueryFilters().AsNoTracking()
                .Where(c => c.FacturaId == factura.Id).Select(c => new { c.Id, c.SaldoPendiente }).FirstOrDefaultAsync();
            var saldoRestante = cuenta?.SaldoPendiente;
            if (cuenta is not null)
            {
                var aplicado = Math.Min(monto, cuenta.SaldoPendiente);
                saldoAFavor = monto - aplicado;
                saldoRestante = cuenta.SaldoPendiente - aplicado;

                // Condicionado al saldo leído: si entró un cobro en medio, no se pisa; se pide reintentar.
                var filas = await _context.CuentasPorCobrar.IgnoreQueryFilters()
                    .Where(c => c.Id == cuenta.Id && c.SaldoPendiente == cuenta.SaldoPendiente)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(c => c.SaldoPendiente, c => c.SaldoPendiente - aplicado)
                        .SetProperty(c => c.ModifiedAt, ahora)
                        .SetProperty(c => c.ModifiedBy, _usuario.Nombre));
                if (filas == 0) return new ResultadoNota(false, "El saldo de la cuenta cambió mientras se procesaba la nota. Revise la factura e intente de nuevo.");

                if (saldoRestante == 0)
                {
                    await _context.CuentasPorCobrar.IgnoreQueryFilters().Where(c => c.Id == cuenta.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(c => c.EstadoCuenta, EstadoCuenta.Saldada));
                }
            }

            // ---- Documento -------------------------------------------------------------------------------------
            nota = new NotaCredito
            {
                Factura = factura,
                NumeroNota = await Secuencias.TomarInternoAsync(_context, Secuencia.NotaCredito, ahora),
                Fecha = ahora,
                Motivo = motivo,
                Monto = monto,
                MontoItbis = itbis,
                EsTotal = cubreTodo,
                SaldoAFavor = saldoAFavor,
                UsuarioId = usuarioId
            };
            foreach (var (linea, cantidad, importe) in devoluciones)
            {
                nota.Detalles.Add(new DetalleNotaCredito { DetalleVentaId = linea.Id, Cantidad = cantidad, Importe = importe });
            }

            var referencia = new ReferenciaEcf(factura.NCF ?? factura.NumeroFactura, DateOnly.FromDateTime(HoraDominicana.DesdeUtc(factura.FechaEmision)),
                cubreTodo && montoPrevio == 0 ? ReferenciaEcf.AnulaTotal : ReferenciaEcf.CorrigeMontos, motivo);
            var creado = await _emision.CrearComprobanteAsync(TipoEcf.NotaCredito, numero => new DatosEcf(
                TipoEcf.NotaCredito,
                numero.ENcf,
                DateOnly.FromDateTime(numero.Vencimiento),
                CalculoVenta.Emisor(_ecf.Emisor),
                CalculoVenta.Comprador(factura.Venta.Cliente),
                DateOnly.FromDateTime(HoraDominicana.DesdeUtc(ahora)),
                EsCredito: false,
                FechaLimitePago: null,
                devoluciones.Select((d, i) =>
                {
                    var bruto = CalculoVenta.Redondear(d.Cantidad * d.Linea.PrecioUnitario);
                    return new LineaEcf(i + 1, d.Linea.Producto.Nombre, d.Cantidad, d.Linea.PrecioUnitario, Math.Max(0m, bruto - d.Importe), d.Importe);
                }).ToList(),
                MontoGravado: monto - itbis,
                _facturacion.TasaItbis,
                itbis,
                monto,
                referencia));
            if (creado.Error is not null) return new ResultadoNota(false, creado.Error);

            nota.NCF = creado.Comprobante!.ENcf;
            nota.Comprobantes.Add(creado.Comprobante);
            _context.NotasCredito.Add(nota);

            if (cubreTodo)
            {
                factura.EstadoFactura = EstadoFactura.Anulada;
                factura.Venta.EstadoVenta = EstadoVenta.Anulada;
            }
            else if (saldoRestante == 0)
            {
                factura.EstadoFactura = EstadoFactura.Pagada;
            }

            _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "NotaCreditoEmitida", nameof(Factura), factura.NumeroFactura,
                $"Nota {nota.NumeroNota} ({nota.NCF}) por {monto:N2}{(cubreTodo ? ", anula la factura" : "")}; " +
                $"{devoluciones.Sum(d => d.Cantidad)} unidad(es) devueltas al inventario. Motivo: {motivo}"));
            await _context.SaveChangesAsync();
            await transaccion.CommitAsync();
            comprobanteId = creado.Comprobante.Id;
        }

        var envio = await _emision.EnviarAsync(comprobanteId);
        var mensaje = $"Nota de crédito {nota.NumeroNota} registrada (e-NCF {nota.NCF}) por RD$ {nota.Monto:N2}."
                      + (nota.SaldoAFavor > 0 ? $" Saldo a favor del cliente: RD$ {nota.SaldoAFavor:N2}." : string.Empty)
                      + (envio.Estado is EstadoDgii.Aceptado or EstadoDgii.AceptadoCondicional
                          ? " Confirmada por el emisor fiscal."
                          : $" La corrección fiscal aún no está confirmada. {envio.Mensaje}");

        return new ResultadoNota(true, mensaje, nota.Id, nota.NumeroNota, nota.SaldoAFavor);
    }

    /// <summary>
    /// Un E34 rechazado consume su e-NCF. Se reemite únicamente el comprobante de la misma nota;
    /// inventario, cuenta por cobrar y cantidades acreditadas ya se ajustaron al registrar la nota.
    /// </summary>
    public async Task<ResultadoNota> ReemitirAsync(int notaId)
    {
        NotaCredito nota;
        int comprobanteId;

        await using (var transaccion = await _context.Database.BeginTransactionAsync())
        {
            // Serializa dos reemisiones de la misma nota antes de leer su comprobante vigente.
            var bloqueadas = await _context.NotasCredito.IgnoreQueryFilters().Where(n => n.Id == notaId)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.ModifiedAt, DateTime.UtcNow).SetProperty(n => n.ModifiedBy, _usuario.Nombre));
            if (bloqueadas == 0) return new ResultadoNota(false, "La nota de crédito no existe.");
            _context.ChangeTracker.Clear();

            nota = await _context.NotasCredito.IgnoreQueryFilters()
                .Include(n => n.Comprobantes)
                .Include(n => n.Detalles).ThenInclude(d => d.DetalleVenta).ThenInclude(d => d.Producto)
                .Include(n => n.Factura).ThenInclude(f => f.Venta).ThenInclude(v => v.Cliente)
                .SingleAsync(n => n.Id == notaId);
            if (!PuedeVer(nota.Factura.Venta.UsuarioId)) return new ResultadoNota(false, "La nota de crédito no existe.");

            var vigente = nota.Comprobantes.OrderByDescending(c => c.Id).FirstOrDefault();
            if (vigente?.EstadoDgii != EstadoDgii.Rechazado)
            {
                return new ResultadoNota(false, "Solo se puede reemitir el comprobante de una nota de crédito rechazada.");
            }

            var primeraNota = !await _context.NotasCredito.IgnoreQueryFilters()
                .AnyAsync(n => n.FacturaId == nota.FacturaId && n.Id < nota.Id);
            var referencia = new ReferenciaEcf(nota.Factura.NCF ?? nota.Factura.NumeroFactura,
                DateOnly.FromDateTime(HoraDominicana.DesdeUtc(nota.Factura.FechaEmision)),
                nota.EsTotal && primeraNota ? ReferenciaEcf.AnulaTotal : ReferenciaEcf.CorrigeMontos, nota.Motivo);
            // El comprobante nuevo se emite hoy; la fecha de la nota debe coincidir en XML, PDF y reportes.
            var fechaAnterior = nota.Fecha;
            nota.Fecha = DateTime.UtcNow;
            var creado = await _emision.CrearComprobanteAsync(TipoEcf.NotaCredito, numero => new DatosEcf(
                TipoEcf.NotaCredito,
                numero.ENcf,
                DateOnly.FromDateTime(numero.Vencimiento),
                CalculoVenta.Emisor(_ecf.Emisor),
                CalculoVenta.Comprador(nota.Factura.Venta.Cliente),
                DateOnly.FromDateTime(HoraDominicana.DesdeUtc(nota.Fecha)),
                EsCredito: false,
                FechaLimitePago: null,
                nota.Detalles.OrderBy(d => d.Id).Select((d, i) =>
                {
                    var bruto = CalculoVenta.Redondear(d.Cantidad * d.DetalleVenta.PrecioUnitario);
                    return new LineaEcf(i + 1, d.DetalleVenta.Producto.Nombre, d.Cantidad, d.DetalleVenta.PrecioUnitario,
                        Math.Max(0m, bruto - d.Importe), d.Importe);
                }).ToList(),
                MontoGravado: nota.Monto - nota.MontoItbis,
                _facturacion.TasaItbis,
                nota.MontoItbis,
                nota.Monto,
                referencia));
            if (creado.Error is not null) return new ResultadoNota(false, creado.Error);

            nota.NCF = creado.Comprobante!.ENcf;
            nota.Comprobantes.Add(creado.Comprobante);
            _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "NotaCreditoReemitida", nameof(NotaCredito), nota.NumeroNota,
                $"e-NCF rechazado {vigente.ENcf} reemplazado por {creado.Comprobante.ENcf}; fecha anterior {fechaAnterior:O}, nueva fecha {nota.Fecha:O}."));
            await _context.SaveChangesAsync();
            await transaccion.CommitAsync();
            comprobanteId = creado.Comprobante.Id;
        }

        var envio = await _emision.EnviarAsync(comprobanteId);
        var confirmado = envio.Estado is EstadoDgii.Aceptado or EstadoDgii.AceptadoCondicional;
        return new ResultadoNota(true,
            confirmado
                ? $"Nota de crédito {nota.NumeroNota} reemitida con e-NCF {nota.NCF}; confirmada por el emisor fiscal."
                : $"Nota de crédito {nota.NumeroNota} reemitida con e-NCF {nota.NCF}. La corrección fiscal aún no está confirmada. {envio.Mensaje}",
            nota.Id, nota.NumeroNota, nota.SaldoAFavor);
    }

    private static Dictionary<int, int> CantidadesAcreditadas(Factura factura) =>
        factura.NotasCredito.SelectMany(n => n.Detalles).GroupBy(d => d.DetalleVentaId).ToDictionary(g => g.Key, g => g.Sum(d => d.Cantidad));

    public async Task<ResultadoPaginado<NotaCreditoListItemDto>> ListarAsync(int pagina)
    {
        var query = _context.NotasCredito.IgnoreQueryFilters().AsNoTracking();
        if (!MatrizPermisos.Tiene(_usuario.Rol, Permisos.VentasVerTodas))
        {
            var id = _usuario.Id ?? -1;
            query = query.Where(n => n.Factura.Venta.UsuarioId == id);
        }

        return await query
            .OrderByDescending(n => n.Fecha).ThenByDescending(n => n.Id)
            .Select(n => new NotaCreditoListItemDto(
                n.Id, n.NumeroNota, n.NCF, n.Fecha, n.FacturaId, n.Factura.NumeroFactura, n.Factura.NCF,
                n.Factura.Venta.Cliente.NombreCompleto, n.Monto, n.EsTotal,
                n.Comprobantes.OrderByDescending(c => c.Id).Select(c => (EstadoDgii?)c.EstadoDgii).FirstOrDefault()))
            .PaginarAsync(pagina, ConsultaListado.TamanoPaginaPorDefecto);
    }

    public async Task<NotaCreditoDetalleDto?> ObtenerAsync(int id)
    {
        var nota = await _context.NotasCredito.IgnoreQueryFilters().AsNoTracking()
            .Include(n => n.Detalles).ThenInclude(d => d.DetalleVenta).ThenInclude(d => d.Producto)
            .Include(n => n.Factura).ThenInclude(f => f.Venta).ThenInclude(v => v.Cliente)
            .Include(n => n.Usuario)
            .Include(n => n.Comprobantes)
            .FirstOrDefaultAsync(n => n.Id == id);
        if (nota is null || !PuedeVer(nota.Factura.Venta.UsuarioId)) return null;

        var cliente = nota.Factura.Venta.Cliente;
        var comprobante = nota.Comprobantes.OrderByDescending(c => c.Id).FirstOrDefault();
        // El ITBIS de la nota se calculó sobre el total devuelto; la columna de las líneas se reparte para que sume
        // exactamente ese total (defecto de la auditoría de la Parte 3: podían diferir en un centavo).
        var detalles = nota.Detalles.OrderBy(d => d.Id).ToList();
        var itbisLineas = CalculoVenta.RepartirItbis(detalles.Select(d => d.Importe).ToList(), _facturacion.TasaItbis, nota.MontoItbis);
        var fecha = HoraDominicana.DesdeUtc(nota.Fecha);
        var url = comprobante is null
            ? null
            : GeneradorQr.UrlConsulta(new DatosTimbre(_ecf.Emisor.Rnc, cliente.NumeroDocumento, comprobante.ENcf, DateOnly.FromDateTime(fecha),
                nota.Monto, comprobante.FechaFirma, comprobante.CodigoSeguridad, comprobante.EsResumen));

        var documento = new DocumentoFiscalDto
        {
            Titulo = TipoEcf.NotaCredito.Texto(),
            NumeroInterno = nota.NumeroNota,
            ENcf = nota.NCF,
            FechaEmision = fecha,
            Emisor = _ecf.Emisor,
            Cliente = CalculoVenta.NombreFiscal(cliente),
            DocumentoCliente = cliente.NumeroDocumento,
            DireccionCliente = cliente.Direccion,
            Condicion = nota.EsTotal ? "Anula la factura" : "Devolución parcial",
            Vendedor = nota.Usuario.NombreCompleto,
            Lineas = detalles
                .Select((d, i) => new LineaDocumentoDto(d.DetalleVenta.Producto.CodigoSKU, d.DetalleVenta.Producto.Nombre, d.Cantidad, d.DetalleVenta.PrecioUnitario,
                    Math.Max(0m, CalculoVenta.Redondear(d.Cantidad * d.DetalleVenta.PrecioUnitario) - d.Importe),
                    itbisLineas[i], d.Importe))
                .ToList(),
            SubTotal = nota.Monto - nota.MontoItbis,
            TasaItbis = _facturacion.TasaItbis,
            Itbis = nota.MontoItbis,
            Total = nota.Monto,
            CodigoSeguridad = comprobante?.CodigoSeguridad,
            FechaFirma = comprobante?.FechaFirma,
            EstadoDgii = comprobante?.EstadoDgii,
            UrlConsulta = url,
            QrPng = url is null ? null : GeneradorQr.Png(url),
            ENcfModificado = nota.Factura.NCF ?? nota.Factura.NumeroFactura,
            Motivo = nota.Motivo
        };

        return new NotaCreditoDetalleDto(nota.Id, nota.FacturaId, nota.Factura.NumeroFactura, nota.SaldoAFavor, nota.EsTotal,
            comprobante is null ? null : FacturacionService.ADto(comprobante), documento);
    }

    public async Task<string?> ObtenerXmlAsync(int id)
    {
        var nota = await _context.NotasCredito.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.Id == id)
            .Select(n => new { n.Factura.Venta.UsuarioId, Xml = n.Comprobantes.OrderByDescending(c => c.Id).Select(c => c.XmlFirmado).FirstOrDefault() })
            .FirstOrDefaultAsync();

        return nota is null || !PuedeVer(nota.UsuarioId) ? null : nota.Xml;
    }
}
