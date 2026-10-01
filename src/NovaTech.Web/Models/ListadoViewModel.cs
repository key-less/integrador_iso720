using NovaTech.Application.DTOs;

namespace NovaTech.Web.Models;

public sealed class ListadoViewModel<T>
{
    public ListadoViewModel(ConsultaListado consulta, ResultadoPaginado<T> resultado)
    {
        Consulta = consulta;
        Resultado = resultado;
        Paginador = PaginadorViewModel.Para(consulta, resultado);
    }

    public ConsultaListado Consulta { get; }
    public ResultadoPaginado<T> Resultado { get; }
    public PaginadorViewModel Paginador { get; }
}
