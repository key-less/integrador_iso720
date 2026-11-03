using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Web.Models;
using NovaTech.Web.Security;

namespace NovaTech.Web.Controllers;

public class ReportesController : Controller
{
    private readonly IReporteService _reportes;
    private readonly IExportadorReportes _exportador;
    private readonly IAuditoriaService _auditoria;
    private readonly ICatalogoService _catalogo;

    public ReportesController(IReporteService reportes, IExportadorReportes exportador, IAuditoriaService auditoria, ICatalogoService catalogo)
    {
        _reportes = reportes;
        _exportador = exportador;
        _auditoria = auditoria;
        _catalogo = catalogo;
    }

    public IActionResult Index() => View();

    [Authorize(Policy = Permisos.ReporteVentas)]
    public Task<IActionResult> Ventas(ReporteVentasFiltro filtro, FormatoExportacion? formato) =>
        Generar("Ventas", filtro, formato, f => _reportes.VentasPorPeriodoAsync(f), conVendedor: true);

    [Authorize(Policy = Permisos.ReporteInventario)]
    public async Task<IActionResult> Inventario(ReporteInventarioFiltro filtro, FormatoExportacion? formato)
    {
        ViewBag.Categorias = await _catalogo.CategoriasAsync();
        if (!ModelState.IsValid) return Vista("Inventario", filtro, null);
        return await Resolver("Inventario", await _reportes.InventarioDisponibleAsync(filtro), formato, filtro);
    }

    [Authorize(Policy = Permisos.ReporteProductosVendidos)]
    public Task<IActionResult> ProductosVendidos(ReporteProductosVendidosFiltro filtro, FormatoExportacion? formato) =>
        Generar("ProductosVendidos", filtro, formato, f => _reportes.ProductosMasVendidosAsync(f));

    [Authorize(Policy = Permisos.ReporteCuentasPorCobrar)]
    public Task<IActionResult> CuentasPorCobrar(ReporteCuentasPorCobrarFiltro filtro, FormatoExportacion? formato) =>
        Generar("CuentasPorCobrar", filtro, formato, f => _reportes.CuentasPorCobrarAsync(f));

    private async Task<IActionResult> Generar<TFiltro>(string nombre, TFiltro filtro, FormatoExportacion? formato, Func<TFiltro, Task<ReporteTabular>> crear, bool conVendedor = false)
        where TFiltro : ReporteFiltroBase
    {
        ViewBag.Clientes = await _catalogo.ClientesAsync();
        ViewBag.Productos = await _catalogo.ProductosAsync();
        ViewBag.Categorias = await _catalogo.CategoriasAsync();
        if (conVendedor) ViewBag.Vendedores = await _catalogo.VendedoresAsync();

        if (!ModelState.IsValid) return Vista(nombre, filtro, null);
        return await Resolver(nombre, await crear(filtro), formato, filtro);
    }

    private async Task<IActionResult> Resolver(string nombre, ReporteTabular reporte, FormatoExportacion? formato, object filtro)
    {
        if (formato is null) return Vista(nombre, filtro, reporte);

        // Exportar es un permiso distinto de ver: se verifica en el servidor antes de generar el archivo.
        if (!User.TienePermiso(Permisos.ReportesExportar)) return Forbid();

        var extension = formato == FormatoExportacion.Pdf ? "pdf" : "xlsx";
        var contenido = formato == FormatoExportacion.Pdf ? _exportador.ExportarPdf(reporte) : _exportador.ExportarExcel(reporte);
        var tipo = formato == FormatoExportacion.Pdf ? "application/pdf" : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        await _auditoria.RegistrarAsync("ReporteExportado", "Reporte", nombre,
            $"{reporte.Titulo}, formato {extension}, {reporte.TotalFilas} fila(s). Filtros: {string.Join("; ", reporte.Filtros.Select(f => $"{f.Etiqueta}={f.Valor}"))}");

        return File(contenido, tipo, FormatoReporte.NombreArchivo(reporte.Titulo, reporte.GeneradoEnUtc, extension));
    }

    private ViewResult Vista(string nombre, object filtro, ReporteTabular? reporte)
    {
        ViewData["Title"] = reporte?.Titulo ?? nombre;
        return View(nombre, new ReporteVistaModel(filtro, reporte));
    }
}
