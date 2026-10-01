using System.ComponentModel.DataAnnotations;
using NovaTech.Application.DTOs;
using NovaTech.Application.Validation;
using NovaTech.Domain.Enums;

namespace NovaTech.Tests.Validation;

public class ClienteViewModelValidationTests
{
    private static ClienteCreateViewModel Cliente(TipoDocumento tipo, string numero, decimal limiteCredito = 0m) => new()
    {
        TipoDocumento = tipo,
        NumeroDocumento = numero,
        NombreCompleto = "Cliente Prueba",
        Email = "cliente@test.com",
        Telefono = "809-555-0100",
        LimiteCredito = limiteCredito
    };

    private static List<ValidationResult> Validar(ClienteCreateViewModel model)
    {
        var resultados = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), resultados, validateAllProperties: true);
        return resultados;
    }

    [Fact]
    public void RncConDigitoVerificadorInvalido_ReportaErrorEnNumeroDocumento()
    {
        Validar(Cliente(TipoDocumento.RNC, "131234567")).Should().ContainSingle(r =>
            r.ErrorMessage == DocumentoIdentidadValidator.RncInvalido
            && r.MemberNames.Contains(nameof(ClienteCreateViewModel.NumeroDocumento)));
    }

    [Fact]
    public void CedulaValida_NoReportaErrores()
    {
        Validar(Cliente(TipoDocumento.Cedula, "00113918205")).Should().BeEmpty();
    }

    [Fact]
    public void TC03_LimiteCreditoNegativo_ReportaMensajeDeLaMatriz()
    {
        Validar(Cliente(TipoDocumento.Cedula, "00113918205", -5000m)).Should().ContainSingle(r =>
            r.ErrorMessage == MensajesNegocio.LimiteCreditoNegativo);
        MensajesNegocio.LimiteCreditoNegativo.Should().Be("El límite de crédito debe ser ≥ 0");
    }
}
