using Microsoft.EntityFrameworkCore;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;

namespace NovaTech.Infrastructure.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(ApplicationDbContext context)
    {
        // Idempotente: en una base creada en la Parte 1 (sin Supervisor) agrega solo los roles que faltan.
        var rolesRequeridos = new (string Nombre, string Descripcion)[]
        {
            (RolesSistema.Administrador, "Acceso total al sistema"),
            (RolesSistema.Supervisor, "Supervisa ventas, inventario, cobros y reportes de todo el equipo"),
            (RolesSistema.Vendedor, "Registra ventas y gestiona clientes; solo ve sus propias ventas"),
            (RolesSistema.Almacen, "Consulta de inventario y existencias"),
            (RolesSistema.Facturacion, "Gestión de facturas y cobros")
        };

        var existentes = await context.Roles.IgnoreQueryFilters().Select(r => r.Nombre).ToListAsync();
        var faltantes = rolesRequeridos.Where(r => !existentes.Contains(r.Nombre)).ToList();
        if (faltantes.Count > 0)
        {
            await context.Roles.AddRangeAsync(faltantes.Select(r => new Rol { Nombre = r.Nombre, Descripcion = r.Descripcion }));
            await context.SaveChangesAsync();
        }

        if (!await context.Categorias.IgnoreQueryFilters().AnyAsync())
        {
            var categorias = new List<Categoria>
            {
                new Categoria { Nombre = "Equipos de Cómputo", Descripcion = "Laptops, Desktops, Workstations" },
                new Categoria { Nombre = "Redes y Telecomunicaciones", Descripcion = "Routers, Switches, Access Points" },
                new Categoria { Nombre = "Accesorios y Periféricos", Descripcion = "Teclados, Mouse, Monitores" },
                new Categoria { Nombre = "Servidores y Almacenamiento", Descripcion = "Servidores, NAS, SAN" }
            };
            await context.Categorias.AddRangeAsync(categorias);
            await context.SaveChangesAsync();
        }

        if (!await context.Productos.IgnoreQueryFilters().AnyAsync())
        {
            var catComputo = await context.Categorias.FirstOrDefaultAsync(c => c.Nombre == "Equipos de Cómputo");
            var catRedes = await context.Categorias.FirstOrDefaultAsync(c => c.Nombre == "Redes y Telecomunicaciones");
            var catAccesorios = await context.Categorias.FirstOrDefaultAsync(c => c.Nombre == "Accesorios y Periféricos");
            var catServidores = await context.Categorias.FirstOrDefaultAsync(c => c.Nombre == "Servidores y Almacenamiento");

            if (catComputo != null && catRedes != null && catAccesorios != null && catServidores != null)
            {
                var productos = new List<Producto>
                {
                    new Producto { CategoriaId = catComputo.Id, CodigoSKU = "SKU-PC-001", Nombre = "Laptop Dell Latitude 5420", CostoUnitario = 800.00m, PrecioUnitario = 1200.00m, StockMinimo = 5 },
                    new Producto { CategoriaId = catComputo.Id, CodigoSKU = "SKU-PC-002", Nombre = "Desktop HP ProDesk 600", CostoUnitario = 600.00m, PrecioUnitario = 950.00m, StockMinimo = 5 },
                    new Producto { CategoriaId = catRedes.Id, CodigoSKU = "SKU-NET-001", Nombre = "Cisco Catalyst 2960-X", Descripcion = "Switch gestionable 24 puertos Gigabit", CostoUnitario = 1500.00m, PrecioUnitario = 2200.00m, StockMinimo = 2 },
                    new Producto { CategoriaId = catRedes.Id, CodigoSKU = "SKU-NET-002", Nombre = "Ubiquiti UniFi AP AC Pro", Descripcion = "Access point de doble banda", CostoUnitario = 120.00m, PrecioUnitario = 200.00m, StockMinimo = 10 },
                    new Producto { CategoriaId = catRedes.Id, CodigoSKU = "SKU-NET-003", Nombre = "Fortinet FortiGate 60F", Descripcion = "Firewall de nueva generación para sucursales", CostoUnitario = 650.00m, PrecioUnitario = 980.00m, StockMinimo = 3 },
                    new Producto { CategoriaId = catRedes.Id, CodigoSKU = "SKU-NET-004", Nombre = "MikroTik CCR2004-16G-2S+", Descripcion = "Router de núcleo 16 puertos Gigabit y 2 SFP+", CostoUnitario = 420.00m, PrecioUnitario = 640.00m, StockMinimo = 3 },
                    new Producto { CategoriaId = catRedes.Id, CodigoSKU = "SKU-NET-005", Nombre = "Cisco Catalyst 9300-48P", Descripcion = "Switch core 48 puertos PoE+", CostoUnitario = 4200.00m, PrecioUnitario = 5600.00m, StockMinimo = 1 },
                    new Producto { CategoriaId = catAccesorios.Id, CodigoSKU = "SKU-ACC-001", Nombre = "Monitor Dell P2419H", CostoUnitario = 150.00m, PrecioUnitario = 250.00m, StockMinimo = 10 },
                    new Producto { CategoriaId = catAccesorios.Id, CodigoSKU = "SKU-ACC-002", Nombre = "Teclado Logitech MX Keys", CostoUnitario = 80.00m, PrecioUnitario = 130.00m, StockMinimo = 10 },
                    new Producto { CategoriaId = catServidores.Id, CodigoSKU = "SKU-SRV-01", Nombre = "Dell PowerEdge R740", Descripcion = "Servidor rack 2U, 2x Xeon Silver", CostoUnitario = 3500.00m, PrecioUnitario = 5000.00m, StockMinimo = 1 },
                    new Producto { CategoriaId = catServidores.Id, CodigoSKU = "SKU-SRV-02", Nombre = "Synology DiskStation DS920+", Descripcion = "NAS de 4 bahías", CostoUnitario = 450.00m, PrecioUnitario = 700.00m, StockMinimo = 3 }
                };
                await context.Productos.AddRangeAsync(productos);
                await context.SaveChangesAsync();

                var random = new Random(42);
                foreach (var producto in productos)
                {
                    var stock = random.Next(10, 51);
                    var inventario = new Inventario
                    {
                        ProductoId = producto.Id,
                        CantidadStock = stock,
                        CantidadReservada = 0,
                        UbicacionAlmacen = "Almacen Principal"
                    };
                    await context.Inventarios.AddAsync(inventario);
                }
                await context.SaveChangesAsync();
            }
        }

        if (!await context.Clientes.IgnoreQueryFilters().AnyAsync())
        {
            var clientes = new List<Cliente>
            {
                new Cliente { NumeroDocumento = "130000001", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Empresa Alpha SRL", RazonSocial = "Empresa Alpha SRL", Email = "contacto@alpha.com.do", Telefono = "809-555-0001", Direccion = "Av. Winston Churchill", LimiteCredito = 500000.00m },
                new Cliente { NumeroDocumento = "130000018", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Tech Solutions Beta", RazonSocial = "Tech Solutions Beta EIRL", Email = "info@beta.com.do", Telefono = "809-555-0002", Direccion = "Av. 27 de Febrero", LimiteCredito = 200000.00m },
                new Cliente { NumeroDocumento = "00100000009", TipoDocumento = TipoDocumento.Cedula, NombreCompleto = "Juan Perez", Email = "juan.perez@gmail.com", Telefono = "809-555-0003", Direccion = "Ensanche Piantini", LimiteCredito = 50000.00m },
                new Cliente { NumeroDocumento = "00100000017", TipoDocumento = TipoDocumento.Cedula, NombreCompleto = "Maria Rodriguez", Email = "maria.rodriguez@hotmail.com", Telefono = "809-555-0004", Direccion = "Naco", LimiteCredito = 30000.00m }
            };
            await context.Clientes.AddRangeAsync(clientes);
            await context.SaveChangesAsync();
        }
    }
}
