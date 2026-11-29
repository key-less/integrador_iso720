namespace NovaTech.Application.DTOs;

public sealed record ParametrosSistemaDto(
    string RazonSocial,
    string Rnc,
    string Direccion,
    decimal TasaItbis,
    int DiasCreditoPorDefecto,
    decimal UmbralResumenConsumo,
    bool EsSimulacion,
    IReadOnlyList<SecuenciaFiscalDto> Secuencias);

public sealed record SecuenciaFiscalDto(string Clave, long Siguiente, long? Hasta, DateTime? Vencimiento);
