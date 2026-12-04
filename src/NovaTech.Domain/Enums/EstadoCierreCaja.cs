using System.ComponentModel.DataAnnotations;

namespace NovaTech.Domain.Enums;

public enum EstadoCierreCaja
{
    [Display(Name = "Pendiente de aprobación")]
    Pendiente,
    Aprobado,
    /// <summary>Quien revisa lo devolvió con un motivo; el cajero lo corrige y envía otro.</summary>
    Rechazado
}
