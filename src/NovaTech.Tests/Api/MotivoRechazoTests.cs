using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;
using NovaTech.Web.Api;

namespace NovaTech.Tests.Api;

/// <summary>
/// La API decide el código HTTP a partir de <see cref="ResultadoVenta.Motivo"/>, nunca del texto del mensaje.
/// Estas pruebas aseguran que cada rechazo de <c>EmisionService</c> llega clasificado y que la traducción es la acordada.
/// </summary>
public class MotivoRechazoTests
{
    [Theory]
    [InlineData(MotivoRechazoVenta.Validacion, StatusCodes.Status400BadRequest)]
    [InlineData(MotivoRechazoVenta.ClienteNoDisponible, StatusCodes.Status422UnprocessableEntity)]
    [InlineData(MotivoRechazoVenta.ProductoNoDisponible, StatusCodes.Status422UnprocessableEntity)]
    [InlineData(MotivoRechazoVenta.StockInsuficiente, StatusCodes.Status422UnprocessableEntity)]
    [InlineData(MotivoRechazoVenta.CreditoNoPermitido, StatusCodes.Status422UnprocessableEntity)]
    [InlineData(MotivoRechazoVenta.DescuentoNoPermitido, StatusCodes.Status422UnprocessableEntity)]
    [InlineData(MotivoRechazoVenta.Concurrencia, StatusCodes.Status409Conflict)]
    [InlineData(MotivoRechazoVenta.SecuenciaAgotada, StatusCodes.Status503ServiceUnavailable)]
    [InlineData(MotivoRechazoVenta.ErrorEmision, StatusCodes.Status500InternalServerError)]
    [InlineData(MotivoRechazoVenta.Ninguno, StatusCodes.Status422UnprocessableEntity)]
    public void TC63_MapeoErroresApi_TraduceCadaMotivoAUnSoloCodigo(MotivoRechazoVenta motivo, int esperado)
    {
        MapeoErroresApi.CodigoHttp(motivo).Should().Be(esperado);
    }

    [Fact]
    public void TC63_MapeoErroresApi_CubreTodosLosMotivos()
    {
        // Si alguien agrega un motivo nuevo, esta prueba obliga a decidir su código (ningún rechazo puede salir como 2xx).
        foreach (var motivo in Enum.GetValues<MotivoRechazoVenta>())
        {
            MapeoErroresApi.CodigoHttp(motivo).Should().BeGreaterThanOrEqualTo(400, motivo.ToString());
        }
    }

    [Fact]
    public async Task TC63_EmitirDirecto_SinExistencia_MotivoStockInsuficiente()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 1);

        var r = await e.Emision.EmitirDirectoAsync(e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 5)));

        r.Exito.Should().BeFalse();
        r.Motivo.Should().Be(MotivoRechazoVenta.StockInsuficiente);
        (await e.Context.Ventas.CountAsync()).Should().Be(0, "la venta directa no deja prefactura si falla");
    }

    [Fact]
    public async Task TC63_EmitirDirecto_CreditoExcedido_MotivoCreditoNoPermitido()
    {
        var e = await EscenarioFacturacion.CrearAsync();

        // El consumidor no tiene límite de crédito.
        var r = await e.Emision.EmitirDirectoAsync(e.Formulario(e.Consumidor, MetodoPago.Credito, (e.A, 1)));

        r.Motivo.Should().Be(MotivoRechazoVenta.CreditoNoPermitido);
    }

    [Fact]
    public async Task TC63_EmitirDirecto_DescuentoSobreElMaximoDelRol_MotivoDescuentoNoPermitido()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var formulario = e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        formulario.Lineas[0].DescuentoPorcentaje = 50m;

        var r = await e.Emision.EmitirDirectoAsync(formulario);

        r.Motivo.Should().Be(MotivoRechazoVenta.DescuentoNoPermitido);
    }

    [Fact]
    public async Task TC63_EmitirDirecto_ClienteOProductoInexistente_MotivosDeDisponibilidad()
    {
        var e = await EscenarioFacturacion.CrearAsync();

        var sinCliente = e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        sinCliente.ClienteId = 9_999;
        var sinProducto = e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        sinProducto.Lineas[0].ProductoId = 9_999;

        (await e.Emision.EmitirDirectoAsync(sinCliente)).Motivo.Should().Be(MotivoRechazoVenta.ClienteNoDisponible);
        (await e.Emision.EmitirDirectoAsync(sinProducto)).Motivo.Should().Be(MotivoRechazoVenta.ProductoNoDisponible);
    }

    [Fact]
    public async Task TC63_EmitirDirecto_SinLineas_MotivoValidacion()
    {
        var e = await EscenarioFacturacion.CrearAsync();

        var r = await e.Emision.EmitirDirectoAsync(e.Formulario(e.Empresa, MetodoPago.Efectivo));

        r.Motivo.Should().Be(MotivoRechazoVenta.Validacion);
    }

    [Fact]
    public async Task TC63_EmitirDirecto_SecuenciaAgotada_MotivoSecuenciaAgotada()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        await e.Context.Secuencias.Where(s => s.Clave == "E31").ExecuteUpdateAsync(s => s.SetProperty(x => x.Hasta, 0L));

        var r = await e.Emision.EmitirDirectoAsync(e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 1)));

        r.Motivo.Should().Be(MotivoRechazoVenta.SecuenciaAgotada);
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
    }

    [Fact]
    public async Task TC63_EmitirPrefactura_DosVeces_LaSegundaEsConcurrencia()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));

        (await e.Emision.EmitirAsync(ventaId)).Motivo.Should().Be(MotivoRechazoVenta.Ninguno);
        e.Context.ChangeTracker.Clear();
        var segunda = await e.Emision.EmitirAsync(ventaId);

        segunda.Exito.Should().BeFalse();
        segunda.Motivo.Should().Be(MotivoRechazoVenta.Concurrencia);
    }

    [Fact]
    public async Task TC63_EmitirPrefactura_ExistenciaConsumidaDespues_MotivoStockInsuficiente()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 2);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        await e.Context.Inventarios.Where(i => i.ProductoId == e.A.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.CantidadStock, 1));

        var r = await e.Emision.EmitirAsync(ventaId);

        r.Motivo.Should().Be(MotivoRechazoVenta.StockInsuficiente);
    }

    [Fact]
    public async Task TC63_EmitirDirecto_Exitoso_SinMotivo()
    {
        var e = await EscenarioFacturacion.CrearAsync();

        var r = await e.Emision.EmitirDirectoAsync(e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 1)));

        r.Exito.Should().BeTrue(r.Mensaje);
        r.Motivo.Should().Be(MotivoRechazoVenta.Ninguno);
        r.FacturaId.Should().NotBeNull();
    }
}
