using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Ecf;
using NovaTech.Application.Options;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public sealed class ParametrosSistemaService(
    ApplicationDbContext context,
    IOptions<FacturacionOptions> facturacion,
    IOptions<EcfOptions> ecf,
    IEmisorEcf emisor)
{
    public async Task<ParametrosSistemaDto> ConsultarAsync(CancellationToken cancellationToken)
    {
        var claves = Enum.GetValues<TipoEcf>().Select(FormatoEcf.ClaveSecuencia).ToArray();
        var secuencias = await context.Secuencias.AsNoTracking()
            .Where(s => claves.Contains(s.Clave))
            .OrderBy(s => s.Clave)
            .Select(s => new SecuenciaFiscalDto(s.Clave, s.Siguiente, s.Hasta, s.FechaVencimiento))
            .ToListAsync(cancellationToken);

        var empresa = ecf.Value.Emisor;
        return new ParametrosSistemaDto(empresa.RazonSocial, empresa.Rnc, empresa.Direccion,
            facturacion.Value.TasaItbis, facturacion.Value.DiasCreditoPorDefecto, ecf.Value.UmbralResumenConsumo,
            emisor is EmisorEcfSimulado, secuencias);
    }
}
