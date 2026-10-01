using System.Globalization;
using NovaTech.Application.DTOs;

namespace NovaTech.Web.Models;

public sealed class PaginadorViewModel
{
    private const int PaginasAlrededor = 2;

    private readonly IReadOnlyDictionary<string, string> _filtros;

    public PaginadorViewModel(int paginaActual, int totalPaginas, int totalRegistros, int tamanoPagina,
        string parametroPagina, IEnumerable<KeyValuePair<string, string?>> filtros)
    {
        PaginaActual = paginaActual;
        TotalPaginas = totalPaginas;
        TotalRegistros = totalRegistros;
        TamanoPagina = tamanoPagina;
        ParametroPagina = parametroPagina;
        _filtros = filtros
            .Where(f => !string.IsNullOrWhiteSpace(f.Value))
            .ToDictionary(f => f.Key, f => f.Value!);
    }

    public int PaginaActual { get; }
    public int TotalPaginas { get; }
    public int TotalRegistros { get; }
    public int TamanoPagina { get; }
    public string ParametroPagina { get; }

    public bool TieneAnterior => PaginaActual > 1;
    public bool TieneSiguiente => PaginaActual < TotalPaginas;
    public int PrimerRegistro => TotalRegistros == 0 ? 0 : (PaginaActual - 1) * TamanoPagina + 1;
    public int UltimoRegistro => Math.Min(PaginaActual * TamanoPagina, TotalRegistros);

    public IEnumerable<int> PaginasVisibles
    {
        get
        {
            var desde = Math.Max(1, PaginaActual - PaginasAlrededor);
            var hasta = Math.Min(TotalPaginas, PaginaActual + PaginasAlrededor);
            return Enumerable.Range(desde, Math.Max(0, hasta - desde + 1));
        }
    }

    public Dictionary<string, string> RutaPara(int pagina) =>
        new(_filtros) { [ParametroPagina] = pagina.ToString(CultureInfo.InvariantCulture) };

    public static PaginadorViewModel Para<T>(ConsultaListado consulta, ResultadoPaginado<T> resultado) => new(
        resultado.PaginaActual,
        resultado.TotalPaginas,
        resultado.TotalRegistros,
        resultado.TamanoPagina,
        nameof(ConsultaListado.Pagina),
        [
            new(nameof(ConsultaListado.Busqueda), consulta.Busqueda?.Trim()),
            new(nameof(ConsultaListado.Estado), ValorEstado(consulta.Estado)),
            new(nameof(ConsultaListado.TamanoPagina), ValorTamano(resultado.TamanoPagina))
        ]);

    public static PaginadorViewModel Para(ProductoFilterViewModel filtro) => new(
        filtro.PaginaActual,
        filtro.TotalPaginas,
        filtro.TotalRegistros,
        filtro.TamanoPagina,
        nameof(ProductoFilterViewModel.PaginaActual),
        [
            new(nameof(ProductoFilterViewModel.TerminoBusqueda), filtro.TerminoBusqueda?.Trim()),
            new(nameof(ProductoFilterViewModel.CategoriaId), filtro.CategoriaId?.ToString(CultureInfo.InvariantCulture)),
            new(nameof(ProductoFilterViewModel.PrecioMinimo), filtro.PrecioMinimo?.ToString(CultureInfo.InvariantCulture)),
            new(nameof(ProductoFilterViewModel.PrecioMaximo), filtro.PrecioMaximo?.ToString(CultureInfo.InvariantCulture)),
            new(nameof(ProductoFilterViewModel.SoloConStock), ValorConsulta(filtro.SoloConStock)),
            new(nameof(ProductoFilterViewModel.Estado), ValorEstado(filtro.Estado)),
            new(nameof(ProductoFilterViewModel.TamanoPagina), ValorTamano(filtro.TamanoPagina))
        ]);

    private static string? ValorTamano(int tamanoPagina) => tamanoPagina == ConsultaListado.TamanoPaginaPorDefecto
        ? null
        : tamanoPagina.ToString(CultureInfo.InvariantCulture);

    private static string? ValorEstado(FiltroEstado estado) => estado == FiltroEstado.Activos ? null : estado.ToString();

    private static string? ValorConsulta(bool? valor) => valor switch
    {
        true => "true",
        false => "false",
        null => null
    };
}
