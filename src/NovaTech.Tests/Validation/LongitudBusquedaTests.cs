using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Validation;

public class LongitudBusquedaTests
{
    [Fact]
    public void TerminoNormalizado_BusquedaExcedeMaximo_SeTruncaAlLimite()
    {
        var consulta = new ConsultaListado { Busqueda = "  " + new string('A', 500) + "  " };

        consulta.TerminoNormalizado.Should().Be(new string('a', ConsultaListado.LongitudBusquedaMaxima));
    }

    [Fact]
    public async Task ClientesListarAsync_BusquedaMasLargaQueElMaximo_BuscaPorElPrefijoPermitido()
    {
        using var context = TestDbContextFactory.Create();
        var nombre = new string('z', ConsultaListado.LongitudBusquedaMaxima);
        context.Clientes.Add(new Cliente
        {
            TipoDocumento = TipoDocumento.Pasaporte,
            NumeroDocumento = "PAS00001",
            NombreCompleto = nombre,
            Email = "largo@test.com",
            Telefono = "809-555-0100"
        });
        await context.SaveChangesAsync();
        var sut = new ClienteService(context);

        var resultado = await sut.ListarAsync(new ConsultaListado { Busqueda = nombre + new string('x', 400) });

        resultado.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task ProductosBuscarAsync_TerminoMasLargoQueElMaximo_BuscaPorElPrefijoPermitido()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var descripcion = new string('q', ConsultaListado.LongitudBusquedaMaxima);
        context.Productos.Add(new Producto
        {
            CodigoSKU = "SKU-LARGO-01",
            Nombre = "Producto largo",
            Descripcion = descripcion,
            PrecioUnitario = 100m,
            CostoUnitario = 50m,
            Categoria = categoria,
            Inventario = new Inventario { CantidadStock = 1 }
        });
        await context.SaveChangesAsync();
        var sut = new ProductoService(context);

        var resultado = await sut.BuscarAsync(new ProductoFilterViewModel { TerminoBusqueda = descripcion + new string('x', 400) });

        resultado.Resultados.Should().ContainSingle().Which.CodigoSKU.Should().Be("SKU-LARGO-01");
    }
}
