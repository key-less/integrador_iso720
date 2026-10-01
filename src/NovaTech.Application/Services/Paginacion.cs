using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;

namespace NovaTech.Application.Services;

public static class Paginacion
{
    public static int NormalizarTamano(int tamanoPagina) => tamanoPagina < 1
        ? ConsultaListado.TamanoPaginaPorDefecto
        : Math.Min(tamanoPagina, ConsultaListado.TamanoPaginaMaximo);

    public static async Task<ResultadoPaginado<T>> PaginarAsync<T>(this IQueryable<T> consultaOrdenada, int pagina, int tamanoPagina)
    {
        var tamano = NormalizarTamano(tamanoPagina);
        var totalRegistros = await consultaOrdenada.CountAsync();
        var totalPaginas = (int)Math.Ceiling(totalRegistros / (double)tamano);
        var paginaActual = Math.Clamp(pagina, 1, Math.Max(totalPaginas, 1));

        var items = await consultaOrdenada
            .Skip((paginaActual - 1) * tamano)
            .Take(tamano)
            .ToListAsync();

        return new ResultadoPaginado<T>
        {
            Items = items,
            TotalRegistros = totalRegistros,
            PaginaActual = paginaActual,
            TotalPaginas = totalPaginas,
            TamanoPagina = tamano
        };
    }
}
