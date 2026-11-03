using Microsoft.EntityFrameworkCore.Metadata;

namespace NovaTech.Tests.Helpers;

/// <summary>
/// Unico punto de divergencia entre EF Core 8 (net8.0) y EF Core 10 (net10.0) en las pruebas.
/// EF Core 10 introdujo filtros de consulta multiples (GetDeclaredQueryFilters); EF Core 8
/// solo admite uno por entidad (GetQueryFilter). El proyecto declara un solo filtro por
/// entidad, asi que ambas APIs son equivalentes para lo que se verifica aqui.
/// </summary>
internal static class QueryFilterCompat
{
    /// <summary>Cantidad de filtros globales declarados en la entidad.</summary>
    public static int ContarFiltrosGlobales(this IEntityType entityType)
    {
#if NET10_0_OR_GREATER
        return entityType.GetDeclaredQueryFilters().Count();
#else
        return entityType.GetQueryFilter() is null ? 0 : 1;
#endif
    }
}
