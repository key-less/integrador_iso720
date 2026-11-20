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

        await SembrarCatalogoAsync(context);

        if (!await context.Clientes.IgnoreQueryFilters().AnyAsync())
        {
            var clientes = new List<Cliente>
            {
                new Cliente { NumeroDocumento = "130000001", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Empresa Alpha SRL", RazonSocial = "Empresa Alpha SRL", Email = "contacto@alpha.com.do", Telefono = "809-555-0001", Direccion = "Av. Winston Churchill 1099, Torre Citi, piso 8, Piantini, Santo Domingo", LimiteCredito = 500000.00m },
                new Cliente { NumeroDocumento = "130000018", TipoDocumento = TipoDocumento.RNC, NombreCompleto = "Tech Solutions Beta", RazonSocial = "Tech Solutions Beta EIRL", Email = "info@beta.com.do", Telefono = "809-555-0002", Direccion = "Av. 27 de Febrero 329, Evaristo Morales, Santo Domingo", LimiteCredito = 200000.00m },
                new Cliente { NumeroDocumento = "00100000009", TipoDocumento = TipoDocumento.Cedula, NombreCompleto = "Juan Pérez", Email = "juan.perez@gmail.com", Telefono = "809-555-0003", Direccion = "Calle Max Henríquez Ureña 42, Ensanche Piantini, Santo Domingo", LimiteCredito = 50000.00m },
                new Cliente { NumeroDocumento = "00100000017", TipoDocumento = TipoDocumento.Cedula, NombreCompleto = "María Rodríguez", Email = "maria.rodriguez@hotmail.com", Telefono = "809-555-0004", Direccion = "Calle Fantino Falco 15, Ensanche Naco, Santo Domingo", LimiteCredito = 30000.00m }
            };
            await context.Clientes.AddRangeAsync(clientes);
            await context.SaveChangesAsync();
        }
    }

    private const string Computo = "Equipos de Cómputo";
    private const string Redes = "Redes y Telecomunicaciones";
    private const string Accesorios = "Accesorios y Periféricos";
    private const string Servidores = "Servidores y Almacenamiento";
    private const string Celulares = "Celulares y Tablets";
    private const string AudioVideo = "Audio y Video";

    private static readonly (string Nombre, string Descripcion)[] CategoriasSemilla =
    [
        (Computo, "Laptops, computadoras de escritorio y todo en uno"),
        (Redes, "Routers, switches, puntos de acceso y adaptadores"),
        (Accesorios, "Monitores, teclados, mouse, impresoras y UPS"),
        (Servidores, "Servidores, NAS y unidades de almacenamiento"),
        (Celulares, "Teléfonos inteligentes y tabletas"),
        (AudioVideo, "Televisores, audífonos, bocinas y barras de sonido")
    ];

    /// <summary>
    /// Catálogo de una tienda de electrónicos, con costo y precio en pesos dominicanos (RD$) antes de ITBIS.
    /// En Redes, SKU-NET-001, -003 y -004 quedan entre RD$ 500 y RD$ 3,000 y el resto fuera: es el caso de prueba TC-08.
    /// </summary>
    private static readonly (string Categoria, string Sku, string Nombre, string Descripcion, decimal Costo, decimal Precio, int Minimo, int Existencia)[] ProductosSemilla =
    [
        (Computo, "SKU-PC-001", "Laptop Dell Latitude 5440", "14 pulgadas, Intel Core i5-1335U, 16 GB RAM, SSD 512 GB, Windows 11 Pro", 46_500m, 58_900m, 5, 18),
        (Computo, "SKU-PC-002", "Desktop HP ProDesk 400 G9 SFF", "Intel Core i5-12500, 8 GB RAM, SSD 256 GB, Windows 11 Pro", 31_000m, 39_500m, 5, 14),
        (Computo, "SKU-PC-003", "Laptop Lenovo IdeaPad Slim 3", "15.6 pulgadas, AMD Ryzen 5 7520U, 8 GB RAM, SSD 512 GB", 24_800m, 31_900m, 5, 22),
        (Computo, "SKU-PC-004", "Apple MacBook Air 13 M2", "Chip M2, 8 GB RAM, SSD 256 GB, color medianoche", 52_000m, 64_900m, 3, 9),
        (Redes, "SKU-NET-001", "Router TP-Link Archer C6 AC1200", "Router WiFi de doble banda con 4 puertos Gigabit", 1_950m, 2_650m, 5, 30),
        (Redes, "SKU-NET-002", "Access Point Ubiquiti UniFi U6 Lite", "Punto de acceso WiFi 6 de doble banda, PoE", 6_200m, 7_950m, 6, 24),
        (Redes, "SKU-NET-003", "Switch TP-Link LS1005G", "Switch de escritorio de 5 puertos Gigabit", 690m, 995m, 8, 40),
        (Redes, "SKU-NET-004", "Adaptador USB WiFi TP-Link Archer T3U", "Adaptador inalámbrico AC1300 USB 3.0", 990m, 1_450m, 8, 35),
        (Redes, "SKU-NET-005", "Switch TP-Link TL-SG1024D", "Switch de 24 puertos Gigabit para rack", 4_900m, 6_750m, 2, 12),
        (Redes, "SKU-NET-006", "Router MikroTik hEX S RB760iGS", "Router de 5 puertos Gigabit con SFP y PoE de salida", 4_300m, 5_600m, 3, 15),
        (Accesorios, "SKU-ACC-001", "Monitor Dell P2422H 24 pulgadas", "Monitor IPS Full HD con altura ajustable", 8_900m, 11_500m, 10, 26),
        (Accesorios, "SKU-ACC-002", "Teclado Logitech MX Keys S", "Teclado inalámbrico retroiluminado, distribución en español", 5_400m, 6_950m, 10, 28),
        (Accesorios, "SKU-ACC-003", "Mouse inalámbrico Logitech M185", "Mouse óptico con receptor USB", 520m, 795m, 15, 60),
        (Accesorios, "SKU-ACC-004", "Memoria USB Kingston DataTraveler 64 GB", "USB 3.2, modelo Exodia", 310m, 495m, 20, 80),
        (Accesorios, "SKU-ACC-005", "UPS Forza NT-1011 1000 VA", "UPS interactivo de 500 W con 6 tomas", 3_150m, 4_250m, 6, 20),
        (Accesorios, "SKU-ACC-006", "Impresora Epson EcoTank L3250", "Multifuncional de tinta continua con WiFi", 10_400m, 13_200m, 4, 12),
        (Servidores, "SKU-SRV-01", "Servidor Dell PowerEdge T150", "Torre, Intel Xeon E-2314, 16 GB RAM, 2 TB SATA", 78_000m, 96_500m, 1, 6),
        (Servidores, "SKU-SRV-02", "NAS Synology DiskStation DS923+", "NAS de 4 bahías, sin discos", 33_500m, 41_900m, 3, 8),
        (Servidores, "SKU-SRV-03", "SSD Samsung 870 EVO 1 TB", "Unidad de estado sólido SATA de 2.5 pulgadas", 4_650m, 5_990m, 8, 32),
        (Celulares, "SKU-CEL-001", "Samsung Galaxy A55 5G", "256 GB, 8 GB RAM, desbloqueado", 19_800m, 24_900m, 6, 20),
        (Celulares, "SKU-CEL-002", "Apple iPhone 15", "128 GB, desbloqueado", 44_500m, 52_900m, 4, 12),
        (Celulares, "SKU-CEL-003", "Xiaomi Redmi Note 13", "256 GB, 8 GB RAM, doble SIM", 9_900m, 12_900m, 8, 26),
        (Celulares, "SKU-CEL-004", "Tablet Samsung Galaxy Tab A9+", "11 pulgadas, 64 GB, WiFi", 9_400m, 11_900m, 5, 16),
        (AudioVideo, "SKU-AV-001", "Smart TV Samsung 55 pulgadas Crystal UHD", "Televisor 4K serie DU7000", 24_500m, 30_900m, 4, 10),
        (AudioVideo, "SKU-AV-002", "Audífonos Sony WH-CH520", "Audífonos Bluetooth de diadema, 50 horas de batería", 2_650m, 3_490m, 10, 34),
        (AudioVideo, "SKU-AV-003", "Bocina JBL Flip 6", "Bocina Bluetooth resistente al agua", 5_600m, 7_290m, 8, 22),
        (AudioVideo, "SKU-AV-004", "Barra de sonido LG S40T", "2.1 canales, 300 W, subwoofer inalámbrico", 7_900m, 9_990m, 4, 11)
    ];

    /// <summary>
    /// Idempotente por nombre de categoría y por SKU: agrega lo que falte y nunca modifica lo que ya existe,
    /// así un precio corregido por un usuario no se pisa en el siguiente arranque.
    /// </summary>
    private static async Task SembrarCatalogoAsync(ApplicationDbContext context)
    {
        var categorias = await context.Categorias.IgnoreQueryFilters().ToDictionaryAsync(c => c.Nombre);
        foreach (var (nombre, descripcion) in CategoriasSemilla.Where(c => !categorias.ContainsKey(c.Nombre)))
        {
            categorias[nombre] = new Categoria { Nombre = nombre, Descripcion = descripcion };
            context.Categorias.Add(categorias[nombre]);
        }

        var skus = await context.Productos.IgnoreQueryFilters().Select(p => p.CodigoSKU).ToListAsync();
        foreach (var p in ProductosSemilla.Where(p => !skus.Contains(p.Sku)))
        {
            context.Productos.Add(new Producto
            {
                Categoria = categorias[p.Categoria],
                CodigoSKU = p.Sku,
                Nombre = p.Nombre,
                Descripcion = p.Descripcion,
                CostoUnitario = p.Costo,
                PrecioUnitario = p.Precio,
                StockMinimo = p.Minimo,
                Inventario = new Inventario { CantidadStock = p.Existencia, UbicacionAlmacen = "Almacén Principal" }
            });
        }

        await context.SaveChangesAsync();
    }
}
