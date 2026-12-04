using System.ComponentModel.DataAnnotations;

namespace NovaTech.Domain.Enums;

public enum EstadoVenta
{
    /// <summary>Prefactura: espera autorización. No descuenta inventario ni tiene valor fiscal.</summary>
    [Display(Name = "Pendiente de autorización")]
    Pendiente,
    Facturada,
    Anulada,
    /// <summary>Quien autoriza la rechazó con un motivo. No descontó inventario y ya no se puede emitir.</summary>
    Rechazada
}
