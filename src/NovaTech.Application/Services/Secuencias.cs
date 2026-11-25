using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NovaTech.Application.Ecf;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

/// <summary>
/// Numeración consecutiva sin duplicados. Tomar un número es un solo UPDATE condicionado: la base de datos
/// bloquea la fila hasta que termina la transacción, así que dos emisiones simultáneas nunca reciben el mismo
/// número, y si la transacción se revierte el número no se consume.
/// </summary>
internal static class Secuencias
{
    public sealed record NumeroFiscal(string ENcf, DateTime Vencimiento);

    /// <summary>Siguiente número de la clave, o <c>null</c> si el rango está agotado o vencido.</summary>
    public static async Task<long?> TomarAsync(ApplicationDbContext context, string clave)
    {
        var hoy = HoraDominicana.Hoy();
        var filas = await context.Secuencias
            .Where(s => s.Clave == clave
                        && (s.Hasta == null || s.Siguiente <= s.Hasta)
                        && (s.FechaVencimiento == null || s.FechaVencimiento >= hoy))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Siguiente, x => x.Siguiente + 1));

        if (filas == 0) return null;

        return await context.Secuencias.AsNoTracking().Where(s => s.Clave == clave).Select(s => s.Siguiente - 1).SingleAsync();
    }

    /// <summary>Número interno legible, por ejemplo <c>F-2026-000042</c>.</summary>
    public static async Task<string> TomarInternoAsync(ApplicationDbContext context, string clave, DateTime ahoraUtc)
    {
        var numero = await TomarAsync(context, clave)
            ?? throw new InvalidOperationException($"Falta la secuencia interna '{clave}'. Aplique las migraciones de la base de datos.");

        var anio = HoraDominicana.DesdeUtc(ahoraUtc).Year.ToString(CultureInfo.InvariantCulture);
        return $"{clave}-{anio}-{numero.ToString("D6", CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Número de recibo de ingreso, por ejemplo <c>REC-00000001</c>. A diferencia de facturas y ventas no lleva año:
    /// los recibos de caja se numeran de forma continua y ocho dígitos alcanzan para la vida del sistema.
    /// Se toma dentro de la transacción del cobro, así que un cobro revertido no deja huecos.
    /// </summary>
    public static async Task<string> TomarReciboAsync(ApplicationDbContext context)
    {
        var numero = await TomarAsync(context, Secuencia.Recibo)
            ?? throw new InvalidOperationException($"Falta la secuencia interna '{Secuencia.Recibo}'. Aplique las migraciones de la base de datos.");

        return FormatoRecibo(numero);
    }

    public static string FormatoRecibo(long numero) => $"{Secuencia.Recibo}-{numero.ToString("D8", CultureInfo.InvariantCulture)}";

    public static async Task<NumeroFiscal?> TomarENcfAsync(ApplicationDbContext context, TipoEcf tipo)
    {
        var clave = FormatoEcf.ClaveSecuencia(tipo);
        if (await TomarAsync(context, clave) is not { } numero) return null;

        var vencimiento = await context.Secuencias.AsNoTracking().Where(s => s.Clave == clave).Select(s => s.FechaVencimiento).SingleAsync();
        return new NumeroFiscal(FormatoEcf.ENcf(tipo, numero), vencimiento ?? DateTime.MaxValue.Date);
    }

    public static string MensajeAgotada(TipoEcf tipo) =>
        $"La secuencia de e-NCF {FormatoEcf.ClaveSecuencia(tipo)} está agotada o vencida. Solicite un nuevo rango a la DGII antes de seguir emitiendo.";
}
