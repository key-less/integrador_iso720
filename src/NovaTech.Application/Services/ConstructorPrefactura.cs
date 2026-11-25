using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

/// <summary>
/// Convierte lo que llega del formulario en las líneas de una venta. El precio sale siempre de la base de
/// datos, nunca del formulario, y el descuento se limita según el rol de quien vende.
/// </summary>
internal static class ConstructorPrefactura
{
    /// <summary>Si hay <paramref name="Error"/>, <paramref name="Motivo"/> lo clasifica para la API (ver <see cref="MotivoRechazoVenta"/>).</summary>
    public sealed record Resultado(string? Error, Cliente? Cliente = null, List<DetalleVenta>? Lineas = null, MotivoRechazoVenta Motivo = MotivoRechazoVenta.Ninguno);

    public static async Task<Resultado> ConstruirAsync(ApplicationDbContext context, string? rol, VentaCreateViewModel model)
    {
        if (model.Lineas.Count == 0 || model.Lineas.Any(l => l.Cantidad < 1 || l.DescuentoPorcentaje < 0))
        {
            return new Resultado("La venta debe tener al menos un producto con cantidad mayor a cero.", Motivo: MotivoRechazoVenta.Validacion);
        }

        // El enlazador de modelos acepta cualquier entero para un enum: sin esta barrera, un formulario manipulado
        // guardaba un método de pago inexistente que después ninguna pantalla, ni el e-CF, ni el 607 sabían tratar.
        if (!Enum.IsDefined(model.MetodoPago)) return new Resultado("El método de pago indicado no es válido.");

        var cliente = await context.Clientes.FirstOrDefaultAsync(c => c.Id == model.ClienteId);
        if (cliente is null) return new Resultado("El cliente seleccionado no existe o está inactivo.", Motivo: MotivoRechazoVenta.ClienteNoDisponible);

        var ids = model.Lineas.Select(l => l.ProductoId).Distinct().ToList();
        var productos = await context.Productos.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        if (productos.Count != ids.Count) return new Resultado("Uno de los productos seleccionados no existe o está inactivo.", Motivo: MotivoRechazoVenta.ProductoNoDisponible);

        if (DescuentoExcedido(rol, model.Lineas.Select(l => (productos[l.ProductoId].CodigoSKU, l.DescuentoPorcentaje))) is { } error)
        {
            return new Resultado(error, Motivo: MotivoRechazoVenta.DescuentoNoPermitido);
        }

        // Orden estable por producto: evita interbloqueos entre emisiones simultáneas al descontar inventario.
        var lineas = model.Lineas.OrderBy(l => l.ProductoId).Select(l =>
        {
            var producto = productos[l.ProductoId];
            var linea = new DetalleVenta { Producto = producto, ProductoId = producto.Id, Cantidad = l.Cantidad, DescuentoPorcentaje = l.DescuentoPorcentaje };
            CalculoVenta.AplicarPrecio(linea, producto.PrecioUnitario);
            return linea;
        }).ToList();

        return new Resultado(null, cliente, lineas);
    }

    public static string? DescuentoExcedido(string? rol, IEnumerable<(string Sku, decimal Porcentaje)> lineas)
    {
        var maximo = PoliticaVentas.DescuentoMaximoPorcentaje(rol);
        foreach (var (sku, porcentaje) in lineas)
        {
            if (porcentaje > maximo) return $"El descuento de {sku} supera el {maximo:0.##} % autorizado para su rol.";
        }

        return null;
    }
}
