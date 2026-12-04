using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

/// <summary>
/// Cuadre de caja con aprobación de cuatro ojos. El cajero envía lo que contó y el servicio guarda, junto a eso, lo que
/// el sistema registró en ese momento. Otra persona con <see cref="Permisos.CajaAprobarCuadre"/> lo aprueba o lo
/// rechaza con un motivo; si entró o salió dinero después del envío, no se aprueba hasta que el cajero lo reenvíe.
/// </summary>
public class CierreCajaService : ICierreCajaService
{
    public const string MensajeSinPermiso = "Su rol no permite aprobar ni rechazar cuadres de caja.";
    public const string MensajeCuadrePropio = "No puede revisar su propio cuadre: debe aprobarlo otra persona con permiso.";

    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;
    private readonly ICuadreCajaService _cuadre;

    public CierreCajaService(ApplicationDbContext context, IUsuarioActual usuario, ICuadreCajaService cuadre)
    {
        _context = context;
        _usuario = usuario;
        _cuadre = cuadre;
    }

    private bool PuedeAprobar => _usuario.Id is not null && MatrizPermisos.Tiene(_usuario.Rol, Permisos.CajaAprobarCuadre);

    public async Task<ResultadoCierreCaja> EnviarAsync(CierreCajaViewModel model)
    {
        if (_usuario.Id is not { } cajeroId || !MatrizPermisos.Tiene(_usuario.Rol, Permisos.CajaCuadrar))
        {
            return new ResultadoCierreCaja(false, "Su rol no permite cuadrar caja.");
        }

        if (model.Fecha > DateOnly.FromDateTime(HoraDominicana.Hoy())) return new ResultadoCierreCaja(false, "No se puede cuadrar un día futuro.");
        if (model.EfectivoDeclarado < 0 || model.TarjetaDeclarado < 0 || model.TransferenciaDeclarado < 0)
        {
            return new ResultadoCierreCaja(false, "Los montos contados no pueden ser negativos.");
        }

        if (await Vigentes().AnyAsync(c => c.CajeroId == cajeroId && c.Fecha == model.Fecha))
        {
            return new ResultadoCierreCaja(false, "Ya envió el cuadre de ese día. Solo se reenvía si se lo rechazan.");
        }

        var sistema = Totales(await _cuadre.ObtenerAsync(model.Fecha, cajeroId));
        var cierre = new CierreCaja
        {
            Fecha = model.Fecha,
            CajeroId = cajeroId,
            SistemaEfectivo = sistema.Efectivo,
            SistemaTarjeta = sistema.Tarjeta,
            SistemaTransferencia = sistema.Transferencia,
            SistemaDevoluciones = sistema.Devoluciones,
            EfectivoDeclarado = model.EfectivoDeclarado,
            TarjetaDeclarado = model.TarjetaDeclarado,
            TransferenciaDeclarado = model.TransferenciaDeclarado,
            Observacion = string.IsNullOrWhiteSpace(model.Observacion) ? null : model.Observacion.Trim()
        };
        _context.CierresCaja.Add(cierre);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // El índice único filtrado frenó un segundo envío simultáneo del mismo día.
            _context.Entry(cierre).State = EntityState.Detached;
            return new ResultadoCierreCaja(false, "Ya envió el cuadre de ese día. Solo se reenvía si se lo rechazan.");
        }

