using NovaTech.Application.DTOs;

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
