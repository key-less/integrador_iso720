namespace NovaTech.Domain.Constants;

/// <summary>
/// Matriz rol → permisos (RBAC). Es la única fuente de verdad: las políticas de ASP.NET Core, el menú
/// y la pantalla de Roles y Permisos la consultan. Un rol desconocido no tiene ningún permiso.
/// </summary>
public static class MatrizPermisos
{
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> PorRol =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [RolesSistema.Administrador] = new HashSet<string>(Permisos.Todos),

            [RolesSistema.Supervisor] = new HashSet<string>
            {
                Permisos.ClientesVer, Permisos.ClientesCrear, Permisos.ClientesEditar,
                Permisos.ProductosVer, Permisos.ProductosCrear, Permisos.ProductosEditar,
                Permisos.CategoriasVer, Permisos.CategoriasGestionar,
                Permisos.InventarioVer, Permisos.InventarioGestionar,
                Permisos.VentasCrear, Permisos.VentasVerPropias, Permisos.VentasVerTodas, Permisos.VentasAutorizar,
                Permisos.FacturacionVer, Permisos.FacturacionCobrar, Permisos.FacturacionEmitir, Permisos.FacturacionNotaCredito,
                Permisos.CajaCuadrar, Permisos.CajaAprobarCuadre,
                Permisos.ReporteVentas, Permisos.ReporteInventario, Permisos.ReporteProductosVendidos,
                Permisos.ReporteCuentasPorCobrar, Permisos.ReportesExportar, Permisos.ReporteFiscal
            },

            // El vendedor solicita ventas, pero no las autoriza ni ve cantidades en existencia: solo si un producto
            // está disponible o agotado. Su venta queda pendiente hasta que un Supervisor o un Administrador la autoriza.
            // Cobra al cliente, así que cuadra su caja; el cuadre lo aprueba un Supervisor o un Administrador.
            [RolesSistema.Vendedor] = new HashSet<string>
            {
                Permisos.ClientesVer, Permisos.ClientesCrear,
                Permisos.ProductosVer, Permisos.CategoriasVer,
                Permisos.VentasCrear, Permisos.VentasVerPropias,
                Permisos.FacturacionVer, Permisos.CajaCuadrar,
                Permisos.ReporteVentas, Permisos.ReporteProductosVendidos,
                Permisos.ReportesExportar
            },

            // Roles heredados de la Parte 1: se conservan con alcance mínimo.
            [RolesSistema.Almacen] = new HashSet<string>
            {
                Permisos.ProductosVer, Permisos.CategoriasVer, Permisos.InventarioVer, Permisos.InventarioGestionar,
                Permisos.ReporteInventario
            },

            [RolesSistema.Facturacion] = new HashSet<string>
            {
                Permisos.ClientesVer, Permisos.FacturacionVer, Permisos.FacturacionCobrar, Permisos.CajaCuadrar,
                Permisos.ReporteCuentasPorCobrar, Permisos.ReportesExportar, Permisos.VentasVerTodas,
                Permisos.ReporteFiscal
            }
        };

    public static IReadOnlyCollection<string> RolesConocidos => PorRol.Keys.ToList();

    public static IReadOnlySet<string> PermisosDe(string? rol) =>
        rol is not null && PorRol.TryGetValue(rol, out var permisos) ? permisos : new HashSet<string>();

    public static bool Tiene(string? rol, string permiso) => PermisosDe(rol).Contains(permiso);

    public static bool Tiene(IEnumerable<string> roles, string permiso) => roles.Any(r => Tiene(r, permiso));
}
