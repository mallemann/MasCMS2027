using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace MasCMS.PageBuilder.Rendering;

/// <summary>Gibt einen Blockbaum in einer Razor-View aus: <c>@await Html.RenderBlocksAsync(blocks, ctx)</c>.</summary>
public static class BlockHtmlExtensions
{
    public static async Task<IHtmlContent> RenderBlocksAsync(
        this IHtmlHelper html, IEnumerable<Block>? blocks, IBlockRenderContext context)
    {
        var builder = new HtmlContentBuilder();
        if (blocks is null) return builder;

        var registry = html.ViewContext.HttpContext.RequestServices.GetRequiredService<BlockRegistry>();
        foreach (var block in blocks)
        {
            var type = registry.Get(block.Type);
            if (type is null) continue;     // unbekannter Typ (z.B. entfernter Plug-in-Block): still weglassen
            builder.AppendHtml(await html.PartialAsync(type.PartialPath, new BlockView(block, type, context)));
        }
        return builder;
    }
}
