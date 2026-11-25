using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Ecf;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Mensajeria;
using NovaTech.Application.Options;
using NovaTech.Application.Validation;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria.Eventos;

namespace NovaTech.Application.Services;

public class FacturacionService : IFacturacionService
{
    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;
    private readonly FacturacionOptions _facturacion;
    private readonly EcfOptions _ecf;
    // Opcional, igual que en EmisionService: sin bandeja el cobro funciona igual, pero no se publica PagoRegistrado.
    private readonly IBandejaSalida? _bandejaSalida;

    public FacturacionService(ApplicationDbContext context, IUsuarioActual usuario, IOptions<FacturacionOptions> facturacion, IOptions<EcfOptions> ecf,
        IBandejaSalida? bandejaSalida = null)
    {
        _context = context;
        _usuario = usuario;
        _facturacion = facturacion.Value;
        _ecf = ecf.Value;
        _bandejaSalida = bandejaSalida;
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
            Lineas = CalculoVenta.LineasDocumento(venta.Detalles, _facturacion.TasaItbis, venta.ImpuestoTotal),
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
                .Select(p => new PagoDto(p.Fecha, p.Monto, p.MetodoPago, p.Referencia, p.CreatedBy, p.Id, p.NumeroRecibo)).ToList(),
            factura.NotasCredito.OrderBy(n => n.Id)
                .Select(n => new NotaCreditoResumenDto(n.Id, n.NumeroNota, n.NCF, n.Fecha, n.Monto, n.EsTotal, n.Motivo)).ToList(),
            documento,
            venta.ClienteId);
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
                c.UltimoPago,
                c.ClienteId,
                c.Pagos.OrderByDescending(p => p.Id).Select(p => (int?)p.Id).FirstOrDefault(),
                c.Pagos.OrderByDescending(p => p.Id).Select(p => p.NumeroRecibo).FirstOrDefault()))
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

    public const int LongitudMaximaReferencia = 60;

    /// <summary>
    /// Registra un cobro y emite su recibo de ingreso. Es idempotente por <see cref="PagoCuentaViewModel.ClaveOperacion"/>:
    /// un doble clic o un reintento con la misma clave devuelve el recibo ya emitido sin rebajar el saldo dos veces.
    /// Hay dos barreras, igual que en las ventas: la búsqueda previa de la clave y, ante dos envíos simultáneos,
    /// el índice único de <c>Pagos.ClaveOperacion</c>, que revierte la transacción del segundo.
    /// </summary>
    public async Task<ResultadoPago> RegistrarPagoAsync(PagoCuentaViewModel pago)
    {
        var clave = pago.ClaveOperacion is { } c && c != Guid.Empty ? c : Guid.NewGuid();

        // Primera barrera: va antes de validar el saldo, porque después del primer cobro la cuenta puede estar
        // saldada y el reintento terminaría en un error confuso en lugar de mostrar su recibo.
        if (await BuscarCobroPorClaveAsync(clave, pago.CuentaId) is { } previo) return previo;

        var monto = decimal.Round(pago.Monto, 2, MidpointRounding.AwayFromZero);
        if (monto <= 0) return new ResultadoPago(false, "El monto del pago debe ser mayor a 0.");
        // Defectos de la auditoría de la Parte 3: el servicio confiaba en la validación del formulario. Un entero
        // cualquiera en MetodoPago o una referencia larga llegaban a la base de datos (SQL Server la habría rechazado
        // con una excepción; SQLite la guardaba).
        if (!Enum.IsDefined(pago.MetodoPago)) return new ResultadoPago(false, "El método de pago indicado no es válido.");
        if (pago.MetodoPago == MetodoPago.Credito) return new ResultadoPago(false, "Un cobro no puede registrarse con método de pago Crédito.");
        var referencia = string.IsNullOrWhiteSpace(pago.Referencia) ? null : pago.Referencia.Trim();
        if (referencia is { Length: > LongitudMaximaReferencia }) return new ResultadoPago(false, $"La referencia no puede exceder los {LongitudMaximaReferencia} caracteres.");

        var cuenta = await _context.CuentasPorCobrar
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.Id == pago.CuentaId)
            .Select(c => new { c.Id, c.FacturaId, c.ClienteId, c.SaldoPendiente, Factura = c.Factura.NumeroFactura })
            .FirstOrDefaultAsync();

        if (cuenta is null) return new ResultadoPago(false, "La cuenta por cobrar no existe.");
        if (cuenta.SaldoPendiente <= 0) return new ResultadoPago(false, "La cuenta ya está saldada.");
        if (monto > cuenta.SaldoPendiente) return new ResultadoPago(false, $"El pago excede el saldo pendiente ({cuenta.SaldoPendiente:N2}).");

        Pago registrado;
        decimal saldo;
        try
        {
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
                // Defecto de la revisión adversarial de la Parte 3: en un doble clic sobre el saldo completo, el primer
                // envío confirma y el UPDATE del segundo ya no encuentra saldo. Si fue la misma clave, el cobro existe:
                // se devuelve su recibo en vez de «el saldo cambió», que haría al cajero cobrar otra vez.
                if (await BuscarCobroPorClaveAsync(clave, cuenta.Id) is { } ganador) return ganador;
                return new ResultadoPago(false, "El saldo cambió mientras se procesaba el pago. Revise la cuenta e intente de nuevo.");
            }

            saldo = await _context.CuentasPorCobrar.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == cuenta.Id).Select(c => c.SaldoPendiente).SingleAsync();
            if (saldo == 0)
            {
                await _context.CuentasPorCobrar.Where(c => c.Id == cuenta.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.EstadoCuenta, EstadoCuenta.Saldada));
                await _context.Facturas.IgnoreQueryFilters().Where(f => f.Id == cuenta.FacturaId)
                    .ExecuteUpdateAsync(s => s.SetProperty(f => f.EstadoFactura, EstadoFactura.Pagada));
            }

            registrado = new Pago
            {
                CuentaPorCobrarId = cuenta.Id,
                Fecha = ahora,
                Monto = monto,
                MetodoPago = pago.MetodoPago,
                Referencia = referencia,
                UsuarioId = _usuario.Id,
                CreatedBy = _usuario.Nombre,
                ClaveOperacion = clave,
                // El saldo anterior se lee después del UPDATE, con la fila ya bloqueada: es exacto aunque haya
                // cobros simultáneos sobre la misma cuenta.
                SaldoAnterior = saldo + monto,
                NumeroRecibo = await Secuencias.TomarReciboAsync(_context)
            };
            _context.Pagos.Add(registrado);
            _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "PagoRegistrado", nameof(CuentaPorCobrar), cuenta.Id.ToString(),
                $"Recibo {registrado.NumeroRecibo}, factura {cuenta.Factura}, pago {monto:N2} ({pago.MetodoPago}{(referencia is null ? "" : $", ref. {referencia}")}), saldo restante {saldo:N2}."));
            await _context.SaveChangesAsync();

            // Evento PagoRegistrado (recibo por correo en el Worker). Va en la misma transacción que el cobro, así que
            // existe si y solo si el cobro se confirmó, y solo aquí: un reintento idempotente o el camino de la carrera
            // ya devolvieron el cobro existente más arriba y nunca llegan a este punto. Necesita el Id del pago, que
            // la base asigna en el primer SaveChanges; por eso son dos guardados dentro de la misma transacción.
            if (_bandejaSalida is not null)
            {
                _bandejaSalida.Agregar(new PagoRegistrado(Guid.NewGuid(), ahora, registrado.Id, registrado.NumeroRecibo!, cuenta.Id,
                    cuenta.FacturaId, cuenta.Factura, cuenta.ClienteId, monto, saldo, pago.MetodoPago.ToString(), _usuario.Id));
                await _context.SaveChangesAsync();
            }

            await transaccion.CommitAsync();
        }
        catch (DbUpdateException)
        {
            // Segunda barrera: otra solicitud con la misma clave ganó la carrera; esta transacción ya se revirtió.
            _context.ChangeTracker.Clear();
            if (await BuscarCobroPorClaveAsync(clave, pago.CuentaId) is { } concurrente) return concurrente;
            throw;
        }

        var mensaje = saldo == 0 ? "La cuenta quedó saldada." : $"Saldo restante: {saldo:N2}.";
        return new ResultadoPago(true, $"Pago registrado con el recibo {registrado.NumeroRecibo}. {mensaje}", saldo, registrado.Id, registrado.NumeroRecibo);
    }

    /// <summary>
    /// Busca el cobro ya registrado con la clave. La clave solo cuenta como reintento si es de la misma cuenta:
    /// si llega con otra cuenta (formulario manipulado o un cliente de API que reutiliza claves), se rechaza sin
    /// cobrar y sin revelar el recibo ajeno. Defecto de la revisión adversarial de la Parte 3: antes respondía
    /// «el cobro ya había sido registrado» y la segunda cuenta quedaba sin cobrar aunque el cajero viera un éxito.
    /// </summary>
    private async Task<ResultadoPago?> BuscarCobroPorClaveAsync(Guid clave, int cuentaId)
    {
        var previo = await _context.Pagos.AsNoTracking()
            .Where(p => p.ClaveOperacion == clave)
            .Select(p => new { p.Id, p.NumeroRecibo, p.CuentaPorCobrarId, p.CuentaPorCobrar.SaldoPendiente })
            .FirstOrDefaultAsync();

        if (previo is not null && previo.CuentaPorCobrarId != cuentaId)
            return new ResultadoPago(false, "La clave de operación ya se usó en el cobro de otra cuenta. Recargue la pantalla e intente de nuevo.");

        return previo is null
            ? null
            : new ResultadoPago(true, $"El cobro ya había sido registrado con el recibo {previo.NumeroRecibo}; no se cobró de nuevo.",
                previo.SaldoPendiente, previo.Id, previo.NumeroRecibo, EsReintento: true);
    }

    // ----------------------------------------------------------------------------------------------------------
    // Recibo de ingreso
    // ----------------------------------------------------------------------------------------------------------

    /// <summary>Recibo de un cobro, con el mismo alcance que la factura: un vendedor solo ve los de sus ventas.</summary>
    public async Task<ReciboDto?> ObtenerReciboAsync(int pagoId)
    {
        var visibles = FacturasVisibles();
        var pago = await _context.Pagos.AsNoTracking()
            .Where(p => p.Id == pagoId && visibles.Any(f => f.Id == p.CuentaPorCobrar.FacturaId))
            .Select(p => new
            {
                p.Id,
                p.NumeroRecibo,
                p.Fecha,
                p.Monto,
                p.MetodoPago,
                p.Referencia,
                p.UsuarioId,
                p.CreatedBy,
                p.SaldoAnterior,
                p.CuentaPorCobrarId,
                p.CuentaPorCobrar.MontoOriginal,
                p.CuentaPorCobrar.FacturaId
            })
            .FirstOrDefaultAsync();
        if (pago is null) return null;

        var factura = await _context.Facturas.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.Id == pago.FacturaId)
            .Select(f => new { f.NumeroFactura, f.NCF, f.MontoTotal, f.Venta.Cliente })
            .SingleAsync();
        var cajero = pago.UsuarioId is { } uid
            ? await _context.Usuarios.IgnoreQueryFilters().Where(u => u.Id == uid).Select(u => u.NombreCompleto).FirstOrDefaultAsync()
            : null;

        return new ReciboDto
        {
            PagoId = pago.Id,
            // Un cobro anterior a la versión 3.0 no tiene número: se muestra con su identificador, sin inventar uno.
            NumeroRecibo = pago.NumeroRecibo ?? $"S/N-{pago.Id}",
            Fecha = HoraDominicana.DesdeUtc(pago.Fecha),
            Emisor = _ecf.Emisor,
            ClienteId = factura.Cliente.Id,
            Cliente = CalculoVenta.NombreFiscal(factura.Cliente),
            DocumentoCliente = factura.Cliente.NumeroDocumento,
            DireccionCliente = factura.Cliente.Direccion,
            FacturaId = pago.FacturaId,
            NumeroFactura = factura.NumeroFactura,
            NcfFactura = factura.NCF,
            MontoFactura = factura.MontoTotal,
            SaldoAnterior = pago.SaldoAnterior ?? await SaldoAnteriorHistoricoAsync(pago.CuentaPorCobrarId, pago.FacturaId, pago.MontoOriginal, pago.Fecha, pago.Id),
            Monto = pago.Monto,
            MetodoPago = pago.MetodoPago,
            Referencia = pago.Referencia,
            Cajero = cajero ?? pago.CreatedBy ?? "Sistema",
            MontoEnLetras = MontoEnLetras.Convertir(pago.Monto)
        };
    }

    /// <summary>Para cobros anteriores a la 3.0 (sin saldo congelado): monto original menos lo abonado antes de este cobro.</summary>
    private async Task<decimal> SaldoAnteriorHistoricoAsync(int cuentaId, int facturaId, decimal montoOriginal, DateTime fecha, int pagoId)
    {
        var pagos = await _context.Pagos.AsNoTracking()
            .Where(p => p.CuentaPorCobrarId == cuentaId && (p.Fecha < fecha || (p.Fecha == fecha && p.Id < pagoId)))
            .Select(p => p.Monto).ToListAsync();
        var notas = await _context.NotasCredito.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.FacturaId == facturaId && n.Fecha < fecha)
            .Select(n => n.Monto - n.SaldoAFavor).ToListAsync();
        return montoOriginal - pagos.Sum() - notas.Sum();
    }

    // ----------------------------------------------------------------------------------------------------------
    // Indicadores de la cabecera de Facturación
    // ----------------------------------------------------------------------------------------------------------

    /// <summary>
    /// // DECISIÓN DEL EQUIPO: ventana del DSO. Se usa el método estándar (saldo de CxC ÷ ventas a crédito del
    /// período × días del período) con los últimos 90 días, que suaviza los meses atípicos sin esconder la tendencia.
    /// </summary>
    public const int DiasVentanaDso = 90;

    public const int CantidadMorosos = 5;

    /// <summary>
    /// Indicadores que cualquier software de facturación muestra en su tablero: facturado y cobrado en el mes, la
    /// cartera abierta y vencida, el DSO y los clientes con más deuda vencida. Respetan el alcance del usuario: un
    /// vendedor ve los de sus propias ventas.
    /// </summary>
    public async Task<IndicadoresFacturacionDto> ObtenerIndicadoresAsync()
    {
        var hoy = HoraDominicana.Hoy();
        var inicioMesLocal = new DateOnly(hoy.Year, hoy.Month, 1);
        var inicioMes = HoraDominicana.InicioUtc(inicioMesLocal);
        var inicioDso = HoraDominicana.InicioUtc(DateOnly.FromDateTime(hoy).AddDays(-(DiasVentanaDso - 1)));
        var visibles = FacturasVisibles();

        // Las sumas de decimales se hacen en memoria: SQLite (pruebas) no las admite en SQL.
        var facturasMes = await visibles.Where(f => f.FechaEmision >= inicioMes)
            .Select(f => new { f.MontoTotal, f.MetodoPago }).ToListAsync();
        var notasMes = await _context.NotasCredito.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.Fecha >= inicioMes && visibles.Any(f => f.Id == n.FacturaId))
            .Select(n => n.Monto).ToListAsync();
        var cobrosMes = await _context.Pagos.AsNoTracking()
            .Where(p => p.Fecha >= inicioMes && visibles.Any(f => f.Id == p.CuentaPorCobrar.FacturaId))
            .Select(p => p.Monto).ToListAsync();

        var abiertas = await _context.CuentasPorCobrar.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.SaldoPendiente > 0 && visibles.Any(f => f.Id == c.FacturaId))
            .Select(c => new { c.ClienteId, Cliente = c.Cliente.NombreCompleto, c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta })
            .ToListAsync();
        var vencidas = abiertas
            .Where(c => PoliticaCobranza.EstaVencida(c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta, hoy))
            .ToList();

        var creditoVentana = await visibles.Where(f => f.MetodoPago == MetodoPago.Credito && f.FechaEmision >= inicioDso)
            .Select(f => new { f.MontoTotal, Notas = f.NotasCredito.Select(n => n.Monto).ToList() }).ToListAsync();
        var ventasCredito = creditoVentana.Sum(f => f.MontoTotal - f.Notas.Sum());
        var cxcAbierta = abiertas.Sum(c => c.SaldoPendiente);

        return new IndicadoresFacturacionDto
        {
            InicioMes = inicioMesLocal,
            FacturadoMes = facturasMes.Sum(f => f.MontoTotal),
            FacturasMes = facturasMes.Count,
            NotasCreditoMes = notasMes.Sum(),
            // Lo que entró a caja: ventas de contado más cobros de cuentas por cobrar.
            CobradoMes = facturasMes.Where(f => f.MetodoPago != MetodoPago.Credito).Sum(f => f.MontoTotal) + cobrosMes.Sum(),
            CxcAbierta = cxcAbierta,
            CxcVencida = vencidas.Sum(c => c.SaldoPendiente),
            Dso = ventasCredito > 0 ? decimal.Round(cxcAbierta / ventasCredito * DiasVentanaDso, 1, MidpointRounding.AwayFromZero) : null,
            DiasVentanaDso = DiasVentanaDso,
            Morosos = vencidas
                .GroupBy(c => new { c.ClienteId, c.Cliente })
                .Select(g => new ClienteMorosoDto(g.Key.ClienteId, g.Key.Cliente, g.Sum(c => c.SaldoPendiente),
                    g.Max(c => PoliticaCobranza.DiasVencida(c.SaldoPendiente, c.FechaVencimiento, hoy)), g.Count()))
                .OrderByDescending(m => m.SaldoVencido).ThenBy(m => m.Cliente, StringComparer.CurrentCulture)
                .Take(CantidadMorosos)
                .ToList()
        };
    }

    internal static int DiasVencida(decimal saldo, DateTime vencimiento, DateTime hoy) => PoliticaCobranza.DiasVencida(saldo, vencimiento, hoy);
}
