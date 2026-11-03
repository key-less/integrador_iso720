using System.ComponentModel.DataAnnotations;

namespace NovaTech.Application.DTOs;

public class DashboardViewModel
{
    public int TotalClientes { get; set; }
    public int TotalProductos { get; set; }
    public int TotalCategorias { get; set; }
    public int TotalUsuarios { get; set; }
    public IEnumerable<ProductoListItemDto> ProductosBajoStock { get; set; } = new List<ProductoListItemDto>();

    /// <summary>Ventas facturadas del mes en curso (hora dominicana); un vendedor solo cuenta las suyas.</summary>
    public int VentasMesCantidad { get; set; }
    public decimal VentasMesTotal { get; set; }

    public decimal SaldoPorCobrar { get; set; }
    public int CuentasVencidas { get; set; }
}

public class ConsultaListado
{
    public const int TamanoPaginaPorDefecto = 10;
    public const int TamanoPaginaMaximo = 50;
    public const int LongitudBusquedaMaxima = 100;

    [Display(Name = "Buscar")]
    [StringLength(LongitudBusquedaMaxima)]
    public string? Busqueda { get; set; }

    [Display(Name = "Estado")]
    public FiltroEstado Estado { get; set; } = FiltroEstado.Activos;

    public int Pagina { get; set; } = 1;

    public int TamanoPagina { get; set; } = TamanoPaginaPorDefecto;

    public string? TerminoNormalizado => LimitarTermino(Busqueda)?.ToLower();

    public static string? LimitarTermino(string? termino)
    {
        if (string.IsNullOrWhiteSpace(termino))
        {
            return null;
        }

        var recortado = termino.Trim();
        return recortado.Length > LongitudBusquedaMaxima ? recortado[..LongitudBusquedaMaxima] : recortado;
    }
}

public class ResultadoPaginado<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int TotalRegistros { get; init; }
    public int PaginaActual { get; init; }
    public int TotalPaginas { get; init; }
    public int TamanoPagina { get; init; }
}
