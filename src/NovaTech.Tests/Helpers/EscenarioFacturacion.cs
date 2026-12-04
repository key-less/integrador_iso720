using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Ecf;
using NovaTech.Application.Options;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;
using NovaTech.Tests.Services;

namespace NovaTech.Tests.Helpers;

/// <summary>
/// Datos mínimos para probar el ciclo prefactura → factura electrónica → nota de crédito → cobro:
/// un cliente con RNC (recibe E31), un consumidor sin RNC (recibe E32) y dos productos con existencia.
/// <see cref="Actor"/> vende (guarda la prefactura) y <see cref="Autorizador"/>, un Supervisor distinto, la autoriza:
/// nadie autoriza su propia venta.
/// </summary>
public sealed record EscenarioFacturacion(ApplicationDbContext Context, UsuarioActualFalso Actor, UsuarioActualFalso Autorizador, Cliente Empresa, Cliente Consumidor, Producto A, Producto B)
{
    public const decimal PrecioA = 100m;
    public const decimal PrecioB = 50m;

    public static async Task<EscenarioFacturacion> CrearAsync(string rol = RolesSistema.Supervisor, int stockA = 10, int stockB = 3)
    {
        var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var usuario = await TestData.AgregarUsuarioAsync(context, await TestData.AgregarRolAsync(context, rol), "actor@test.com");
        var autorizador = await TestData.AgregarUsuarioAsync(context, await TestData.AgregarRolAsync(context, "Supervisor que autoriza"), "autoriza@test.com");

        var a = new Producto { CategoriaId = categoria.Id, CodigoSKU = "A-1", Nombre = "Producto A", PrecioUnitario = PrecioA, CostoUnitario = 60m, Inventario = new Inventario { CantidadStock = stockA } };
        var b = new Producto { CategoriaId = categoria.Id, CodigoSKU = "B-1", Nombre = "Producto B", PrecioUnitario = PrecioB, CostoUnitario = 30m, Inventario = new Inventario { CantidadStock = stockB } };
        var empresa = new Cliente { NumeroDocumento = "130000001", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Empresa Uno", Email = "e@test.com", Telefono = "809-555-0001", LimiteCredito = 100_000m };
        var consumidor = new Cliente { NumeroDocumento = "PA123456", TipoDocumento = TipoDocumento.Pasaporte, NombreCompleto = "Consumidor Uno", Email = "p@test.com", Telefono = "809-555-0002" };
        context.AddRange(a, b, empresa, consumidor);
        await context.SaveChangesAsync();

        return new EscenarioFacturacion(context, new UsuarioActualFalso { Id = usuario.Id, Rol = rol },
            new UsuarioActualFalso { Id = autorizador.Id, Rol = RolesSistema.Supervisor }, empresa, consumidor, a, b);
    }

    public VentaService Ventas => ServiciosPrueba.Ventas(Context, Actor);
    /// <summary>Emisión en nombre de <see cref="Autorizador"/>: autorizar una prefactura es emitirla.</summary>
    public EmisionService Emision => ServiciosPrueba.Emision(Context, Autorizador);
    public NotaCreditoService Notas => ServiciosPrueba.NotasCredito(Context, Actor);
    public FacturacionService Facturacion => ServiciosPrueba.Facturacion(Context, Actor);

    /// <summary>Otro usuario sobre la misma base de datos, para probar el alcance por vendedor.</summary>
    public async Task<UsuarioActualFalso> OtroUsuarioAsync(string rol)
    {
        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var usuario = await TestData.AgregarUsuarioAsync(Context, await TestData.AgregarRolAsync(Context, $"{rol} {sufijo}"), $"{sufijo}@test.com");
        return new UsuarioActualFalso { Id = usuario.Id, Rol = rol };
    }

    public VentaCreateViewModel Formulario(Cliente cliente, MetodoPago pago, params (Producto Producto, int Cantidad)[] lineas) => new()
    {
        ClienteId = cliente.Id,
        MetodoPago = pago,
        Lineas = lineas.Select(l => new VentaLineaViewModel { ProductoId = l.Producto.Id, Cantidad = l.Cantidad }).ToList()
    };

    public async Task<int> GuardarPrefacturaAsync(Cliente cliente, MetodoPago pago, params (Producto Producto, int Cantidad)[] lineas)
    {
        var r = await Ventas.GuardarPrefacturaAsync(Formulario(cliente, pago, lineas));
        r.Exito.Should().BeTrue(r.Mensaje);
        Context.ChangeTracker.Clear();
        return r.VentaId!.Value;
    }

    /// <summary>Guarda y emite. Devuelve el identificador de la factura.</summary>
    public async Task<int> FacturarAsync(Cliente cliente, MetodoPago pago, params (Producto Producto, int Cantidad)[] lineas)
    {
        var ventaId = await GuardarPrefacturaAsync(cliente, pago, lineas);
        var r = await Emision.EmitirAsync(ventaId);
        r.Exito.Should().BeTrue(r.Mensaje);
        Context.ChangeTracker.Clear();
        return r.FacturaId!.Value;
    }

    public Task<int> ExistenciaAsync(Producto producto) =>
        Context.Inventarios.AsNoTracking().Where(i => i.ProductoId == producto.Id).Select(i => i.CantidadStock).SingleAsync();

    public Task<long> SiguienteAsync(string clave) =>
        Context.Secuencias.AsNoTracking().Where(s => s.Clave == clave).Select(s => s.Siguiente).SingleAsync();

    public Task<ComprobanteElectronico> ComprobanteVigenteAsync(int facturaId) =>
        Context.ComprobantesElectronicos.AsNoTracking().Where(c => c.FacturaId == facturaId).OrderByDescending(c => c.Id).FirstAsync();

    public static EcfOptions ConRechazoForzado()
    {
        var opciones = ServiciosPrueba.OpcionesEcf();
        opciones.Simulador.ForzarRechazo = true;
        return opciones;
    }
}

/// <summary>Emisor que simula la red caída: la DGII no responde.</summary>
public sealed class EmisorSinConexion : IEmisorEcf
{
    public Task<RespuestaDgii> EnviarAsync(SolicitudEnvio solicitud, CancellationToken cancelacion = default) =>
        throw new HttpRequestException("Sin conexión con la DGII.");
}
