using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IReporteService
{
    Task<ReporteTabular> VentasPorPeriodoAsync(ReporteVentasFiltro filtro);
    Task<ReporteTabular> InventarioDisponibleAsync(ReporteInventarioFiltro filtro);
    Task<ReporteTabular> ProductosMasVendidosAsync(ReporteProductosVendidosFiltro filtro);
    Task<ReporteTabular> CuentasPorCobrarAsync(ReporteCuentasPorCobrarFiltro filtro);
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
