namespace NovaTech.Application.Options;

public class FacturacionOptions
{
    public const string Seccion = "Facturacion";

    /// <summary>ITBIS vigente en República Dominicana (18 %). Configurable para no recompilar ante un cambio de ley.</summary>
    public decimal TasaItbis { get; set; } = 0.18m;

    public int DiasCreditoPorDefecto { get; set; } = 30;
}
