using System.ComponentModel.DataAnnotations;

namespace NovaTech.Domain.Enums;

/// <summary>Tipos de comprobante fiscal electrónico (e-CF) de la DGII que emite NovaTech. El valor numérico es el código oficial.</summary>
public enum TipoEcf
{
    [Display(Name = "Factura de Crédito Fiscal Electrónica")]
    CreditoFiscal = 31,
    [Display(Name = "Factura de Consumo Electrónica")]
    Consumo = 32,
    [Display(Name = "Nota de Crédito Electrónica")]
    NotaCredito = 34
}
