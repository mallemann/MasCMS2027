using Ganss.Xss;

namespace MasCMS.PageBuilder.Core;

/// <summary>
/// Allow-List für den Text-Block (Summernote). Erlaubt Auszeichnung, Listen, Links,
/// Tabellen und wenige CSS-Eigenschaften. Kein Skript, keine Event-Attribute,
/// keine Bilder mit data:-URLs. Der Block "HTML" läuft absichtlich nicht hier durch.
/// </summary>
public sealed class BlockHtmlSanitizer
{
    private readonly HtmlSanitizer _sanitizer;

    public BlockHtmlSanitizer()
    {
        _sanitizer = new HtmlSanitizer();

        _sanitizer.AllowedTags.Clear();
        foreach (var tag in new[]
                 {
                     "p", "br", "strong", "b", "em", "i", "u", "s", "strike", "sub", "sup", "span", "div",
                     "a", "ul", "ol", "li", "h2", "h3", "h4", "h5", "h6", "blockquote", "pre", "code", "hr",
                     "table", "thead", "tbody", "tr", "th", "td", "img", "small", "mark"
                 })
            _sanitizer.AllowedTags.Add(tag);

        _sanitizer.AllowedAttributes.Clear();
        foreach (var attr in new[]
                 {
                     "href", "title", "target", "rel", "src", "alt", "width", "height",
                     "colspan", "rowspan", "style", "class"
                 })
            _sanitizer.AllowedAttributes.Add(attr);

        _sanitizer.AllowedCssProperties.Clear();
        foreach (var prop in new[]
                 {
                     "color", "background-color", "text-align", "font-weight", "font-style",
                     "text-decoration", "text-decoration-line"
                 })
            _sanitizer.AllowedCssProperties.Add(prop);

        _sanitizer.AllowedSchemes.Clear();
        foreach (var scheme in new[] { "http", "https", "mailto", "tel" })
            _sanitizer.AllowedSchemes.Add(scheme);

        _sanitizer.AllowedClasses.Clear();
        _sanitizer.AllowDataAttributes = false;

        // Links in neuem Tab: rel ergänzen (Schutz vor Tabnabbing).
        _sanitizer.PostProcessNode += (_, e) =>
        {
            if (e.Node is AngleSharp.Dom.IElement el &&
                el.TagName.Equals("A", StringComparison.OrdinalIgnoreCase) &&
                el.GetAttribute("target") is { } target &&
                target.Equals("_blank", StringComparison.OrdinalIgnoreCase))
            {
                el.SetAttribute("rel", "noopener noreferrer");
            }
        };
    }

    public string Sanitize(string html) => _sanitizer.Sanitize(html ?? "");
}
