namespace NovaTech.Application.Validation;

public static class MensajesNegocio
{
    public const string DocumentoDuplicado = "El número de documento ya se encuentra registrado";
    public const string LimiteCreditoNegativo = "El límite de crédito debe ser ≥ 0";
    public const string PrecioMenorQueCosto = "El precio de venta no puede ser inferior al costo unitario";
    public const string CategoriaConProductos = "No se puede desactivar una categoría con productos asignados";
    public const string ProductoConVentasPendientes = "No se puede desactivar un producto con ventas pendientes";
    public const string UltimoAdministradorDesactivacion = "No se puede desactivar al último administrador activo";
    public const string ConflictoConcurrencia = "Otro usuario modificó este registro mientras lo editabas. Se cargaron los datos actuales; vuelve a aplicar tus cambios.";
    public const string VersionRegistroRequerida = "No se pudo verificar la versión del registro. Recarga la página y vuelve a intentarlo.";
    public const string UltimoAdministradorCambioRol = "No se puede quitar el rol de administrador al último administrador activo";
}
