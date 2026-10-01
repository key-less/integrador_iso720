using System.ComponentModel.DataAnnotations;
using NovaTech.Application.DTOs;
using NovaTech.Application.Validation;

namespace NovaTech.Tests.Validation;

public class RowVersionValidationTests
{
    public static TheoryData<object> ModelosDeEdicionSinRowVersion() => new()
    {
        new CategoriaEditViewModel { Nombre = "Redes", RowVersion = null! },
        new ClienteEditViewModel { RowVersion = null! },
        new ProductoEditViewModel { RowVersion = null! },
        new UsuarioEditViewModel { RowVersion = null! }
    };

    [Theory]
    [MemberData(nameof(ModelosDeEdicionSinRowVersion))]
    public void RowVersionAusente_ReportaMensajeEnEspanol(object modelo)
    {
        var resultados = new List<ValidationResult>();
        Validator.TryValidateObject(modelo, new ValidationContext(modelo), resultados, validateAllProperties: true);

        resultados.Should().ContainSingle(r => r.MemberNames.Contains("RowVersion"))
            .Which.ErrorMessage.Should().Be(MensajesNegocio.VersionRegistroRequerida);
    }
}
