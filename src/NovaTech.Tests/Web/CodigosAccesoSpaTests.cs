using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using NovaTech.Web.Security;

namespace NovaTech.Tests.Web;

public class CodigosAccesoSpaTests
{
    private sealed class RelojManual : TimeProvider
    {
        public DateTimeOffset Ahora { get; set; } = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Ahora;
    }

    private static (string Verificador, string Desafio) Pkce()
    {
        var verificador = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var desafio = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verificador)));
        return (verificador, desafio);
    }

    [Fact]
    public void TC236_Canjear_ConElVerificadorCorrecto_DevuelveElUsuarioUnaSolaVez()
    {
        var codigos = new CodigosAccesoSpa(new RelojManual());
        var (verificador, desafio) = Pkce();
        var codigo = codigos.Emitir(7, desafio)!;

        codigos.Canjear(codigo, verificador).Should().Be(7);
        codigos.Canjear(codigo, verificador).Should().BeNull("el código es de un solo uso");
    }

    [Fact]
    public void TC236_Canjear_ConOtroVerificador_FallaYConsumeElCodigo()
    {
        var codigos = new CodigosAccesoSpa(new RelojManual());
        var (verificador, desafio) = Pkce();
        var codigo = codigos.Emitir(7, desafio)!;

        codigos.Canjear(codigo, Pkce().Verificador).Should().BeNull();
        codigos.Canjear(codigo, verificador).Should().BeNull("un intento fallido invalida el código");
    }

    [Fact]
    public void TC236_Canjear_DespuesDeLaVigencia_Falla()
    {
        var reloj = new RelojManual();
        var codigos = new CodigosAccesoSpa(reloj);
        var (verificador, desafio) = Pkce();
        var codigo = codigos.Emitir(7, desafio)!;

        reloj.Ahora += CodigosAccesoSpa.Vigencia;

        codigos.Canjear(codigo, verificador).Should().BeNull();
    }

    [Fact]
    public void TC236_Canjear_CodigoDesconocido_Falla()
    {
        var codigos = new CodigosAccesoSpa(new RelojManual());

        codigos.Canjear("no-existe", Pkce().Verificador).Should().BeNull();
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("corto", false)]
    [InlineData("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ", true)]
    [InlineData("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOP=", false)]
    [InlineData("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQR", false)]
    public void TC236_EsDesafioValido_SoloAceptaUnSha256EnBase64Url(string? desafio, bool esperado) =>
        CodigosAccesoSpa.EsDesafioValido(desafio).Should().Be(esperado);

    [Theory]
    [InlineData(null, false)]
    [InlineData("abc", false)]
    [InlineData("estado-de-prueba_0123", true)]
    [InlineData("estado con espacios 01", false)]
    public void TC236_EsEstadoValido_AceptaEntre16Y128CaracteresUrlSeguros(string? estado, bool esperado) =>
        CodigosAccesoSpa.EsEstadoValido(estado).Should().Be(esperado);
}