        await AuditarAsync("CuadreCajaEnviado", cierre.Id, $"{cierre.Fecha:dd/MM/yyyy}; contado {cierre.EfectivoDeclarado + cierre.TarjetaDeclarado + cierre.TransferenciaDeclarado:N2}");
        return new ResultadoCierreCaja(true, $"Cuadre del {cierre.Fecha:dd/MM/yyyy} enviado. Queda pendiente de aprobación.", cierre.Id);
    }

    public async Task<ResultadoCierreCaja> AprobarAsync(int id)
    {
        if (await ImpedimentoParaRevisarAsync(id) is { } impedimento) return new ResultadoCierreCaja(false, impedimento);

        var cierre = await _context.CierresCaja.AsNoTracking().SingleAsync(c => c.Id == id);
        if (cierre.Estado != EstadoCierreCaja.Pendiente) return new ResultadoCierreCaja(false, "El cuadre ya no está pendiente de aprobación.");

        var actual = Totales(await _cuadre.ObtenerAsync(cierre.Fecha, cierre.CajeroId));
        var enviado = new TotalesCaja(cierre.SistemaEfectivo, cierre.SistemaTarjeta, cierre.SistemaTransferencia, cierre.SistemaDevoluciones);
        if (actual != enviado)
        {
            return new ResultadoCierreCaja(false,
                "La caja cambió desde que se envió el cuadre (entró o se devolvió dinero). Recháselo para que el cajero lo envíe de nuevo.");
        }

        var filas = await ActualizarSiPendienteAsync(id, EstadoCierreCaja.Aprobado, null);
        if (filas == 0) return new ResultadoCierreCaja(false, "El cuadre ya no está pendiente de aprobación.");

        await AuditarAsync("CuadreCajaAprobado", id, $"{cierre.Fecha:dd/MM/yyyy}; cajero {cierre.CajeroId}");
        return new ResultadoCierreCaja(true, $"Cuadre del {cierre.Fecha:dd/MM/yyyy} aprobado.", id);
    }

    public async Task<ResultadoCierreCaja> RechazarAsync(int id, string? motivo)
    {
        if (await ImpedimentoParaRevisarAsync(id) is { } impedimento) return new ResultadoCierreCaja(false, impedimento);
        if (PoliticaAutorizacion.NormalizarMotivo(motivo) is not { } texto) return new ResultadoCierreCaja(false, PoliticaAutorizacion.MensajeMotivo);

        var filas = await ActualizarSiPendienteAsync(id, EstadoCierreCaja.Rechazado, texto);
        if (filas == 0) return new ResultadoCierreCaja(false, "El cuadre ya no está pendiente de aprobación.");

        await AuditarAsync("CuadreCajaRechazado", id, $"Motivo: {texto}");
        return new ResultadoCierreCaja(true, "Cuadre rechazado. El cajero puede corregirlo y enviarlo de nuevo.", id);
    }

    public async Task<IReadOnlyList<CierreCajaDto>> ListarAsync(EstadoCierreCaja? estado)
    {
        var query = Visibles();
        if (estado is { } e) query = query.Where(c => c.Estado == e);
        return await Proyectar(query.OrderByDescending(c => c.Fecha).ThenByDescending(c => c.FechaEnvio)).ToListAsync();
    }

    public async Task<CierreCajaDto?> ObtenerAsync(int id) =>
        await Proyectar(Visibles().Where(c => c.Id == id)).SingleOrDefaultAsync();

    public async Task<CierreCajaDto?> DelDiaAsync(DateOnly fecha, int cajeroId) =>
        await Proyectar(Visibles()
                .Where(c => c.CajeroId == cajeroId && c.Fecha == fecha)
                .OrderBy(c => c.Estado == EstadoCierreCaja.Rechazado)
                .ThenByDescending(c => c.FechaEnvio))
            .FirstOrDefaultAsync();

    private sealed record TotalesCaja(decimal Efectivo, decimal Tarjeta, decimal Transferencia, decimal Devoluciones);

    private static TotalesCaja Totales(CuadreCajaDto cuadre) => new(
        cuadre.Ingresos.Where(i => i.Metodo == MetodoPago.Efectivo).Sum(i => i.Monto),
        cuadre.Ingresos.Where(i => i.Metodo == MetodoPago.Tarjeta).Sum(i => i.Monto),
        cuadre.Ingresos.Where(i => i.Metodo == MetodoPago.Transferencia).Sum(i => i.Monto),
        cuadre.TotalDevoluciones);

    private IQueryable<CierreCaja> Vigentes() =>
        _context.CierresCaja.AsNoTracking().Where(c => c.Estado != EstadoCierreCaja.Rechazado);

    private IQueryable<CierreCaja> Visibles()
    {
        var query = _context.CierresCaja.IgnoreQueryFilters().AsNoTracking();
        return PuedeAprobar ? query : query.Where(c => c.CajeroId == (_usuario.Id ?? -1));
    }

    private IQueryable<CierreCajaDto> Proyectar(IQueryable<CierreCaja> query)
    {
        var puedeAprobar = PuedeAprobar;
        var usuarioId = _usuario.Id ?? -1;
        return query.Select(c => new CierreCajaDto
        {
            Id = c.Id,
            Fecha = c.Fecha,
            CajeroId = c.CajeroId,
            Cajero = c.Cajero.NombreCompleto,
            Estado = c.Estado,
            SistemaEfectivo = c.SistemaEfectivo,
            SistemaTarjeta = c.SistemaTarjeta,
            SistemaTransferencia = c.SistemaTransferencia,
            SistemaDevoluciones = c.SistemaDevoluciones,
            EfectivoDeclarado = c.EfectivoDeclarado,
            TarjetaDeclarado = c.TarjetaDeclarado,
            TransferenciaDeclarado = c.TransferenciaDeclarado,
            Observacion = c.Observacion,
            FechaEnvio = c.FechaEnvio,
            RevisadoPorId = c.RevisadoPorId,
            RevisadoPor = c.RevisadoPor != null ? c.RevisadoPor.NombreCompleto : null,
            FechaRevision = c.FechaRevision,
            MotivoRechazo = c.MotivoRechazo,
            PuedeAprobar = puedeAprobar && c.Estado == EstadoCierreCaja.Pendiente && c.CajeroId != usuarioId
        });
    }

    private async Task<string?> ImpedimentoParaRevisarAsync(int id)
    {
        if (!PuedeAprobar) return MensajeSinPermiso;
        var cajeroId = await _context.CierresCaja.AsNoTracking().Where(c => c.Id == id).Select(c => (int?)c.CajeroId).SingleOrDefaultAsync();
        if (cajeroId is null) return "El cuadre no existe.";
        return cajeroId == _usuario.Id ? MensajeCuadrePropio : null;
    }

    /// <summary>UPDATE condicionado: si otra persona lo revisó al mismo tiempo, esta solicitud no afecta la fila.</summary>
    private Task<int> ActualizarSiPendienteAsync(int id, EstadoCierreCaja estado, string? motivo)
    {
        var ahora = DateTime.UtcNow;
        return _context.CierresCaja
            .Where(c => c.Id == id && c.Estado == EstadoCierreCaja.Pendiente)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Estado, estado)
                .SetProperty(c => c.RevisadoPorId, _usuario.Id)
                .SetProperty(c => c.FechaRevision, ahora)
                .SetProperty(c => c.MotivoRechazo, motivo)
                .SetProperty(c => c.ModifiedAt, ahora)
                .SetProperty(c => c.ModifiedBy, _usuario.Nombre));
    }

    private async Task AuditarAsync(string accion, int id, string detalle)
    {
        _context.RegistrosAuditoria.Add(AuditoriaService.Crear(_usuario, accion, nameof(CierreCaja), id.ToString(), detalle));
        await _context.SaveChangesAsync();
    }
}
