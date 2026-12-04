using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;
using NovaTech.Tests.Services;

namespace NovaTech.Tests.Facturacion;

/// <summary>
/// El cuadre de caja de un día lo envía quien recibió el dinero (el vendedor, en las ventas de contado) y lo aprueba o
/// lo rechaza otra persona con <see cref="Permisos.CajaAprobarCuadre"/>. Nadie aprueba su propio cuadre.
/// </summary>
public class CierreCajaTests
{
    private static DateOnly Hoy() => DateOnly.FromDateTime(HoraDominicana.Hoy());

    private static CierreCajaService Servicio(EscenarioFacturacion e, UsuarioActualFalso actor) =>
        new(e.Context, actor, new CuadreCajaService(e.Context, actor));

    private static CierreCajaViewModel Declaracion(decimal efectivo, decimal tarjeta = 0m, decimal transferencia = 0m, DateOnly? fecha = null) => new()
    {
        Fecha = fecha ?? Hoy(),
        EfectivoDeclarado = efectivo,
        TarjetaDeclarado = tarjeta,
        TransferenciaDeclarado = transferencia
    };

    /// <summary>El vendedor vende de contado 236.00 en efectivo; la venta la autoriza el supervisor.</summary>
    private static async Task<EscenarioFacturacion> VentaDeContadoAsync()
    {
        var e = await EscenarioFacturacion.CrearAsync(RolesSistema.Vendedor, stockA: 100);
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 2));
        return e;
    }

    private static async Task<int> EnviarAsync(EscenarioFacturacion e, UsuarioActualFalso cajero, decimal efectivo)
    {
        var r = await Servicio(e, cajero).EnviarAsync(Declaracion(efectivo));
        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        return r.CierreId!.Value;
    }

    [Fact]
    public async Task TC255_Enviar_GuardaLoQueDiceElSistemaYLoDeclarado_QuedaPendiente()
    {
        var e = await VentaDeContadoAsync();

        var id = await EnviarAsync(e, e.Actor, 230m);

        var cierre = (await Servicio(e, e.Actor).ObtenerAsync(id))!;
        cierre.Estado.Should().Be(EstadoCierreCaja.Pendiente);
        cierre.CajeroId.Should().Be(e.Actor.Id, "la venta de contado la cobró el vendedor, aunque la autorizó otro");
        cierre.SistemaEfectivo.Should().Be(236m);
        cierre.NetoSistema.Should().Be(236m);
        cierre.TotalDeclarado.Should().Be(230m);
        cierre.Diferencia.Should().Be(-6m, "faltan 6.00 en la caja");
        cierre.PuedeAprobar.Should().BeFalse("nadie aprueba su propio cuadre");
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "CuadreCajaEnviado" && a.UsuarioId == e.Actor.Id)).Should().Be(1);
    }

    [Fact]
    public async Task TC255_Enviar_DeUnDiaFuturoOConMontosNegativos_NoSeGuarda()
    {
        var e = await VentaDeContadoAsync();

        var futuro = await Servicio(e, e.Actor).EnviarAsync(Declaracion(236m, fecha: Hoy().AddDays(1)));
        var negativo = await Servicio(e, e.Actor).EnviarAsync(Declaracion(-1m));

        futuro.Exito.Should().BeFalse();
        futuro.Mensaje.Should().Contain("futuro");
        negativo.Exito.Should().BeFalse();
        (await e.Context.CierresCaja.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TC256_Enviar_OtraVezElMismoDia_SoloSiElAnteriorFueRechazado()
    {
        var e = await VentaDeContadoAsync();
        var primero = await EnviarAsync(e, e.Actor, 236m);

        var repetido = await Servicio(e, e.Actor).EnviarAsync(Declaracion(236m));
        repetido.Exito.Should().BeFalse();
        repetido.Mensaje.Should().Contain("Ya envió el cuadre");

        (await Servicio(e, e.Autorizador).RechazarAsync(primero, "Faltan los vouchers")).Exito.Should().BeTrue();
        e.Context.ChangeTracker.Clear();

        (await Servicio(e, e.Actor).EnviarAsync(Declaracion(236m))).Exito.Should().BeTrue("un cuadre rechazado se corrige y se envía de nuevo");
    }

    [Fact]
    public async Task TC257_Aprobar_OtroSupervisor_QuedaAprobadoConQuienYCuando()
    {
        var e = await VentaDeContadoAsync();
        var id = await EnviarAsync(e, e.Actor, 236m);

        var r = await Servicio(e, e.Autorizador).AprobarAsync(id);

        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();
        var cierre = (await Servicio(e, e.Autorizador).ObtenerAsync(id))!;
        cierre.Estado.Should().Be(EstadoCierreCaja.Aprobado);
        cierre.RevisadoPorId.Should().Be(e.Autorizador.Id);
        cierre.FechaRevision.Should().NotBeNull();
        cierre.PuedeAprobar.Should().BeFalse("ya no está pendiente");
        (await e.Context.RegistrosAuditoria.CountAsync(a => a.Accion == "CuadreCajaAprobado" && a.UsuarioId == e.Autorizador.Id)).Should().Be(1);
        (await Servicio(e, e.Autorizador).AprobarAsync(id)).Exito.Should().BeFalse("un cuadre se aprueba una sola vez");
    }

    [Fact]
    public async Task TC257_ElPropioCuadre_NoLoApruebaNiLoRechazaQuienLoEnvio_AunqueSeaSupervisor()
    {
        var e = await VentaDeContadoAsync();
        var credito = await e.FacturarAsync(e.Empresa, MetodoPago.Credito, (e.A, 1));
        var cuentaId = await e.CuentaDeAsync(credito);
        var cobro = await ServiciosPrueba.Facturacion(e.Context, e.Autorizador).RegistrarPagoAsync(new PagoCuentaViewModel
        {
            CuentaId = cuentaId,
            ClaveOperacion = Guid.NewGuid(),
            Monto = 30m,
            MetodoPago = MetodoPago.Efectivo
        });
        cobro.Exito.Should().BeTrue(cobro.Mensaje);
        e.Context.ChangeTracker.Clear();
        var id = await EnviarAsync(e, e.Autorizador, 30m);

        var aprobar = await Servicio(e, e.Autorizador).AprobarAsync(id);
        var rechazar = await Servicio(e, e.Autorizador).RechazarAsync(id, "Me equivoqué al contar");

        aprobar.Exito.Should().BeFalse();
        aprobar.Mensaje.Should().Contain("otra persona");
        rechazar.Exito.Should().BeFalse();
        (await e.Context.CierresCaja.AsNoTracking().SingleAsync()).Estado.Should().Be(EstadoCierreCaja.Pendiente);
    }

    [Fact]
    public async Task TC257_Aprobar_SinPermiso_NoCambiaNada()
    {
        var e = await VentaDeContadoAsync();
        var id = await EnviarAsync(e, e.Actor, 236m);
        var cobrador = await e.OtroUsuarioAsync(RolesSistema.Facturacion);

        var r = await Servicio(e, cobrador).AprobarAsync(id);

        r.Exito.Should().BeFalse();
        (await e.Context.CierresCaja.AsNoTracking().SingleAsync()).Estado.Should().Be(EstadoCierreCaja.Pendiente);
    }

    [Fact]
    public async Task TC258_Rechazar_GuardaElMotivo_YSinMotivoNoCambiaNada()
    {
        var e = await VentaDeContadoAsync();
        var id = await EnviarAsync(e, e.Actor, 200m);

        var sinMotivo = await Servicio(e, e.Autorizador).RechazarAsync(id, "  ");
        sinMotivo.Exito.Should().BeFalse();

        var r = await Servicio(e, e.Autorizador).RechazarAsync(id, "Faltan 36.00 en efectivo");
        r.Exito.Should().BeTrue(r.Mensaje);
        e.Context.ChangeTracker.Clear();

        var cierre = (await Servicio(e, e.Actor).ObtenerAsync(id))!;
        cierre.Estado.Should().Be(EstadoCierreCaja.Rechazado);
        cierre.MotivoRechazo.Should().Be("Faltan 36.00 en efectivo");
        cierre.RevisadoPorId.Should().Be(e.Autorizador.Id);
    }

    [Fact]
    public async Task TC259_Aprobar_SiEntroDineroDespuesDeEnviarlo_NoSeApruebaYQuedaPendiente()
    {
        var e = await VentaDeContadoAsync();
        var id = await EnviarAsync(e, e.Actor, 236m);
        await e.FacturarAsync(e.Empresa, MetodoPago.Efectivo, (e.A, 1));

        var r = await Servicio(e, e.Autorizador).AprobarAsync(id);

        r.Exito.Should().BeFalse();
        r.Mensaje.Should().Contain("cambió");
        (await e.Context.CierresCaja.AsNoTracking().SingleAsync()).Estado.Should().Be(EstadoCierreCaja.Pendiente);
    }

    [Fact]
    public async Task TC260_Listar_QuienApruebaVeLosDeTodos_ElVendedorSoloLosSuyos()
    {
        var e = await VentaDeContadoAsync();
        await EnviarAsync(e, e.Actor, 236m);
        var otroVendedor = await e.OtroUsuarioAsync(RolesSistema.Vendedor);
        await EnviarAsync(e, otroVendedor, 0m);

        var pendientes = await Servicio(e, e.Autorizador).ListarAsync(EstadoCierreCaja.Pendiente);
        var propios = await Servicio(e, e.Actor).ListarAsync(null);
        var otro = await Servicio(e, otroVendedor).ObtenerAsync(propios.Single().Id);

        pendientes.Should().HaveCount(2);
        propios.Should().ContainSingle().Which.CajeroId.Should().Be(e.Actor.Id);
        otro.Should().BeNull("un vendedor no ve el cuadre de otro");
    }

    [Fact]
    public void TC261_Matriz_CuadranQuienesRecibenDinero_ApruebanSoloSupervisorYAdministrador()
    {
        foreach (var rol in new[] { RolesSistema.Vendedor, RolesSistema.Supervisor, RolesSistema.Facturacion, RolesSistema.Administrador })
        {
            MatrizPermisos.Tiene(rol, Permisos.CajaCuadrar).Should().BeTrue(rol);
        }

        MatrizPermisos.Tiene(RolesSistema.Supervisor, Permisos.CajaAprobarCuadre).Should().BeTrue();
        MatrizPermisos.Tiene(RolesSistema.Administrador, Permisos.CajaAprobarCuadre).Should().BeTrue();
        MatrizPermisos.Tiene(RolesSistema.Vendedor, Permisos.CajaAprobarCuadre).Should().BeFalse();
        MatrizPermisos.Tiene(RolesSistema.Facturacion, Permisos.CajaAprobarCuadre).Should().BeFalse();
    }
}
