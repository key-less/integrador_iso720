using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

/// <summary>La prefactura es un borrador: no descuenta inventario, no consume e-NCF y se puede editar o borrar.</summary>
public class PrefacturaTests
{
    [Fact]
    public async Task Guardar_NoTocaInventarioNiConsumeENcf()
    {
        var e = await EscenarioFacturacion.CrearAsync();

        var r = await e.Ventas.GuardarPrefacturaAsync(e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 2)));

        r.Exito.Should().BeTrue(r.Mensaje);
        var venta = await e.Context.Ventas.AsNoTracking().SingleAsync();
        venta.EstadoVenta.Should().Be(EstadoVenta.Pendiente);
        venta.NumeroVenta.Should().StartWith("P-");
        venta.TotalGeneral.Should().Be(236m);
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
        (await e.Context.Facturas.CountAsync()).Should().Be(0);
        (await e.SiguienteAsync("E31")).Should().Be(1, "el e-NCF solo se toma al emitir");
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "PrefacturaGuardada")).Should().Be(1);
    }

    [Fact]
    public async Task Guardar_ProductoSinExistencia_SePermitePorqueEsUnaCotizacion()
    {
        var e = await EscenarioFacturacion.CrearAsync(stockA: 0);

        var r = await e.Ventas.GuardarPrefacturaAsync(e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 5)));

        r.Exito.Should().BeTrue(r.Mensaje);
    }

    [Fact]
    public async Task Guardar_MismaClaveDeOperacion_NoDuplica()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var formulario = e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 1));

        var primera = await e.Ventas.GuardarPrefacturaAsync(formulario);
        var segunda = await e.Ventas.GuardarPrefacturaAsync(formulario);

        segunda.Exito.Should().BeTrue();
        segunda.EsReintento.Should().BeTrue();
        segunda.VentaId.Should().Be(primera.VentaId);
        (await e.Context.Ventas.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task TC219_Guardar_ClaveDeOtroVendedor_NoRevelaSuPrefactura()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var formulario = e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var primera = await e.Ventas.GuardarPrefacturaAsync(formulario);
        var ajeno = ServiciosPrueba.Ventas(e.Context, await e.OtroUsuarioAsync(RolesSistema.Vendedor));

        var respuesta = await ajeno.GuardarPrefacturaAsync(formulario);

        respuesta.Exito.Should().BeFalse();
        respuesta.VentaId.Should().BeNull();
        respuesta.NumeroVenta.Should().BeNull();
        respuesta.Mensaje.Should().NotContain(primera.NumeroVenta!);
        (await e.Context.Ventas.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Actualizar_ReemplazaLasLineasYRecalculaLosTotales()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var id = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var edicion = (await e.Ventas.ObtenerPrefacturaParaEdicionAsync(id))!;
        edicion.Lineas = [new VentaLineaViewModel { ProductoId = e.B.Id, Cantidad = 3 }];
        edicion.ClienteId = e.Consumidor.Id;

        var r = await e.Ventas.ActualizarPrefacturaAsync(id, edicion);

        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        var venta = await e.Context.Ventas.AsNoTracking().Include(v => v.Detalles).SingleAsync();
        venta.ClienteId.Should().Be(e.Consumidor.Id);
        venta.Detalles.Should().ContainSingle().Which.ProductoId.Should().Be(e.B.Id);
        venta.SubTotal.Should().Be(150m);
        venta.TotalGeneral.Should().Be(177m);
        venta.EstadoVenta.Should().Be(EstadoVenta.Pendiente);
    }

    [Fact]
    public async Task Actualizar_ConVersionDesactualizada_SeRechazaSinPisarElCambioAjeno()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var id = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var miCopia = (await e.Ventas.ObtenerPrefacturaParaEdicionAsync(id))!;
        var copiaAjena = (await e.Ventas.ObtenerPrefacturaParaEdicionAsync(id))!;
        copiaAjena.Lineas[0].Cantidad = 5;
        (await e.Ventas.ActualizarPrefacturaAsync(id, copiaAjena)).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        miCopia.Lineas[0].Cantidad = 1;
        var r = await e.Ventas.ActualizarPrefacturaAsync(id, miCopia);

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Be(MensajesNegocio.ConflictoConcurrencia);
        (await e.Context.DetallesVenta.AsNoTracking().SingleAsync()).Cantidad.Should().Be(5);
    }

    [Fact]
    public async Task Actualizar_SinVersion_SeRechaza()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var id = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));

        var r = await e.Ventas.ActualizarPrefacturaAsync(id, e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 9)));

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Be(MensajesNegocio.VersionRegistroRequerida);
    }

    [Fact]
    public async Task Eliminar_BorraLaPrefacturaYSusLineasSinTocarInventario()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var id = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2), (e.B, 1));

        var r = await e.Ventas.EliminarPrefacturaAsync(id);

        r.Exito.Should().BeTrue(r.Mensaje);
        (await e.Context.Ventas.IgnoreQueryFilters().CountAsync()).Should().Be(0);
        (await e.Context.DetallesVenta.IgnoreQueryFilters().CountAsync()).Should().Be(0);
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "PrefacturaEliminada")).Should().Be(1);
    }

    [Fact]
    public async Task FacturaEmitida_YaNoSeEditaNiSeBorra()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var id = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var edicion = (await e.Ventas.ObtenerPrefacturaParaEdicionAsync(id))!;
        (await e.Emision.EmitirAsync(id)).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        var editar = await e.Ventas.ActualizarPrefacturaAsync(id, edicion);
        var borrar = await e.Ventas.EliminarPrefacturaAsync(id);

        editar.Exito.Should().BeFalse();
        borrar.Exito.Should().BeFalse();
        (await e.Ventas.ObtenerPrefacturaParaEdicionAsync(id)).Should().BeNull();
        (await e.Ventas.ObtenerVistaPreviaAsync(id)).Should().BeNull();
        (await e.Context.Facturas.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Vendedor_NoVeNiModificaPrefacturasDeOtroVendedor_ElSupervisorSi()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var id = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        var ajeno = ServiciosPrueba.Ventas(e.Context, await e.OtroUsuarioAsync(RolesSistema.Vendedor));
        var supervisor = ServiciosPrueba.Ventas(e.Context, await e.OtroUsuarioAsync(RolesSistema.Supervisor));

        (await ajeno.ObtenerPrefacturaParaEdicionAsync(id)).Should().BeNull();
        (await ajeno.ObtenerVistaPreviaAsync(id)).Should().BeNull();
        (await ajeno.ListarPrefacturasAsync(new VentaFiltroViewModel())).Items.Should().BeEmpty();
        (await ajeno.EliminarPrefacturaAsync(id)).Exito.Should().BeFalse();
        (await ServiciosPrueba.Emision(e.Context, await e.OtroUsuarioAsync(RolesSistema.Vendedor)).EmitirAsync(id)).Exito.Should().BeFalse();

        (await supervisor.ListarPrefacturasAsync(new VentaFiltroViewModel())).Items.Should().ContainSingle();
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Pendiente);
    }

    [Fact]
    public async Task ListarPrefacturas_NoIncluyeLasYaEmitidas()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var pendiente = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));

        var pagina = await e.Ventas.ListarPrefacturasAsync(new VentaFiltroViewModel());

        pagina.Items.Should().ContainSingle().Which.Id.Should().Be(pendiente);
    }

    [Fact]
    public async Task VistaPrevia_SiElPrecioDeCatalogoCambio_ActualizaLaPrefacturaYLoAvisa()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var id = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        await e.Context.Productos.Where(p => p.Id == e.A.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.PrecioUnitario, 120m));

        var previa = (await e.Ventas.ObtenerVistaPreviaAsync(id))!;

        previa.Documento.EsPrefactura.Should().BeTrue();
        previa.Documento.Total.Should().Be(283.20m);
        previa.Avisos.Should().Contain(a => a.Contains("precios de catálogo cambiaron"));
        previa.TipoQueSeEmitira.Should().Be(TipoEcf.CreditoFiscal);
        e.Context.ChangeTracker.Clear();
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).TotalGeneral.Should().Be(283.20m);
    }

    [Fact]
    public async Task VistaPrevia_AvisaExistenciaInsuficienteYProductoInactivo()
    {
        var e = await EscenarioFacturacion.CrearAsync();
        var id = await e.GuardarPrefacturaAsync(e.Consumidor, MetodoPago.Efectivo, (e.A, 2), (e.B, 5));
        await e.Context.Productos.Where(p => p.Id == e.A.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsActive, false));

        var previa = (await e.Ventas.ObtenerVistaPreviaAsync(id))!;

        previa.TipoQueSeEmitira.Should().Be(TipoEcf.Consumo);
        previa.Avisos.Should().Contain(a => a.Contains("Existencia insuficiente de B-1"));
        previa.Avisos.Should().Contain(a => a.Contains("A-1") && a.Contains("inactivo"));
    }
}
