namespace NovaTech.Web.Navegacion;

public sealed record ModuloProximamente(
    string Slug,
    string Titulo,
    string Seccion,
    string Descripcion,
    string Icono,
    string Entrega,
    bool SoloAdministrador = false);

public sealed record SeccionMenu(
    string Titulo,
    string IdColapso,
    string Icono,
    IReadOnlyList<ModuloProximamente> Modulos);

public static class ModulosProximamente
{
    private const string Parte2 = "Parte 2";

    public static readonly ModuloProximamente HistorialCreditos = new(
        "historial-creditos", "Historial de Créditos", "Clientes",
        "Consulta del uso del límite de crédito y los saldos de cada cliente a partir de sus ventas a crédito.",
        "bi-clock-history", Parte2);

    public static readonly ModuloProximamente ControlExistencias = new(
        "control-existencias", "Control de Existencias", "Inventario",
        "Stock actual frente a stock reservado por producto y ubicación de almacén.",
        "bi-boxes", Parte2);

    public static readonly ModuloProximamente AlertasStock = new(
        "alertas-stock", "Alertas de Stock Mínimo", "Inventario",
        "Seguimiento de los productos por debajo de su stock mínimo, con aviso al reponer.",
        "bi-exclamation-triangle", Parte2);

    public static readonly ModuloProximamente MovimientosBodega = new(
        "movimientos-bodega", "Movimientos de Bodega", "Inventario",
        "Registro de entradas, salidas y ajustes de inventario con trazabilidad por usuario.",
        "bi-arrow-left-right", Parte2);

    public static readonly ModuloProximamente OrdenesVenta = new(
        "ordenes-venta", "Registro de Órdenes de Venta", "Ventas",
        "Captura de ventas con actualización atómica del inventario.",
        "bi-cart-plus", Parte2);

    public static readonly ModuloProximamente ConsultaTransacciones = new(
        "consulta-transacciones", "Consulta de Transacciones", "Ventas",
        "Búsqueda de ventas por cliente, vendedor, fecha y estado.",
        "bi-search", Parte2);

    public static readonly ModuloProximamente EmisionFacturas = new(
        "emision-facturas", "Emisión de Facturas y NCF", "Facturación",
        "Generación de facturas con Número de Comprobante Fiscal a partir de ventas confirmadas.",
        "bi-receipt", Parte2);

    public static readonly ModuloProximamente CuentasPorCobrar = new(
        "cuentas-por-cobrar", "Cuentas por Cobrar", "Facturación",
        "Saldos pendientes por cliente y control de vencimientos.",
        "bi-cash-coin", Parte2);

    public static readonly ModuloProximamente ReporteCatalogo = new(
        "reporte-catalogo", "Reporte de Catálogo y Precios", "Reportes",
        "Listado exportable del catálogo con precios, costos y márgenes.",
        "bi-file-earmark-bar-graph", Parte2);

    public static readonly ModuloProximamente ReporteClientes = new(
        "reporte-clientes", "Reporte de Clientes y Límites de Crédito", "Reportes",
        "Clientes activos con su límite de crédito y uso actual.",
        "bi-person-lines-fill", Parte2);

    public static readonly ModuloProximamente ReporteInventario = new(
        "reporte-inventario", "Reporte de Inventario Valorizado", "Reportes",
        "Valor del inventario a costo y a precio de venta por categoría.",
        "bi-graph-up", Parte2);

    public static readonly ModuloProximamente RolesPermisos = new(
        "roles-permisos", "Roles y Permisos", "Administración",
        "Gestión de roles y permisos por módulo con ASP.NET Core Identity.",
        "bi-shield-lock", Parte2, SoloAdministrador: true);

    public static readonly ModuloProximamente ParametrosSistema = new(
        "parametros-sistema", "Parámetros del Sistema", "Administración",
        "Configuración general: impuestos, secuencias de NCF y datos de la empresa.",
        "bi-sliders", Parte2, SoloAdministrador: true);

    public static IReadOnlyList<ModuloProximamente> Todos { get; } =
    [
        HistorialCreditos, ControlExistencias, AlertasStock, MovimientosBodega, OrdenesVenta, ConsultaTransacciones,
        EmisionFacturas, CuentasPorCobrar, ReporteCatalogo, ReporteClientes, ReporteInventario, RolesPermisos, ParametrosSistema
    ];

    public static ModuloProximamente? Buscar(string? slug) =>
        Todos.FirstOrDefault(m => string.Equals(m.Slug, slug, StringComparison.OrdinalIgnoreCase));
}
