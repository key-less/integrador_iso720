using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace NovaTech.Web.Validacion;

public static class MensajesValidacionEspanol
{
    public const string CampoObligatorio = "El campo {0} es obligatorio.";
    public const string LongitudMaxima = "El campo {0} no puede exceder {1} caracteres.";
    public const string LongitudEntre = "El campo {0} debe tener entre {2} y {1} caracteres.";
    public const string ValorObligatorio = "Este campo es obligatorio.";

    public static void Aplicar(MvcOptions options)
    {
        var mensajes = options.ModelBindingMessageProvider;
        mensajes.SetValueMustBeANumberAccessor(campo => $"El campo {campo} debe ser un número.");
        mensajes.SetNonPropertyValueMustBeANumberAccessor(() => "El valor debe ser un número.");
        mensajes.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"El valor '{valor}' no es válido para {campo}.");
        mensajes.SetNonPropertyAttemptedValueIsInvalidAccessor(valor => $"El valor '{valor}' no es válido.");
        mensajes.SetUnknownValueIsInvalidAccessor(campo => $"El valor indicado no es válido para {campo}.");
        mensajes.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor indicado no es válido.");
        mensajes.SetValueIsInvalidAccessor(valor => $"El valor '{valor}' no es válido.");
        mensajes.SetValueMustNotBeNullAccessor(_ => ValorObligatorio);
        mensajes.SetMissingBindRequiredValueAccessor(campo => $"Falta un valor para {campo}.");
        mensajes.SetMissingKeyOrValueAccessor(() => "Se requiere un valor.");

        options.ModelMetadataDetailsProviders.Add(new MensajesPorDefectoMetadataProvider());
    }

    private sealed class MensajesPorDefectoMetadataProvider : IValidationMetadataProvider
    {
        public void CreateValidationMetadata(ValidationMetadataProviderContext context)
        {
            var validadores = context.ValidationMetadata.ValidatorMetadata;
            if (EsObligatorioImplicito(context) && !validadores.OfType<RequiredAttribute>().Any())
            {
                validadores.Add(new RequiredAttribute { ErrorMessage = CampoObligatorio });
            }

            foreach (var atributo in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
            {
                if (atributo.ErrorMessage is not null || atributo.ErrorMessageResourceType is not null) continue;

                var mensaje = atributo switch
                {
                    RequiredAttribute => CampoObligatorio,
                    StringLengthAttribute { MinimumLength: > 0 } => LongitudEntre,
                    StringLengthAttribute => LongitudMaxima,
                    _ => null
                };

                if (mensaje is not null) atributo.ErrorMessage = mensaje;
            }
        }

        private static bool EsObligatorioImplicito(ValidationMetadataProviderContext context)
        {
            if (context.Key.MetadataKind != ModelMetadataKind.Property) return false;
            if (context.ValidationMetadata.IsRequired is { } obligatorio) return obligatorio;

            var tipo = context.Key.ModelType;
            return tipo.IsValueType && Nullable.GetUnderlyingType(tipo) is null;
        }
    }
}
