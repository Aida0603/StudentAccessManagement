using Microsoft.AspNetCore.Razor.TagHelpers;

namespace StudentAccessManagement.Web.TagHelpers;

/// <summary>
/// Renders a decorative icon from the custom SVG sprite:
/// &lt;icon name="users" /&gt; =&gt; &lt;svg class="icon"&gt;&lt;use href="/icons/sprite.svg#users"/&gt;&lt;/svg&gt;.
/// Icons use currentColor, so they follow the text colour in every theme.
/// </summary>
[HtmlTargetElement("icon", TagStructure = TagStructure.WithoutEndTag)]
public class IconTagHelper(IHttpContextAccessor httpContextAccessor) : TagHelper
{
    public string Name { get; set; } = string.Empty;

    public string? Class { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var pathBase = httpContextAccessor.HttpContext?.Request.PathBase.Value ?? string.Empty;
        output.TagName = "svg";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", string.IsNullOrWhiteSpace(Class) ? "icon" : $"icon {Class}");
        output.Attributes.SetAttribute("aria-hidden", "true");
        output.Attributes.SetAttribute("focusable", "false");
        output.Content.SetHtmlContent($"<use href=\"{pathBase}/icons/sprite.svg#{System.Net.WebUtility.HtmlEncode(Name)}\"></use>");
    }
}
