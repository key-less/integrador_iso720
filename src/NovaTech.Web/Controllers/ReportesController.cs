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
    private readonly IFormato607Service _formato607;

    public ReportesController(IReporteService reportes, IExportadorReportes exportador, IAuditoriaService auditoria,
        ICatalogoService catalogo, IFormato607Service formato607)
    {
        _reportes = reportes;
        _exportador = exportador;
        _auditoria = auditoria;
        _catalogo = catalogo;
        _formato607 = formato607;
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

    [Authorize(Policy = Permisos.ReporteCuentasPorCobrar)]
    public async Task<IActionResult> Antiguedad(ReporteAntiguedadFiltro filtro, FormatoExportacion? formato)
    {
        ViewBag.Clientes = await _catalogo.ClientesAsync();
        if (!ModelState.IsValid) return Vista("Antiguedad", filtro, null);
        return await Resolver("Antiguedad", await _reportes.AntiguedadSaldosAsync(filtro), formato, filtro);
    }

    /// <summary>
    /// Formato 607 de la DGII. El período vacío se resuelve al mes en curso; el TXT se genera con el mismo
    /// servicio que calcula los registros, y el Excel y el PDF salen del modelo tabular común.
    /// </summary>
    [Authorize(Policy = Permisos.ReporteFiscal)]
    public async Task<IActionResult> Formato607(Reporte607Filtro filtro, FormatoExportacion? formato)
    {
        ViewData["Formatos"] = new[] { "Excel", "Txt" };

        if (string.IsNullOrWhiteSpace(filtro.Periodo))
        {
            var hoy = HoraDominicana.Hoy();
            filtro.Periodo = $"{hoy.Year:D4}-{hoy.Month:D2}";
        }

        if (!filtro.TryObtenerPeriodo(out var anio, out var mes))
        {
            ModelState.AddModelError(nameof(filtro.Periodo), "El período debe tener el formato AAAA-MM.");
            return Vista("Formato607", filtro, null);
        }

        if (!ModelState.IsValid) return Vista("Formato607", filtro, null);

        var datos = await _formato607.GenerarAsync(anio, mes);

        if (formato == FormatoExportacion.Txt)
        {
            if (!User.TienePermiso(Permisos.ReportesExportar)) return Forbid();
            await _auditoria.RegistrarAsync("ReporteExportado", "Reporte", "Formato607",
                $"Formato 607, período {datos.Periodo}, {datos.CantidadRegistros} registro(s), formato txt.");
            return File(Formato607Service.GenerarTxtBytes(datos), "text/plain; charset=utf-8", Formato607Service.NombreArchivo(datos));
        }

        if (formato == FormatoExportacion.Pdf) return BadRequest("El Formato 607 se exporta en TXT o Excel, como lo acepta la DGII.");

        return await Resolver("Formato607", Formato607Service.ComoReporte(datos, User.Identity?.Name ?? "Sistema"), formato, filtro);
    }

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
        if (formato is not (FormatoExportacion.Pdf or FormatoExportacion.Excel)) return BadRequest();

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
