using NovaTech.Application.DTOs;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.Interfaces;

/// <summary>Estado de cuenta de un cliente (movimientos con saldo corrido y antigüedad).</summary>
public interface IEstadoCuentaService
{
    Task<EstadoCuentaDto?> ObtenerAsync(int clienteId, DateOnly? desde, DateOnly? hasta);
}

/// <summary>Formato 607 de la DGII (ventas de bienes y servicios del período).</summary>
public interface IFormato607Service
{
    Task<Formato607Dto> GenerarAsync(int anio, int mes);
}

/// <summary>Cuadre de caja diario: lo cobrado por método y por cajero, las notas de crédito y el neto.</summary>
public interface ICuadreCajaService
{
    Task<CuadreCajaDto> ObtenerAsync(DateOnly? fecha, int? usuarioId);
}

/// <summary>
/// Cuadre de caja con aprobación: el cajero envía lo que contó y otra persona con
/// <c>Caja.AprobarCuadre</c> lo aprueba o lo rechaza. Nadie aprueba su propio cuadre.
/// </summary>
public interface ICierreCajaService
{
    Task<ResultadoCierreCaja> EnviarAsync(CierreCajaViewModel model);
    Task<ResultadoCierreCaja> AprobarAsync(int id);
    Task<ResultadoCierreCaja> RechazarAsync(int id, string? motivo);
    /// <summary>Quien aprueba ve los de todos; el resto, solo los suyos.</summary>
    Task<IReadOnlyList<CierreCajaDto>> ListarAsync(EstadoCierreCaja? estado);
    Task<CierreCajaDto?> ObtenerAsync(int id);
    /// <summary>El cuadre vigente (pendiente o aprobado) del cajero en ese día, o el último rechazado.</summary>
    Task<CierreCajaDto?> DelDiaAsync(DateOnly fecha, int cajeroId);
}
