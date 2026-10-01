using NovaTech.Application.Validation;
using NovaTech.Domain.Enums;

namespace NovaTech.Tests.Validation;

public class DocumentoIdentidadValidatorTests
{
    [Theory]
    [InlineData("101010632")]
    [InlineData("131234569")]
    [InlineData("130000001")]
    public void EsRncValido_RncConDigitoVerificadorCorrecto_RetornaTrue(string rnc)
    {
        DocumentoIdentidadValidator.EsRncValido(rnc).Should().BeTrue();
    }

    [Theory]
    [InlineData("131234567")]
    [InlineData("130000002")]
    [InlineData("13123456")]
    [InlineData("1312345690")]
    [InlineData("13123456A")]
    [InlineData("1-31-23456-9")]
    [InlineData("")]
    [InlineData(null)]
    public void EsRncValido_RncInvalido_RetornaFalse(string? rnc)
    {
        DocumentoIdentidadValidator.EsRncValido(rnc).Should().BeFalse();
    }

    [Theory]
    [InlineData("00113918205")]
    [InlineData("00112345673")]
    [InlineData("40200000004")]
    public void EsCedulaValida_CedulaConDigitoVerificadorCorrecto_RetornaTrue(string cedula)
    {
        DocumentoIdentidadValidator.EsCedulaValida(cedula).Should().BeTrue();
    }

    [Theory]
    [InlineData("00113918204")]
    [InlineData("00100000001")]
    [InlineData("0011391820")]
    [InlineData("001139182050")]
    [InlineData("0011391820X")]
    [InlineData("001-1391820-5")]
    [InlineData("")]
    [InlineData(null)]
    public void EsCedulaValida_CedulaInvalida_RetornaFalse(string? cedula)
    {
        DocumentoIdentidadValidator.EsCedulaValida(cedula).Should().BeFalse();
    }

    [Fact]
    public void Validar_RncInvalido_RetornaMensajeDeRnc()
    {
        DocumentoIdentidadValidator.Validar(TipoDocumento.RNC, "131234567")
            .Should().Be(DocumentoIdentidadValidator.RncInvalido);
    }

    [Fact]
    public void Validar_CedulaInvalida_RetornaMensajeDeCedula()
    {
        DocumentoIdentidadValidator.Validar(TipoDocumento.Cedula, "00100000001")
            .Should().Be(DocumentoIdentidadValidator.CedulaInvalida);
    }

    [Theory]
    [InlineData(TipoDocumento.RNC, "131234569")]
    [InlineData(TipoDocumento.Cedula, "00113918205")]
    [InlineData(TipoDocumento.Pasaporte, "RD1234567")]
    public void Validar_DocumentoValido_RetornaNull(TipoDocumento tipo, string numero)
    {
        DocumentoIdentidadValidator.Validar(tipo, numero).Should().BeNull();
    }
}
