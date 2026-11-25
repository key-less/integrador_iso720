using Microsoft.EntityFrameworkCore;
using NovaTech.Application.Services;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Helpers;

namespace NovaTech.Tests.Facturacion;

/// <summary>Utilidades de las pruebas de facturación profesional: productos y clientes a la medida y movimientos retrofechados.</summary>
internal static class CarteraPrueba
{
    public static async Task<Producto> ProductoAsync(this EscenarioFacturacion e, string sku, decimal precio, int stock = 50)
    {
        var categoria = await e.Context.Categorias.Select(c => c.Id).FirstAsync();
        var producto = new Producto { CategoriaId = categoria, CodigoSKU = sku, Nombre = "Producto " + sku, PrecioUnitario = precio, CostoUnitario = 1m, Inventario = new Inventario { CantidadStock = stock } };
        e.Context.Productos.Add(producto);
        await e.Context.SaveChangesAsync();
        e.Context.ChangeTracker.Clear();
        return producto;
    }

    public static async Task<Cliente> ClienteAsync(this EscenarioFacturacion e, TipoDocumento tipo, string documento, decimal limite = 0m, string? nombre = null)
    {
        var cliente = new Cliente
        {
            NumeroDocumento = documento,
            TipoDocumento = tipo,
            NombreCompleto = nombre ?? $"Cliente {documento}",
            Email = $"{documento}@test.com",
            Telefono = "809-555-0000",
            LimiteCredito = limite
        };
        e.Context.Clientes.Add(cliente);
        await e.Context.SaveChangesAsync();
        e.Context.ChangeTracker.Clear();
        return cliente;
    }

    public static Task<int> CuentaDeAsync(this EscenarioFacturacion e, int facturaId) =>
        e.Context.CuentasPorCobrar.AsNoTracking().Where(c => c.FacturaId == facturaId).Select(c => c.Id).SingleAsync();

    /// <summary>
    /// Mueve una factura (y su venta y cuenta) a <paramref name="diasAtras"/> días antes de hoy, conservando el
    /// plazo pactado: así se prueban la antigüedad y los vencimientos sin esperar.
    /// </summary>
    public static async Task RetrofecharFacturaAsync(this EscenarioFacturacion e, int facturaId, int diasAtras, int? plazoDias = null)
    {
        var hoy = HoraDominicana.Hoy();
        var factura = await e.Context.Facturas.AsNoTracking().SingleAsync(f => f.Id == facturaId);
        var plazo = plazoDias ?? (factura.FechaVencimiento - HoraDominicana.Hoy(factura.FechaEmision)).Days;
        var emisionLocal = hoy.AddDays(-diasAtras).AddHours(10);
        var emisionUtc = emisionLocal - HoraDominicana.Desfase;
        var vence = emisionLocal.Date.AddDays(plazo);

        await e.Context.Ventas.IgnoreQueryFilters().Where(v => v.Id == factura.VentaId).ExecuteUpdateAsync(s => s.SetProperty(v => v.FechaVenta, emisionUtc));
        await e.Context.Facturas.Where(f => f.Id == facturaId).ExecuteUpdateAsync(s => s.SetProperty(f => f.FechaEmision, emisionUtc).SetProperty(f => f.FechaVencimiento, vence));
        await e.Context.CuentasPorCobrar.Where(c => c.FacturaId == facturaId).ExecuteUpdateAsync(s => s.SetProperty(c => c.FechaVencimiento, vence));
        e.Context.ChangeTracker.Clear();
    }

    /// <summary>Fija la fecha de vencimiento exacta de la cuenta (y de la factura).</summary>
    public static async Task VencerEnAsync(this EscenarioFacturacion e, int facturaId, DateTime vencimientoLocal)
    {
        await e.Context.Facturas.Where(f => f.Id == facturaId).ExecuteUpdateAsync(s => s.SetProperty(f => f.FechaVencimiento, vencimientoLocal.Date));
        await e.Context.CuentasPorCobrar.Where(c => c.FacturaId == facturaId).ExecuteUpdateAsync(s => s.SetProperty(c => c.FechaVencimiento, vencimientoLocal.Date));
        e.Context.ChangeTracker.Clear();
    }

    public static async Task RetrofecharPagosAsync(this EscenarioFacturacion e, DateTime fechaLocal)
    {
        var utc = fechaLocal - HoraDominicana.Desfase;
        await e.Context.Pagos.ExecuteUpdateAsync(s => s.SetProperty(p => p.Fecha, utc));
        e.Context.ChangeTracker.Clear();
    }

    public static async Task MarcarEnLitigioAsync(this EscenarioFacturacion e, int facturaId)
    {
        await e.Context.CuentasPorCobrar.Where(c => c.FacturaId == facturaId).ExecuteUpdateAsync(s => s.SetProperty(c => c.EstadoCuenta, EstadoCuenta.EnLitigio));
        e.Context.ChangeTracker.Clear();
    }
}
