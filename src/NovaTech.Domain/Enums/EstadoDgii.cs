using System.ComponentModel.DataAnnotations;

namespace NovaTech.Domain.Enums;

/// <summary>Estado de un e-CF ante la DGII.</summary>
public enum EstadoDgii
{
    [Display(Name = "Pendiente de envío")]
    PendienteEnvio,
    [Display(Name = "En proceso")]
    EnProceso,
    Aceptado,
    [Display(Name = "Aceptado condicional")]
    AceptadoCondicional,
    Rechazado
}
