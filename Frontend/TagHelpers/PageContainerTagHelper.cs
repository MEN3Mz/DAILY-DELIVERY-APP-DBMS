using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Frontend.TagHelpers;

[HtmlTargetElement("page-container")]
public sealed class PageContainerTagHelper : TagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        var classes = output.Attributes["class"]?.Value;
        output.Attributes.SetAttribute("class", $"page-container {classes}".TrimEnd());
    }
}
