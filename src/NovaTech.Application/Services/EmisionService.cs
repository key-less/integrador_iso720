using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Ecf;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Mensajeria;
using NovaTech.Application.Options;
using NovaTech.Application.Validation;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Mensajeria.Eventos;

namespace NovaTech.Application.Services;

/// <summary>
/// Convierte una prefactura en factura electrónica. Trabaja en dos etapas a propósito:
/// 1) una transacción de base de datos que descuenta inventario, numera, firma y guarda; o todo o nada;
/// 2) el envío a la DGII, ya fuera de la transacción, para que una red lenta nunca mantenga filas bloqueadas.
/// Si el envío falla, la factura existe y su comprobante queda pendiente de reenvío.
/// </summary>
public class EmisionService : IEmisionService
{
    private const string MensajeFirma = "No se pudo firmar el comprobante electrónico. Verifique el certificado de firma configurado.";

    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;
    private readonly FacturacionOptions _facturacion;
    private readonly EcfOptions _ecf;
    private readonly FirmadorXml _firmador;
    private readonly IEmisorEcf _emisor;
    private readonly IBandejaSalida? _bandejaSalida;

    /// <param name="bandejaSalida">Outbox de eventos (Parte 3). Es opcional a propósito: la Web siempre lo registra,
    /// pero la semilla de datos históricos y las pruebas que no lo necesitan crean el servicio sin él, y en ese
    /// caso no se publica <see cref="VentaRealizada"/>.</param>
    public EmisionService(ApplicationDbContext context, IUsuarioActual usuario, IOptions<FacturacionOptions> facturacion,
        IOptions<EcfOptions> ecf, FirmadorXml firmador, IEmisorEcf emisor, IBandejaSalida? bandejaSalida = null)
    {
        _bandejaSalida = bandejaSalida;
        _context = context;
        _usuario = usuario;
        _facturacion = facturacion.Value;
        _ecf = ecf.Value;
        _firmador = firmador;
        _emisor = emisor;
    }

    // ----------------------------------------------------------------------------------------------------------
    // Emisión
    // ----------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Autorizar una venta pendiente es emitirla: exige <c>Ventas.Autorizar</c> y que quien autoriza no sea quien vendió.
    /// La regla vive aquí, no en la pantalla, para que ninguna entrada (Web, API) pueda saltársela.
    /// </summary>
    public async Task<ResultadoVenta> EmitirAsync(int ventaId, decimal? totalConfirmado = null)
    {
        if (!PoliticaAutorizacion.PuedeRevisar(_usuario))
        {
            return new ResultadoVenta(false, PoliticaAutorizacion.MensajeSinPermiso, Motivo: MotivoRechazoVenta.AutorizacionNoPermitida);
        }

        ResultadoVenta resultado;
        int? comprobanteId;

        await using (var transaccion = await _context.Database.BeginTransactionAsync())
        {
            (resultado, comprobanteId) = await EmitirEnTransaccionAsync(ventaId, totalConfirmado, esAutorizacion: true);
            if (!resultado.Exito)
            {
                await transaccion.RollbackAsync();
                _context.ChangeTracker.Clear();
                return resultado;
            }

            await transaccion.CommitAsync();
        }

        return await ConEnvioAsync(resultado, comprobanteId!.Value);
    }

