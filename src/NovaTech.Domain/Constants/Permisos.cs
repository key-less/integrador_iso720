namespace NovaTech.Domain.Constants;

/// <summary>
/// Catálogo de permisos del sistema. Cada permiso es también el nombre de una política de autorización,
/// así que un controlador se protege con <c>[Authorize(Policy = Permisos.ClientesEditar)]</c>.
/// </summary>
public static class Permisos
{
    public const string ClientesVer = "Clientes.Ver";
    public const string ClientesCrear = "Clientes.Crear";
    public const string ClientesEditar = "Clientes.Editar";
    public const string ClientesDesactivar = "Clientes.Desactivar";

    public const string ProductosVer = "Productos.Ver";
    public const string ProductosCrear = "Productos.Crear";
    public const string ProductosEditar = "Productos.Editar";
    public const string ProductosDesactivar = "Productos.Desactivar";

    public const string CategoriasVer = "Categorias.Ver";
    public const string CategoriasGestionar = "Categorias.Gestionar";

    public const string InventarioVer = "Inventario.Ver";
    public const string InventarioGestionar = "Inventario.Gestionar";

    public const string VentasCrear = "Ventas.Crear";
    public const string VentasVerPropias = "Ventas.VerPropias";
    public const string VentasVerTodas = "Ventas.VerTodas";
    /// <summary>
    /// Autorizar o rechazar una venta pendiente. Autorizarla descuenta el inventario y emite la factura electrónica.
    /// Nadie autoriza su propia venta: lo exige el servicio, no solo la pantalla.
    /// </summary>
    public const string VentasAutorizar = "Ventas.Autorizar";

    public const string FacturacionVer = "Facturacion.Ver";
    public const string FacturacionCobrar = "Facturacion.Cobrar";
    /// <summary>Convertir una prefactura en factura electrónica, reenviarla a la DGII y descargar su XML.</summary>
    public const string FacturacionEmitir = "Facturacion.Emitir";
    /// <summary>Corregir o anular una factura emitida con una nota de crédito, y reemitir un comprobante rechazado.</summary>
    public const string FacturacionNotaCredito = "Facturacion.NotaCredito";

    /// <summary>Ver el cuadre de su propia caja del día y enviarlo para aprobación.</summary>
    public const string CajaCuadrar = "Caja.Cuadrar";
    /// <summary>Aprobar o rechazar el cuadre de caja de otra persona. Nadie aprueba su propio cuadre.</summary>
    public const string CajaAprobarCuadre = "Caja.AprobarCuadre";

    public const string ReporteVentas = "Reportes.Ventas";
    public const string ReporteInventario = "Reportes.Inventario";
    public const string ReporteProductosVendidos = "Reportes.ProductosVendidos";
    public const string ReporteCuentasPorCobrar = "Reportes.CuentasPorCobrar";
    public const string ReportesExportar = "Reportes.Exportar";
    /// <summary>Reportes fiscales para la DGII (Formato 607 de ventas). Los ve quien declara impuestos, no la fuerza de ventas.</summary>
    public const string ReporteFiscal = "Reportes.Fiscal";

    public const string UsuariosGestionar = "Usuarios.Gestionar";
    public const string RolesVer = "Roles.Ver";

    public static readonly IReadOnlyList<string> Todos =
    [
        ClientesVer, ClientesCrear, ClientesEditar, ClientesDesactivar,
        ProductosVer, ProductosCrear, ProductosEditar, ProductosDesactivar,
        CategoriasVer, CategoriasGestionar,
        InventarioVer, InventarioGestionar,
        VentasCrear, VentasVerPropias, VentasVerTodas, VentasAutorizar,
        FacturacionVer, FacturacionCobrar, FacturacionEmitir, FacturacionNotaCredito,
        CajaCuadrar, CajaAprobarCuadre,
        ReporteVentas, ReporteInventario, ReporteProductosVendidos, ReporteCuentasPorCobrar, ReportesExportar, ReporteFiscal,
        UsuariosGestionar, RolesVer
    ];
}
