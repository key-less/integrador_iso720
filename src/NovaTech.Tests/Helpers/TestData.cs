using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Tests.Helpers;

public static class TestData
{
    public static async Task<Categoria> AgregarCategoriaAsync(ApplicationDbContext context, string nombre)
    {
        var categoria = new Categoria { Nombre = nombre };
        context.Categorias.Add(categoria);
        await context.SaveChangesAsync();
        return categoria;
    }

    public static async Task<Rol> AgregarRolAsync(ApplicationDbContext context, string nombre)
    {
        var rol = new Rol { Nombre = nombre };
        context.Roles.Add(rol);
        await context.SaveChangesAsync();
        return rol;
    }

    public static async Task<Usuario> AgregarUsuarioAsync(ApplicationDbContext context, Rol rol, string email)
    {
        var usuario = new Usuario { NombreCompleto = $"Usuario {email}", Email = email, PasswordHash = "hash", Rol = rol };
        context.Usuarios.Add(usuario);
        await context.SaveChangesAsync();
        return usuario;
    }

    public static async Task DesactivarAsync(ApplicationDbContext context, BaseEntity entidad)
    {
        entidad.IsActive = false;
        await context.SaveChangesAsync();
    }

    public static async Task<Venta> AgregarVentaAsync(ApplicationDbContext context, Producto producto, EstadoVenta estado)
    {
        var sufijo = Guid.NewGuid().ToString("N")[..12];
        var rol = await AgregarRolAsync(context, $"Vendedor {sufijo}");
        var vendedor = await AgregarUsuarioAsync(context, rol, $"vendedor{sufijo}@test.com");
        var cliente = new Cliente
        {
            TipoDocumento = TipoDocumento.Pasaporte,
            NumeroDocumento = sufijo,
            NombreCompleto = "Cliente Venta",
            Email = $"cliente{sufijo}@test.com",
            Telefono = "809-555-0100"
        };
        var venta = new Venta
        {
            NumeroVenta = $"V-{sufijo}",
            Cliente = cliente,
            Usuario = vendedor,
            EstadoVenta = estado,
            SubTotal = producto.PrecioUnitario,
            TotalGeneral = producto.PrecioUnitario
        };
        venta.Detalles.Add(new DetalleVenta
        {
            Producto = producto,
            Cantidad = 1,
            PrecioUnitario = producto.PrecioUnitario,
            SubTotalLinea = producto.PrecioUnitario
        });
        context.Ventas.Add(venta);
        await context.SaveChangesAsync();
        return venta;
    }
}
