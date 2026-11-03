using System.ComponentModel.DataAnnotations;

namespace NovaTech.Domain.Enums;

public enum MetodoPago
{
    Efectivo,
    Tarjeta,
    Transferencia,
    [Display(Name = "Crédito")]
    Credito
}
