using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Options;
using NovaTech.Application.Services;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Services;

public class DashboardIndicadoresTests
{
    [Fact]
    public async Task ObtenerResumenAsync_VentasDelMesConAlcancePorRol_YSaldoConCuentasVencidas()
    {
        using var context = TestDbContextFactory.Create();
        var categoria = await TestData.AgregarCategoriaAsync(context, "Redes");
        var rolVendedor = await TestData.AgregarRolAsync(context, RolesSistema.Vendedor);
        var luis = await TestData.AgregarUsuarioAsync(context, rolVendedor, "luis@test.com");
        var ana = await TestData.AgregarUsuarioAsync(context, rolVendedor, "ana@test.com");
        var producto = new Producto { CategoriaId = categoria.Id, CodigoSKU = "A-1", Nombre = "Producto A", PrecioUnitario = 100m, CostoUnitario = 60m, Inventario = new Inventario { CantidadStock = 50 } };
        var cliente = new Cliente { NumeroDocumento = "130000001", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Cliente Uno", Email = "c@test.com", Telefono = "809-555-0001", LimiteCredito = 100_000m };
        context.AddRange(producto, cliente);
        await context.SaveChangesAsync();

        async Task<int> VenderAsync(Usuario vendedor, MetodoPago pago, int cantidad)
        {
            var servicio = new VentaService(context, new UsuarioActualFalso { Id = vendedor.Id, Rol = RolesSistema.Vendedor }, Options.Create(new FacturacionOptions()));
            var r = await servicio.RegistrarAsync(new VentaCreateViewModel
            {
                ClienteId = cliente.Id,
                MetodoPago = pago,
                Lineas = [new VentaLineaViewModel { ProductoId = producto.Id, Cantidad = cantidad }]
            });
            r.Exito.Should().BeTrue(r.Mensaje);
            return r.VentaId!.Value;
        }

        await VenderAsync(luis, MetodoPago.Efectivo, 1);  // 118.00
        await VenderAsync(ana, MetodoPago.Credito, 2);    // 236.00, queda pendiente y al día
        var antigua = await VenderAsync(luis, MetodoPago.Credito, 3); // 354.00, se mueve al mes pasado y vence

        var haceDosMeses = DateTime.UtcNow.AddMonths(-2);
        await context.Ventas.Where(v => v.Id == antigua).ExecuteUpdateAsync(s => s.SetProperty(v => v.FechaVenta, haceDosMeses));
        await context.CuentasPorCobrar.Where(c => c.Factura.VentaId == antigua)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.FechaVencimiento, haceDosMeses.Date));

        var comoLuis = await new DashboardService(context, new UsuarioActualFalso { Id = luis.Id, Rol = RolesSistema.Vendedor }).ObtenerResumenAsync();
        var comoAdmin = await new DashboardService(context, new UsuarioActualFalso { Id = null, Rol = RolesSistema.Administrador }).ObtenerResumenAsync();

        // Luis solo cuenta su venta de este mes; la del mes pasado y la de Ana no entran.
        comoLuis.VentasMesCantidad.Should().Be(1);
        comoLuis.VentasMesTotal.Should().Be(118.00m);

        comoAdmin.VentasMesCantidad.Should().Be(2);
        comoAdmin.VentasMesTotal.Should().Be(354.00m);

        // El saldo por cobrar es de toda la empresa (la tarjeta solo se muestra a quien puede cobrar).
        comoAdmin.SaldoPorCobrar.Should().Be(590.00m);
        comoAdmin.CuentasVencidas.Should().Be(1);
    }
}
