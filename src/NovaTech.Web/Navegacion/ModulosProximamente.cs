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
    private const string Parte2 = "Parte 3";

    public static readonly ModuloProximamente HistorialCreditos = new(
        "historial-creditos", "Historial de Créditos", "Clientes",
        "Consulta del uso del límite de crédito y los saldos de cada cliente a partir de sus ventas a crédito.",
        "bi-clock-history", Parte2);

    public static readonly ModuloProximamente MovimientosBodega = new(
        "movimientos-bodega", "Movimientos de Bodega", "Inventario",
        "Registro de entradas, salidas y ajustes de inventario con trazabilidad por usuario.",
        "bi-arrow-left-right", Parte2);

    public static readonly ModuloProximamente ParametrosSistema = new(
        "parametros-sistema", "Parámetros del Sistema", "Administración",
        "Configuración general: impuestos, secuencias de NCF y datos de la empresa.",
        "bi-sliders", Parte2, SoloAdministrador: true);

    public static IReadOnlyList<ModuloProximamente> Todos { get; } =
    [
        HistorialCreditos, MovimientosBodega, ParametrosSistema
    ];

    public static ModuloProximamente? Buscar(string? slug) =>
        Todos.FirstOrDefault(m => string.Equals(m.Slug, slug, StringComparison.OrdinalIgnoreCase));
}