    public async Task<ResultadoVenta> EmitirDirectoAsync(VentaCreateViewModel model)
    {
        if (_usuario.Id is not { } usuarioId) return new ResultadoVenta(false, "No se pudo identificar al usuario que registra la venta.", Motivo: MotivoRechazoVenta.Validacion);

        // Idempotencia, primera barrera: si esta clave ya generó una venta, se devuelve esa venta sin repetir nada.
        if (await BuscarPorClaveAsync(model.ClaveOperacion) is { } previa) return previa;

        ResultadoVenta resultado;
        int? comprobanteId;
        try
        {
            await using var transaccion = await _context.Database.BeginTransactionAsync();

            var construido = await ConstructorPrefactura.ConstruirAsync(_context, _usuario.Rol, model);
            if (construido.Error is not null) return new ResultadoVenta(false, construido.Error, Motivo: construido.Motivo);

            var venta = new Venta
            {
                // Número provisional: la emisión, dentro de esta misma transacción, lo reemplaza por el definitivo.
                NumeroVenta = $"TMP-{Guid.NewGuid():N}"[..30],
                ClaveOperacion = model.ClaveOperacion,
                ClienteId = construido.Cliente!.Id,
                UsuarioId = usuarioId,
                MetodoPago = model.MetodoPago,
                DiasCredito = model.DiasCredito,
                EstadoVenta = EstadoVenta.Pendiente
            };
            foreach (var linea in construido.Lineas!) venta.Detalles.Add(linea);
            CalculoVenta.AplicarTotales(venta, venta.Detalles, _facturacion.TasaItbis);
            _context.Ventas.Add(venta);
            await _context.SaveChangesAsync();

            (resultado, comprobanteId) = await EmitirEnTransaccionAsync(venta.Id);
            if (!resultado.Exito)
            {
                await transaccion.RollbackAsync();
                _context.ChangeTracker.Clear();
                return resultado;
            }

            await transaccion.CommitAsync();
        }
        catch (DbUpdateException)
        {
            // Segunda barrera: el índice único de la clave rechazó una solicitud simultánea con la misma clave.
            _context.ChangeTracker.Clear();
            if (await BuscarPorClaveAsync(model.ClaveOperacion) is { } concurrente) return concurrente;
            throw;
        }

        return await ConEnvioAsync(resultado, comprobanteId!.Value);
    }

    private async Task<ResultadoVenta> ConEnvioAsync(ResultadoVenta resultado, int comprobanteId)
    {
        var envio = await EnviarAsync(comprobanteId);
        return envio.Estado == EstadoDgii.Aceptado
            ? resultado
            : resultado with { Mensaje = $"{resultado.Mensaje} Atención: {envio.Mensaje}" };
    }

