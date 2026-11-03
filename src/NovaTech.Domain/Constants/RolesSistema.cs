namespace NovaTech.Domain.Constants;

public static class RolesSistema
{
    public const string Administrador = "Administrador";
    public const string Supervisor = "Supervisor";
    public const string Vendedor = "Vendedor";
    public const string Almacen = "Almacen";
    public const string Facturacion = "Facturacion";

    /// <summary>Roles exigidos por la Parte 2 del proyecto.</summary>
    public static readonly IReadOnlyList<string> Principales = [Administrador, Supervisor, Vendedor];
}
