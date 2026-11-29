using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface INotaCreditoService
{
    /// <summary>Líneas de la factura que todavía admiten devolución.</summary>
    Task<FormularioNotaCreditoDto?> ObtenerFormularioAsync(int facturaId);

    Task<ResultadoNota> EmitirAsync(NotaCreditoViewModel model);
    Task<ResultadoNota> ReemitirAsync(int notaId);
    Task<ResultadoPaginado<NotaCreditoListItemDto>> ListarAsync(int pagina);
    Task<NotaCreditoDetalleDto?> ObtenerAsync(int id);
    Task<string?> ObtenerXmlAsync(int id);
}
