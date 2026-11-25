using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

public interface IExportadorFactura
{
    /// <summary>PDF tamaño carta de una prefactura, factura electrónica o nota de crédito.</summary>
    byte[] ExportarPdf(DocumentoFiscalDto documento);

    /// <summary>PDF tamaño carta del recibo de ingreso de un cobro.</summary>
    byte[] ExportarReciboPdf(ReciboDto recibo);
}
