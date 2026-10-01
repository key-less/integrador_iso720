using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

internal static class ConcurrenciaOptimista
{
    public static async Task<bool> GuardarSiVersionCoincideAsync<TEntidad>(
        this ApplicationDbContext context,
        TEntidad entidad,
        Expression<Func<TEntidad, byte[]>> rowVersion,
        byte[] versionEsperada) where TEntidad : class
    {
        context.Entry(entidad).Property(rowVersion).OriginalValue = versionEsperada;

        try
        {
            await context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
