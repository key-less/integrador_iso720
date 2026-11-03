using System.ComponentModel.DataAnnotations;

namespace NovaTech.Domain.Enums;

public enum EstadoCuenta
{
    [Display(Name = "Al día")]
    AlDia,
    Vencida,
    Saldada,
    [Display(Name = "En litigio")]
    EnLitigio
}
