namespace NovaTech.Application.DTOs;

/// <summary>Filtro del catálogo por existencia, con el mismo criterio que la insignia de estado de la SPA.</summary>
public enum FiltroExistencia
{
    /// <summary>Sin filtro.</summary>
    Todas,
    /// <summary>Existencia mayor que cero.</summary>
    ConStock,
    /// <summary>Existencia cero (o sin registro de inventario).</summary>
    Agotados,
    /// <summary>Con existencia, pero igual o por debajo del stock mínimo.</summary>
    BajoMinimo
}