    /// <summary>Etapa 1. Debe llamarse con una transacción abierta; si devuelve fallo, el llamador la revierte.</summary>
    /// <param name="esAutorizacion">Verdadero cuando otra persona autoriza una venta pendiente; falso solo en la emisión
    /// directa de la semilla de demostración.</param>
    private async Task<(ResultadoVenta Resultado, int? ComprobanteId)> EmitirEnTransaccionAsync(int ventaId, decimal? totalConfirmado = null, bool esAutorizacion = false)
    {
        var ahora = DateTime.UtcNow;

        // UPDATE condicionado: de dos emisiones simultáneas de la misma prefactura solo una afecta la fila.
        var filas = await _context.Ventas
            .IgnoreQueryFilters()
            .AlcanceDeVentas(_usuario)
            .Where(v => v.Id == ventaId && v.EstadoVenta == EstadoVenta.Pendiente)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.EstadoVenta, EstadoVenta.Facturada));
        // Sin filas afectadas, lo normal es que otra solicitud ya la emitiera: se clasifica como concurrencia.
        if (filas == 0) return (new ResultadoVenta(false, "La prefactura no existe o ya fue emitida.", Motivo: MotivoRechazoVenta.Concurrencia), null);

        _context.ChangeTracker.Clear();
        var venta = await _context.Ventas.IgnoreQueryFilters().Include(v => v.Detalles).SingleAsync(v => v.Id == ventaId);

        if (esAutorizacion)
        {
            if (PoliticaAutorizacion.ImpedimentoParaAutorizar(_usuario, venta.UsuarioId) is { } impedimento)
            {
                return Fallo(impedimento, MotivoRechazoVenta.AutorizacionNoPermitida);
            }

            venta.RevisadaPorId = _usuario.Id;
            venta.FechaRevision = ahora;
        }

        // ---- Validaciones con los datos de hoy, no con los del día en que se guardó la prefactura -----------
        var cliente = await _context.Clientes.FirstOrDefaultAsync(c => c.Id == venta.ClienteId);
        if (cliente is null) return Fallo("El cliente seleccionado no existe o está inactivo.", MotivoRechazoVenta.ClienteNoDisponible);

        var ids = venta.Detalles.Select(d => d.ProductoId).ToList();
        var productos = await _context.Productos.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        if (productos.Count != ids.Count) return Fallo("Uno de los productos seleccionados no existe o está inactivo.", MotivoRechazoVenta.ProductoNoDisponible);

        if (ConstructorPrefactura.DescuentoExcedido(_usuario.Rol, venta.Detalles.Select(d => (productos[d.ProductoId].CodigoSKU, d.DescuentoPorcentaje))) is { } descuento)
        {
            return Fallo(descuento, MotivoRechazoVenta.DescuentoNoPermitido);
        }

        foreach (var linea in venta.Detalles) CalculoVenta.AplicarPrecio(linea, productos[linea.ProductoId].PrecioUnitario);
        CalculoVenta.AplicarTotales(venta, venta.Detalles, _facturacion.TasaItbis);

        if (totalConfirmado is { } importe && venta.TotalGeneral != importe)
        {
            return Fallo("El total cambió desde la vista previa. Revise la prefactura y confirme el importe actualizado.", MotivoRechazoVenta.Validacion);
        }

        var esCredito = venta.MetodoPago == MetodoPago.Credito;
        if (esCredito && await CreditoRechazadoAsync(cliente, venta.TotalGeneral) is { } credito) return Fallo(credito, MotivoRechazoVenta.CreditoNoPermitido);

        // ---- Inventario ---------------------------------------------------------------------------------------
        foreach (var linea in venta.Detalles.OrderBy(d => d.ProductoId))
        {
            // La verificación de existencia y el descuento son una sola operación atómica en la base de datos:
            // dos ventas simultáneas por la última unidad no pueden ganar ambas.
            var cantidad = linea.Cantidad;
            var actualizadas = await _context.Inventarios
                .Where(i => i.ProductoId == linea.ProductoId && i.CantidadStock >= cantidad)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.CantidadStock, i => i.CantidadStock - cantidad)
                    .SetProperty(i => i.UltimaActualizacion, ahora)
                    .SetProperty(i => i.ModifiedAt, ahora)
                    .SetProperty(i => i.ModifiedBy, _usuario.Nombre));

            if (actualizadas == 0)
            {
                var producto = productos[linea.ProductoId];
                return Fallo($"Existencia insuficiente de {producto.CodigoSKU} - {producto.Nombre}. La venta no fue registrada.", MotivoRechazoVenta.StockInsuficiente);
            }
        }

        // ---- Numeración y documentos --------------------------------------------------------------------------
        venta.NumeroVenta = await Secuencias.TomarInternoAsync(_context, Secuencia.Venta, ahora);
        venta.FechaVenta = ahora;

        var hoy = HoraDominicana.Hoy(ahora);
        var factura = new Factura
        {
            Venta = venta,
            UsuarioEmisorId = _usuario.Id,
            NumeroFactura = await Secuencias.TomarInternoAsync(_context, Secuencia.Factura, ahora),
            FechaEmision = ahora,
            FechaVencimiento = esCredito ? hoy.AddDays(venta.DiasCredito) : hoy,
            MontoTotal = venta.TotalGeneral,
            MetodoPago = venta.MetodoPago,
            EstadoFactura = esCredito ? EstadoFactura.Emitida : EstadoFactura.Pagada
        };

        var tipo = CalculoVenta.TipoPara(cliente.TipoDocumento);
        var comprobante = await CrearComprobanteAsync(tipo, n => DatosDeFactura(venta, cliente, factura, tipo, n));
        if (comprobante.Error is not null) return Fallo(comprobante.Error, comprobante.Motivo);

        factura.NCF = comprobante.Comprobante!.ENcf;
        factura.Comprobantes.Add(comprobante.Comprobante);
        _context.Facturas.Add(factura);

        if (esCredito)
        {
            _context.CuentasPorCobrar.Add(new CuentaPorCobrar
            {
                Factura = factura,
                ClienteId = cliente.Id,
                MontoOriginal = venta.TotalGeneral,
                SaldoPendiente = venta.TotalGeneral,
                FechaVencimiento = factura.FechaVencimiento,
                EstadoCuenta = EstadoCuenta.AlDia
            });
        }

        if (esAutorizacion)
        {
            _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "VentaAutorizada", nameof(Venta), venta.NumeroVenta,
                $"Autorizada por {_usuario.Nombre}; vendedor (usuario {venta.UsuarioId}). Inventario descontado al autorizar."));
        }

        _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "VentaRegistrada", nameof(Venta), venta.NumeroVenta,
            $"Factura {factura.NumeroFactura} ({factura.NCF}), cliente {cliente.NombreCompleto}, {venta.Detalles.Count} línea(s), total {venta.TotalGeneral:N2}, {venta.MetodoPago}."));

        // Outbox (Parte 3): el evento se graba con este mismo SaveChanges, dentro de la transacción de emisión;
        // si la emisión se revierte, el evento desaparece con ella. El usuario del evento es quien vendió, no quien autorizó.
        _bandejaSalida?.Agregar(new VentaRealizada(Guid.NewGuid(), ahora, venta.Id, cliente.Id, ahora, venta.TotalGeneral,
            venta.NumeroVenta, factura.NumeroFactura, factura.NCF, venta.MetodoPago.ToString(), venta.UsuarioId));

        await _context.SaveChangesAsync();

        return (new ResultadoVenta(true, $"Venta {venta.NumeroVenta} registrada y facturada ({factura.NumeroFactura}, e-NCF {factura.NCF}).",
            venta.Id, venta.NumeroVenta, factura.NumeroFactura, FacturaId: factura.Id), comprobante.Comprobante.Id);

        static (ResultadoVenta, int?) Fallo(string mensaje, MotivoRechazoVenta motivo) => (new ResultadoVenta(false, mensaje, Motivo: motivo), null);
    }

    private async Task<string?> CreditoRechazadoAsync(Cliente cliente, decimal total)
    {
        var hoy = HoraDominicana.Hoy();
        var abiertas = await _context.CuentasPorCobrar
            .Where(c => c.ClienteId == cliente.Id && c.SaldoPendiente > 0)
            .Select(c => new { c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta })
            .ToListAsync();
        var saldo = abiertas.Sum(c => c.SaldoPendiente);
        // Defecto de la auditoría de la Parte 3: una cuenta en litigio bloqueaba el crédito aunque el reporte de CxC
        // no la contara como vencida. Ahora las dos pantallas y la emisión usan la misma regla.
        var vencidas = abiertas.Any(c => PoliticaCobranza.EstaVencida(c.SaldoPendiente, c.FechaVencimiento, c.EstadoCuenta, hoy));

        if (PoliticaVentas.CreditoPermitido(cliente.LimiteCredito, saldo, total, vencidas)) return null;

        return vencidas
            ? "El cliente tiene cuentas vencidas; debe ponerse al día antes de recibir más crédito."
            : $"La venta excede el crédito disponible del cliente (límite {cliente.LimiteCredito:N2}, pendiente {saldo:N2}).";
    }

    private DatosEcf DatosDeFactura(Venta venta, Cliente cliente, Factura factura, TipoEcf tipo, Secuencias.NumeroFiscal numero) => new(
        tipo,
        numero.ENcf,
        DateOnly.FromDateTime(numero.Vencimiento),
        CalculoVenta.Emisor(_ecf.Emisor),
        CalculoVenta.Comprador(cliente),
        DateOnly.FromDateTime(HoraDominicana.DesdeUtc(factura.FechaEmision)),
        factura.MetodoPago == MetodoPago.Credito,
        factura.MetodoPago == MetodoPago.Credito ? DateOnly.FromDateTime(factura.FechaVencimiento) : null,
        venta.Detalles.OrderBy(d => d.ProductoId)
            .Select((d, i) => new LineaEcf(i + 1, d.Producto.Nombre, d.Cantidad, d.PrecioUnitario, d.Descuento, d.SubTotalLinea))
            .ToList(),
        venta.SubTotal,
        _facturacion.TasaItbis,
        venta.ImpuestoTotal,
        venta.TotalGeneral);

    // ----------------------------------------------------------------------------------------------------------
    // Comprobante: numeración fiscal + XML + firma
    // ----------------------------------------------------------------------------------------------------------

    internal sealed record ComprobanteCreado(ComprobanteElectronico? Comprobante, string? Error, MotivoRechazoVenta Motivo = MotivoRechazoVenta.Ninguno);

    /// <summary>
    /// Toma el siguiente e-NCF, genera el XML y lo firma. No guarda: devuelve la entidad para que el llamador
    /// la adjunte a su factura o nota dentro de su transacción.
    /// </summary>
    internal async Task<ComprobanteCreado> CrearComprobanteAsync(TipoEcf tipo, Func<Secuencias.NumeroFiscal, DatosEcf> construir)
    {
        if (await Secuencias.TomarENcfAsync(_context, tipo) is not { } numero) return new ComprobanteCreado(null, Secuencias.MensajeAgotada(tipo), MotivoRechazoVenta.SecuenciaAgotada);

        var datos = construir(numero);
        ResultadoFirma firma;
        try
        {
            firma = _firmador.Firmar(GeneradorXmlEcf.Generar(datos), HoraDominicana.DesdeUtc(DateTime.UtcNow));
        }
        catch (Exception e) when (e is CryptographicException or InvalidOperationException or IOException)
        {
            return new ComprobanteCreado(null, MensajeFirma, MotivoRechazoVenta.ErrorEmision);
        }

        return new ComprobanteCreado(new ComprobanteElectronico
        {
            TipoEcf = tipo,
            ENcf = numero.ENcf,
            FechaVencimientoSecuencia = numero.Vencimiento,
            XmlFirmado = firma.Xml,
            CodigoSeguridad = firma.CodigoSeguridad,
            FechaFirma = firma.FechaFirma,
            EsResumen = GeneradorQr.UsaResumen(tipo, datos.MontoTotal, _ecf.UmbralResumenConsumo),
            EstadoDgii = EstadoDgii.PendienteEnvio
        }, null);
    }

    // ----------------------------------------------------------------------------------------------------------
    // Envío
    // ----------------------------------------------------------------------------------------------------------

    /// <summary>Etapa 2. Envía el comprobante y guarda la respuesta. Nunca lanza por un fallo de comunicación.</summary>
    internal async Task<ResultadoEnvio> EnviarAsync(int comprobanteId)
    {
        var comprobante = await _context.ComprobantesElectronicos.SingleAsync(c => c.Id == comprobanteId);
        if (comprobante.EstadoDgii is not (EstadoDgii.PendienteEnvio or EstadoDgii.EnProceso))
        {
            return new ResultadoEnvio(false, $"El comprobante {comprobante.ENcf} ya tiene respuesta de la DGII ({comprobante.EstadoDgii.Texto()}).", comprobante.EstadoDgii);
        }

        RespuestaDgii respuesta;
        try
        {
            var xml = comprobante.EsResumen
                ? _firmador.Firmar(GeneradorXmlEcf.GenerarResumen(XDocument.Parse(comprobante.XmlFirmado), comprobante.CodigoSeguridad), HoraDominicana.DesdeUtc(DateTime.UtcNow)).Xml
                : comprobante.XmlFirmado;
            respuesta = await _emisor.EnviarAsync(new SolicitudEnvio(comprobante.TipoEcf, comprobante.ENcf, xml, comprobante.EsResumen));
        }
        catch (Exception e) when (e is HttpRequestException or TimeoutException or TaskCanceledException or IOException or CryptographicException)
        {
            return new ResultadoEnvio(false, $"No se pudo enviar el comprobante {comprobante.ENcf} a la DGII; quedó pendiente de envío.", comprobante.EstadoDgii);
        }

        comprobante.EstadoDgii = respuesta.Estado;
        comprobante.TrackId = respuesta.TrackId;
        comprobante.MensajeDgii = respuesta.Mensaje is { Length: > 500 } ? respuesta.Mensaje[..500] : respuesta.Mensaje;
        comprobante.FechaRespuesta = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return respuesta.Estado == EstadoDgii.Rechazado
            ? new ResultadoEnvio(false, $"La DGII rechazó el comprobante {comprobante.ENcf}: {respuesta.Mensaje}", respuesta.Estado)
            : new ResultadoEnvio(true, $"Comprobante {comprobante.ENcf}: {respuesta.Estado.Texto()}.", respuesta.Estado);
    }

    public async Task<ResultadoEnvio> ReenviarAsync(int facturaId)
    {
        var comprobanteId = await ComprobanteVigenteAsync(facturaId);
        return comprobanteId is null
            ? new ResultadoEnvio(false, "La factura no existe o no tiene comprobante electrónico.")
            : await EnviarAsync(comprobanteId.Value);
    }

    /// <summary>
    /// Un comprobante rechazado no se reenvía: su e-NCF quedó consumido. Reemitir genera un comprobante nuevo,
    /// con e-NCF nuevo, para la misma factura; el rechazado se conserva como historial.
    /// </summary>
    public async Task<ResultadoVenta> ReemitirAsync(int facturaId)
    {
        var vigenteId = await ComprobanteVigenteAsync(facturaId);
        if (vigenteId is null) return new ResultadoVenta(false, "La factura no existe o no tiene comprobante electrónico.", Motivo: MotivoRechazoVenta.Validacion);

        int nuevoId;
        Factura factura;
        await using (var transaccion = await _context.Database.BeginTransactionAsync())
        {
            // Bloquea la fila de la factura: dos reemisiones simultáneas se atienden una después de la otra.
            await _context.Facturas.Where(f => f.Id == facturaId).ExecuteUpdateAsync(s => s.SetProperty(f => f.ModifiedAt, DateTime.UtcNow));
            _context.ChangeTracker.Clear();

            var vigente = await _context.ComprobantesElectronicos.AsNoTracking()
                .Where(c => c.FacturaId == facturaId).OrderByDescending(c => c.Id).FirstAsync();
            if (vigente.EstadoDgii != EstadoDgii.Rechazado)
            {
                return new ResultadoVenta(false, $"Solo se reemite un comprobante rechazado; el actual está {vigente.EstadoDgii.Texto()}.", Motivo: MotivoRechazoVenta.Validacion);
            }

            factura = await _context.Facturas.IgnoreQueryFilters()
                .Include(f => f.Venta).ThenInclude(v => v.Detalles).ThenInclude(d => d.Producto)
                .Include(f => f.Venta).ThenInclude(v => v.Cliente)
                .SingleAsync(f => f.Id == facturaId);

            var creado = await CrearComprobanteAsync(vigente.TipoEcf, n => DatosDeFactura(factura.Venta, factura.Venta.Cliente, factura, vigente.TipoEcf, n));
            if (creado.Error is not null)
            {
                await transaccion.RollbackAsync();
                return new ResultadoVenta(false, creado.Error, Motivo: creado.Motivo);
            }

            factura.NCF = creado.Comprobante!.ENcf;
            factura.Comprobantes.Add(creado.Comprobante);
            _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, "ComprobanteReemitido", nameof(Factura), factura.NumeroFactura,
                $"e-NCF rechazado {vigente.ENcf} reemplazado por {creado.Comprobante.ENcf}."));
            await _context.SaveChangesAsync();
            await transaccion.CommitAsync();
            nuevoId = creado.Comprobante.Id;
        }

        var envio = await EnviarAsync(nuevoId);
        return new ResultadoVenta(envio.Exito, envio.Exito ? $"Factura {factura.NumeroFactura} reemitida con e-NCF {factura.NCF}." : envio.Mensaje,
            factura.VentaId, NumeroFactura: factura.NumeroFactura, FacturaId: factura.Id, Motivo: envio.Exito ? MotivoRechazoVenta.Ninguno : MotivoRechazoVenta.ErrorEmision);
    }

    private async Task<int?> ComprobanteVigenteAsync(int facturaId) =>
        await _context.Facturas.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.Id == facturaId)
            .Where(f => _context.Ventas.IgnoreQueryFilters().AlcanceDeVentas(_usuario).Any(v => v.Id == f.VentaId))
            .SelectMany(f => f.Comprobantes)
            .OrderByDescending(c => c.Id)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync();

    private async Task<ResultadoVenta?> BuscarPorClaveAsync(Guid clave)
    {
        var existente = await _context.Ventas
            .AsNoTracking()
            .Where(v => v.ClaveOperacion == clave)
            .Select(v => new { v.Id, v.NumeroVenta, NumeroFactura = v.Factura != null ? v.Factura.NumeroFactura : null, FacturaId = v.Factura != null ? (int?)v.Factura.Id : null })
            .FirstOrDefaultAsync();

        return existente is null
            ? null
            : new ResultadoVenta(true, $"La venta {existente.NumeroVenta} ya había sido registrada; no se duplicó.", existente.Id, existente.NumeroVenta, existente.NumeroFactura, EsReintento: true, FacturaId: existente.FacturaId);
    }
}
