using NovaTech.Application.Services;

namespace NovaTech.Tests.Services;

public class PasswordHasherTests
{
    private const string Password = "NovaPass2026*";
    private readonly PasswordHasher _sut = new();

    [Fact]
    public void TC10_HashPassword_RetornaHashNoVacioDistintoDelTextoPlano()
    {
        var hash = _sut.HashPassword(Password);

        hash.Should().NotBeNullOrWhiteSpace();
        hash.Should().NotContain(Password);
    }

    [Fact]
    public void TC10_VerifyPassword_PasswordCorrecto_RetornaTrue()
    {
        var hash = _sut.HashPassword(Password);

        _sut.VerifyPassword(hash, Password).Should().BeTrue();
    }

    [Fact]
    public void TC10_VerifyPassword_PasswordIncorrecto_RetornaFalse()
    {
        var hash = _sut.HashPassword(Password);

        _sut.VerifyPassword(hash, "WrongPassword!").Should().BeFalse();
    }

    [Fact]
    public void TC10_HashPassword_MismoPasswordDosVeces_GeneraHashesDistintos()
    {
        var hash1 = _sut.HashPassword(Password);
        var hash2 = _sut.HashPassword(Password);

        hash1.Should().NotBe(hash2);
    }

    [Fact]
    public void HashPassword_UsaFormatoVersionadoConPbkdf2De600kIteraciones()
    {
        var partes = _sut.HashPassword(Password).Split(':');

        partes.Should().HaveCount(4);
        partes[0].Should().Be("v1");
        partes[1].Should().Be("600000");
        Convert.FromBase64String(partes[2]).Should().HaveCount(16);
        Convert.FromBase64String(partes[3]).Should().HaveCount(32);
    }

    [Fact]
    public void VerifyPassword_HashConOtroNumeroDeIteraciones_UsaLasIteracionesDelHash()
    {
        var salt = new byte[16];
        var hash = Microsoft.AspNetCore.Cryptography.KeyDerivation.KeyDerivation.Pbkdf2(
            Password, salt, Microsoft.AspNetCore.Cryptography.KeyDerivation.KeyDerivationPrf.HMACSHA256, 1000, 32);
        var almacenado = $"v1:1000:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";

        _sut.VerifyPassword(almacenado, Password).Should().BeTrue();
        _sut.VerifyPassword(almacenado, "WrongPassword!").Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-es-un-hash")]
    [InlineData("c2FsdA==:aGFzaA==")]
    [InlineData("v2:600000:c2FsdA==:aGFzaA==")]
    [InlineData("v1:abc:c2FsdA==:aGFzaA==")]
    [InlineData("v1:0:c2FsdA==:aGFzaA==")]
    [InlineData("v1:-5:c2FsdA==:aGFzaA==")]
    [InlineData("v1:600000:%%%:aGFzaA==")]
    [InlineData("v1:600000:c2FsdA==:%%%")]
    [InlineData("v1:600000::")]
    [InlineData("v1:999999999:AAAAAAAAAAAAAAAAAAAAAA==:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [InlineData("AQAAAAIAAYagAAAAEPw067sR1r9/rK+bK+bK+bK+bK+bK+bK+bK+bK+bK+bK+bK+bK+bK+bK")]
    public void VerifyPassword_HashMalFormado_RetornaFalseSinLanzar(string hashMalFormado)
    {
        var verificar = () => _sut.VerifyPassword(hashMalFormado, Password);

        verificar.Should().NotThrow().Which.Should().BeFalse();
    }

    [Fact]
    public void VerifyPassword_HashNulo_RetornaFalseSinLanzar()
    {
        var verificar = () => _sut.VerifyPassword(null!, Password);

        verificar.Should().NotThrow().Which.Should().BeFalse();
    }

    [Fact]
    public void HashSenuelo_TieneFormatoVigenteYNoVerificaNingunaPassword()
    {
        var partes = _sut.HashSenuelo.Split(':');

        partes.Should().HaveCount(4);
        partes[0].Should().Be("v1");
        partes[1].Should().Be("600000");
        _sut.VerifyPassword(_sut.HashSenuelo, Password).Should().BeFalse();
        _sut.VerifyPassword(_sut.HashSenuelo, string.Empty).Should().BeFalse();
    }

    [Fact]
    public void HashSenuelo_EsElMismoEntreInstancias()
    {
        new PasswordHasher().HashSenuelo.Should().Be(_sut.HashSenuelo);
    }
}
