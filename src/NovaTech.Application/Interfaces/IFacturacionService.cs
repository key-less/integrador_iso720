using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IFacturacionService
{
    Task<ResultadoPaginado<FacturaListItemDto>> ListarFacturasAsync(FacturaFiltroViewModel filtro);
    Task<FacturaDetalleDto?> ObtenerFacturaAsync(int id);
    Task<ArchivoXml?> ObtenerXmlAsync(int id);
    Task<ResultadoPaginado<CuentaPorCobrarListItemDto>> ListarCuentasPorCobrarAsync(CuentaPorCobrarFiltroViewModel filtro);
    Task<ResultadoPago> RegistrarPagoAsync(PagoCuentaViewModel pago);
    Task<ReciboDto?> ObtenerReciboAsync(int pagoId);
    Task<IndicadoresFacturacionDto> ObtenerIndicadoresAsync();
}
