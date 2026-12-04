using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

/// <summary>
/// Toda venta queda pendiente hasta que otra persona con <see cref="Permisos.VentasAutorizar"/> la autoriza. Solo al
/// autorizarla se descuenta el inventario y se emite la factura. Quien la rechaza deja un motivo y el inventario no se toca.
/// </summary>
public class AutorizacionVentaTests
{
    [Fact]
    public async Task TC241_Autorizar_OtroSupervisor_DescuentaInventarioYRegistraQuienAutorizo()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 3));
        (await e.ExistenciaAsync(e.A)).Should().Be(10, "una venta pendiente no descarga productos");

        var r = await e.Emision.EmitirAsync(ventaId);

        r.Exito.Should().BeTrue(r.Mensaje);
        (await e.ExistenciaAsync(e.A)).Should().Be(7);
        var venta = await e.Context.Ventas.AsNoTracking().SingleAsync(v => v.Id == ventaId);
        venta.EstadoVenta.Should().Be(EstadoVenta.Facturada);
        venta.UsuarioId.Should().Be(e.Actor.Id, "la venta sigue siendo de quien la hizo");
        venta.RevisadaPorId.Should().Be(e.Autorizador.Id);
        venta.FechaRevision.Should().NotBeNull();
        venta.MotivoRechazo.Should().BeNull();
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "VentaAutorizada" && a.UsuarioId == e.Autorizador.Id)).Should().Be(1);
    }

    [Fact]
    public async Task TC242_Autorizar_SuPropiaVenta_SeRechazaAunqueTengaElPermiso()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Supervisor);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));

        var r = await ServiciosPrueba.Emision(e.Context, e.Actor).EmitirAsync(ventaId);

        r.Exito.Should().BeFalse();
        r.Motivo.Should().Be(MotivoRechazoVenta.AutorizacionNoPermitida);
        r.Mensaje.Should().Contain("otra persona");
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
        (await e.Context.Facturas.CountAsync()).Should().Be(0);
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Pendiente);
    }

    [Fact]
    public async Task TC242_Autorizar_SinPermiso_SeRechazaSinTocarInventario()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        // Un usuario que ve todas las ventas pero no puede autorizarlas (Facturación cobra, no autoriza).
        var cobrador = await e.OtroUsuarioAsync(RolesSistema.Facturacion);

        var r = await ServiciosPrueba.Emision(e.Context, cobrador).EmitirAsync(ventaId);

        r.Exito.Should().BeFalse();
        r.Motivo.Should().Be(MotivoRechazoVenta.AutorizacionNoPermitida);
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Pendiente);
    }

    [Fact]
    public async Task TC243_Rechazar_GuardaMotivoYQuienRechazo_SinTocarInventario()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 4));

        var r = await ServiciosPrueba.Ventas(e.Context, e.Autorizador).RechazarAsync(ventaId, "  El cliente pidió otro modelo.  ");

        r.Exito.Should().BeTrue(r.Mensaje);
        var venta = await e.Context.Ventas.AsNoTracking().SingleAsync();
        venta.EstadoVenta.Should().Be(EstadoVenta.Rechazada);
        venta.MotivoRechazo.Should().Be("El cliente pidió otro modelo.");
        venta.RevisadaPorId.Should().Be(e.Autorizador.Id);
        venta.FechaRevision.Should().NotBeNull();
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "VentaRechazada")).Should().Be(1);
    }

    [Fact]
    public async Task TC243_Rechazada_YaNoSeAutorizaNiSeVuelveARechazarNiSeEdita()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var autorizador = ServiciosPrueba.Ventas(e.Context, e.Autorizador);
        (await autorizador.RechazarAsync(ventaId, "Precio mal negociado")).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        (await e.Emision.EmitirAsync(ventaId)).Exito.Should().BeFalse();
        (await autorizador.RechazarAsync(ventaId, "Otra vez")).Exito.Should().BeFalse();
        (await e.Ventas.ObtenerPrefacturaParaEdicionAsync(ventaId)).Should().BeNull();
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no")]
    public async Task TC243_Rechazar_SinMotivoSuficiente_NoCambiaNada(string motivo)
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));

        var r = await ServiciosPrueba.Ventas(e.Context, e.Autorizador).RechazarAsync(ventaId, motivo);

        r.Exito.Should().BeFalse();
        r.Motivo.Should().Be(MotivoRechazoVenta.Validacion);
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Pendiente);
    }

    [Fact]
    public async Task TC243_Rechazar_SinPermiso_NoCambiaNada()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));

        var r = await e.Ventas.RechazarAsync(ventaId, "Me arrepentí de la venta");

        r.Exito.Should().BeFalse();
        r.Motivo.Should().Be(MotivoRechazoVenta.AutorizacionNoPermitida);
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Pendiente);
    }

    [Fact]
    public async Task TC244_Solicitar_ConExistencia_QuedaPendienteSinDescontarInventario()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);

        var r = await e.Ventas.SolicitarAsync(e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 10)));

        r.Exito.Should().BeTrue(r.Mensaje);
        r.Mensaje.Should().Contain("autoriz");
        (await e.Context.Ventas.AsNoTracking().SingleAsync()).EstadoVenta.Should().Be(EstadoVenta.Pendiente);
        (await e.ExistenciaAsync(e.A)).Should().Be(10);
    }

    [Fact]
    public async Task TC244_Solicitar_SinExistenciaSuficiente_SeRechazaSinRevelarLaCantidad()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor, stockA: 3);

        var r = await e.Ventas.SolicitarAsync(e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 4)));

        r.Exito.Should().BeFalse();
        r.Motivo.Should().Be(MotivoRechazoVenta.StockInsuficiente);
        r.Mensaje.Should().Contain(e.A.Nombre).And.NotContain("3", "el punto de venta no debe conocer la cantidad en existencia");
        (await e.Context.Ventas.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TC244_Solicitar_ReintentoConLaMismaClave_DevuelveLaMismaVentaAunqueYaEsteAutorizada()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var formulario = e.Formulario(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var primera = await e.Ventas.SolicitarAsync(formulario);
        (await e.Emision.EmitirAsync(primera.VentaId!.Value)).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        var reintento = await e.Ventas.SolicitarAsync(formulario);

        reintento.Exito.Should().BeTrue(reintento.Mensaje);
        reintento.EsReintento.Should().BeTrue();
        reintento.VentaId.Should().Be(primera.VentaId);
        (await e.Context.Ventas.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task TC245_Detalle_IncluyeEstadoQuienRevisoYMotivo()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Credito, (e.A, 2));
        (await ServiciosPrueba.Ventas(e.Context, e.Autorizador).RechazarAsync(ventaId, "Cliente con atraso")).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        var detalle = await e.Ventas.ObtenerDetalleAsync(ventaId);

        detalle.Should().NotBeNull();
        detalle!.EstadoVenta.Should().Be(EstadoVenta.Rechazada);
        detalle.MotivoRechazo.Should().Be("Cliente con atraso");
        detalle.RevisadaPor.Should().NotBeNullOrWhiteSpace();
        detalle.VendedorId.Should().Be(e.Actor.Id);
        detalle.MetodoPago.Should().Be(MetodoPago.Credito);
        detalle.Lineas.Should().ContainSingle(l => l.ProductoId == e.A.Id && l.Cantidad == 2);
    }

    [Fact]
    public async Task TC245_QuienAutoriza_NoEditaNiBorraLaVentaPendienteDeOtro()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor);
        var ventaId = await e.GuardarPrefacturaAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));
        var edicion = (await e.Ventas.ObtenerPrefacturaParaEdicionAsync(ventaId))!;
        edicion.Lineas[0].Cantidad = 5;
        var supervisor = ServiciosPrueba.Ventas(e.Context, e.Autorizador);

        (await supervisor.ObtenerPrefacturaParaEdicionAsync(ventaId)).Should().BeNull("si la editara, autorizaría su propio cambio");
        (await supervisor.ActualizarPrefacturaAsync(ventaId, edicion)).Exito.Should().BeFalse();
        (await supervisor.EliminarPrefacturaAsync(ventaId)).Exito.Should().BeFalse();
        e.Context.ChangeTracker.Clear();

        (await e.Context.DetallesVenta.AsNoTracking().SingleAsync()).Cantidad.Should().Be(1);
        (await supervisor.ObtenerVistaPreviaAsync(ventaId)).Should().NotBeNull("quien autoriza sí revisa la venta");
    }

    [Fact]
    public void TC246_Matriz_SoloSupervisorYAdministradorAutorizan_ElVendedorNoVeExistencias()
    {
        MatrizPermisos.Tiene(RolesSistema.Administrador, Permisos.VentasAutorizar).Should().BeTrue();
        MatrizPermisos.Tiene(RolesSistema.Supervisor, Permisos.VentasAutorizar).Should().BeTrue();

        MatrizPermisos.Tiene(RolesSistema.Vendedor, Permisos.VentasAutorizar).Should().BeFalse();
        MatrizPermisos.Tiene(RolesSistema.Vendedor, Permisos.FacturacionEmitir).Should().BeFalse();
        MatrizPermisos.Tiene(RolesSistema.Vendedor, Permisos.InventarioVer).Should().BeFalse();
        MatrizPermisos.Tiene(RolesSistema.Vendedor, Permisos.ReporteInventario).Should().BeFalse();
        MatrizPermisos.Tiene(RolesSistema.Vendedor, Permisos.VentasCrear).Should().BeTrue();
        MatrizPermisos.Tiene(RolesSistema.Facturacion, Permisos.VentasAutorizar).Should().BeFalse();
    }
}
