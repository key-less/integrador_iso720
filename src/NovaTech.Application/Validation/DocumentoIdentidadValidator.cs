using NovaTech.Domain.Enums;

namespace NovaTech.Application.Validation;

public static class DocumentoIdentidadValidator
{
    public const string RncInvalido = "El RNC debe tener 9 dígitos y un dígito verificador válido";
    public const string CedulaInvalida = "La cédula debe tener 11 dígitos y un dígito verificador válido";

    private const int LongitudRnc = 9;
    private const int LongitudCedula = 11;
    private static readonly int[] PesosRnc = [7, 9, 8, 6, 5, 4, 3, 2];

    public static string? Validar(TipoDocumento tipo, string? numero) => tipo switch
    {
        TipoDocumento.RNC when !EsRncValido(numero) => RncInvalido,
        TipoDocumento.Cedula when !EsCedulaValida(numero) => CedulaInvalida,
        _ => null
    };

    public static bool EsRncValido(string? rnc)
    {
        if (!SoloDigitos(rnc, LongitudRnc)) return false;

        var suma = PesosRnc.Select((peso, i) => Digito(rnc!, i) * peso).Sum();
        var residuo = suma % 11;
        var verificador = residuo switch
        {
            0 => 2,
            1 => 1,
            _ => 11 - residuo
        };

        return verificador == Digito(rnc!, LongitudRnc - 1);
    }

    public static bool EsCedulaValida(string? cedula)
    {
        if (!SoloDigitos(cedula, LongitudCedula)) return false;

        var suma = 0;
        for (var i = 0; i < LongitudCedula - 1; i++)
        {
            var producto = Digito(cedula!, i) * (i % 2 == 0 ? 1 : 2);
            suma += producto > 9 ? producto - 9 : producto;
        }
        var verificador = (10 - suma % 10) % 10;

        return verificador == Digito(cedula!, LongitudCedula - 1);
    }

    private static bool SoloDigitos(string? valor, int longitud) =>
        valor is not null && valor.Length == longitud && valor.All(char.IsAsciiDigit);

    private static int Digito(string valor, int indice) => valor[indice] - '0';
}
