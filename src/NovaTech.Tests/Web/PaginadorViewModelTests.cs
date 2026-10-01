using NovaTech.Application.DTOs;
using NovaTech.Web.Models;

namespace NovaTech.Tests.Web;

public class PaginadorViewModelTests
{
    private static ResultadoPaginado<int> Resultado(int tamano) => new()
    {
        PaginaActual = 1,
        TotalPaginas = 3,
        TotalRegistros = 60,
        TamanoPagina = tamano
    };

    [Fact]
    public void Para_TamanoPaginaNoPorDefecto_SeConservaEnLosEnlaces()
    {
        var consulta = new ConsultaListado { Busqueda = "abc", TamanoPagina = 25 };

        var ruta = PaginadorViewModel.Para(consulta, Resultado(25)).RutaPara(2);

        ruta.Should().Contain(nameof(ConsultaListado.TamanoPagina), "25")
            .And.Contain(nameof(ConsultaListado.Busqueda), "abc")
            .And.Contain(nameof(ConsultaListado.Pagina), "2");
    }

    [Fact]
    public void Para_TamanoPaginaPorDefecto_NoSeAgregaALosEnlaces()
    {
        var ruta = PaginadorViewModel.Para(new ConsultaListado(), Resultado(ConsultaListado.TamanoPaginaPorDefecto)).RutaPara(2);

        ruta.Should().NotContainKey(nameof(ConsultaListado.TamanoPagina));
    }

    [Fact]
    public void ParaProductos_TamanoPaginaNoPorDefecto_SeConservaEnLosEnlaces()
    {
        var filtro = new ProductoFilterViewModel { PaginaActual = 1, TotalPaginas = 3, TotalRegistros = 60, TamanoPagina = 25 };

        var ruta = PaginadorViewModel.Para(filtro).RutaPara(2);

        ruta.Should().Contain(nameof(ProductoFilterViewModel.TamanoPagina), "25")
            .And.Contain(nameof(ProductoFilterViewModel.PaginaActual), "2");
    }
}
