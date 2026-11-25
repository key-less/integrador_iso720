using System.ComponentModel.DataAnnotations;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.DTOs;

public enum TipoColumna
{
    Texto,
    Entero,
    Moneda,
    Fecha,
    Porcentaje
}

public record ColumnaReporte(string Titulo, TipoColumna Tipo = TipoColumna.Texto);

public record FiltroAplicado(string Etiqueta, string Valor);

public record PuntoGrafico(string Etiqueta, decimal Valor);

/// <summary>Un grupo (ruptura) del reporte: encabezado, filas de detalle y fila de subtotales alineada a las columnas.</summary>
public record GrupoReporte(string? Titulo, IReadOnlyList<object?[]> Filas, object?[]? Subtotales);

/// <summary>
/// Modelo neutral de un reporte paginado. Las pantallas, el PDF y el Excel se generan todos desde este
/// mismo objeto, de modo que lo que el usuario ve, imprime y exporta es siempre idéntico.
/// </summary>
public class ReporteTabular
{
    public required string Titulo { get; init; }
    public string? Descripcion { get; init; }
    public required DateTime GeneradoEnUtc { get; init; }
    public required string GeneradoPor { get; init; }
    public string? Alcance { get; init; }
    public required IReadOnlyList<FiltroAplicado> Filtros { get; init; }
    public required IReadOnlyList<ColumnaReporte> Columnas { get; init; }
    public required IReadOnlyList<GrupoReporte> Grupos { get; init; }
    public object?[]? TotalGeneral { get; init; }
    public string EtiquetaTotal { get; init; } = "Total general";
    public IReadOnlyList<PuntoGrafico>? Grafico { get; init; }
    public string? TituloGrafico { get; init; }

    /// <summary>
    /// Cifras clave del reporte (etiqueta y valor ya formateado), que se muestran en un recuadro antes del detalle:
    /// totales de un cuadre de caja, del 607 o de un estado de cuenta. Es opcional; los reportes de la Parte 2 no la usan.
    /// </summary>
    public IReadOnlyList<FiltroAplicado>? Resumen { get; init; }

    public int TotalFilas => Grupos.Sum(g => g.Filas.Count);
}

public abstract class ReporteFiltroBase : IValidatableObject
{
    public const int MaximoDiasRango = 366;

    [Display(Name = "Fecha inicial")]
    public DateOnly? Desde { get; set; }

    [Display(Name = "Fecha final")]
    public DateOnly? Hasta { get; set; }

    [Display(Name = "Cliente")]
    public int? ClienteId { get; set; }

    [Display(Name = "Producto")]
    public int? ProductoId { get; set; }

    [Display(Name = "Categoría")]
    public int? CategoriaId { get; set; }

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Desde is { } d && Hasta is { } h)
        {
            if (d > h)
            {
                yield return new ValidationResult("La fecha inicial no puede ser posterior a la fecha final", [nameof(Desde)]);
            }
            else if (h.DayNumber - d.DayNumber > MaximoDiasRango)
            {
                yield return new ValidationResult($"El rango de fechas no puede superar {MaximoDiasRango} días", [nameof(Hasta)]);
            }
        }
    }
}

public enum AgrupacionVentas
{
    Cliente,
    Vendedor,
    Mes
}

public class ReporteVentasFiltro : ReporteFiltroBase
{
    [Display(Name = "Estado de la factura")]
    public EstadoFactura? Estado { get; set; }

    [Display(Name = "Agrupar por")]
    public AgrupacionVentas Agrupacion { get; set; } = AgrupacionVentas.Cliente;

    [Display(Name = "Vendedor")]
    public int? VendedorId { get; set; }
}

public class ReporteInventarioFiltro
{
    [StringLength(ConsultaListado.LongitudBusquedaMaxima)]
    [Display(Name = "Producto o SKU")]
    public string? Busqueda { get; set; }

    [Display(Name = "Categoría")]
    public int? CategoriaId { get; set; }

    [Display(Name = "Existencia")]
    public EstadoExistencia? Estado { get; set; }
}

public class ReporteProductosVendidosFiltro : ReporteFiltroBase
{
    public const int TopMaximo = 100;

    [Display(Name = "Cantidad de productos")]
    [Range(1, TopMaximo, ErrorMessage = "La cantidad de productos debe estar entre 1 y 100")]
    public int Top { get; set; } = 10;
}

public class ReporteCuentasPorCobrarFiltro : ReporteFiltroBase
{
    [Display(Name = "Estado de la cuenta")]
    public EstadoCuenta? Estado { get; set; }
}

public enum FormatoExportacion
{
    Pdf,
    Excel,
    /// <summary>Archivo de texto delimitado (Formato 607 de la DGII).</summary>
    Txt
}
