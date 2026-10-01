using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace NovaTech.Web.TagHelpers;

[HtmlTargetElement("label", Attributes = ForAttributeName)]
public sealed class EtiquetaObligatoriaTagHelper : TagHelper
{
    private const string ForAttributeName = "asp-for";

    [HtmlAttributeName(ForAttributeName)]
    public ModelExpression For { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!For.Metadata.IsRequired) return;

        output.PostContent.AppendHtml(
            "<span class=\"campo-obligatorio\" aria-hidden=\"true\">*</span><span class=\"visually-hidden\">(obligatorio)</span>");
    }
}
