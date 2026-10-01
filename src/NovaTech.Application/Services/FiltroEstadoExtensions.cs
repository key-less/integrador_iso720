using NovaTech.Application.DTOs;
using NovaTech.Domain.Entities;

namespace NovaTech.Application.Services;

public static class FiltroEstadoExtensions
{
    public static IQueryable<T> FiltrarPorEstado<T>(this IQueryable<T> query, FiltroEstado estado) where T : BaseEntity => estado switch
    {
        FiltroEstado.Activos => query.Where(e => e.IsActive),
        FiltroEstado.Inactivos => query.Where(e => !e.IsActive),
        _ => query
    };
}
