using System.ComponentModel.DataAnnotations;
using NovaTech.Application.DTOs;
using NovaTech.Application.Validation;

namespace NovaTech.Tests.Validation;

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("NovaPass2026*")]
    [InlineData("Abcdef1!")]
    public void Cumple_PasswordFuerte_RetornaTrue(string password)
    {
        PasswordPolicy.Cumple(password).Should().BeTrue();
    }

    [Theory]
    [InlineData("Abcde1!")]
    [InlineData("novapass2026*")]
    [InlineData("NOVAPASS2026*")]
    [InlineData("NovaPass*****")]
    [InlineData("NovaPass2026")]
    [InlineData("")]
    [InlineData(null)]
    public void Cumple_PasswordDebil_RetornaFalse(string? password)
    {
        PasswordPolicy.Cumple(password).Should().BeFalse();
    }

    [Fact]
    public void UsuarioCreateViewModel_PasswordDebil_FallaValidacionConMensajeDePolitica()
    {
        var model = new UsuarioCreateViewModel
        {
            NombreCompleto = "Pedro Martinez",
            Email = "pedro@test.com",
            Password = "password",
            ConfirmPassword = "password",
            RolId = 1
        };
        var resultados = new List<ValidationResult>();

        var valido = Validator.TryValidateObject(model, new ValidationContext(model), resultados, validateAllProperties: true);

        valido.Should().BeFalse();
        resultados.Should().Contain(r => r.ErrorMessage == PasswordPolicy.Mensaje
                                         && r.MemberNames.Contains(nameof(UsuarioCreateViewModel.Password)));
    }
}
