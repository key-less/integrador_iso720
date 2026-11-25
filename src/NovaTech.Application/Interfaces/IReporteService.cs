using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IReporteService
{
    Task<ReporteTabular> VentasPorPeriodoAsync(ReporteVentasFiltro filtro);
    Task<ReporteTabular> InventarioDisponibleAsync(ReporteInventarioFiltro filtro);
    Task<ReporteTabular> ProductosMasVendidosAsync(ReporteProductosVendidosFiltro filtro);
    Task<ReporteTabular> CuentasPorCobrarAsync(ReporteCuentasPorCobrarFiltro filtro);

    /// <summary>Antigüedad de saldos por cliente a una fecha de corte (corriente, 1-30, 31-60, 61-90 y más de 90).</summary>
    Task<ReporteTabular> AntiguedadSaldosAsync(ReporteAntiguedadFiltro filtro);
}

public interface IExportadorReportes
{
    byte[] ExportarPdf(ReporteTabular reporte);
    byte[] ExportarExcel(ReporteTabular reporte);
}

public interface IAuditoriaService
{
    Task RegistrarAsync(string accion, string entidad, string? entidadId, string? detalle);
}
