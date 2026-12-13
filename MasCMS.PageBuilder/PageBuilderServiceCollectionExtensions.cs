using MasCMS.PageBuilder.Blocks;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Editor;
using Microsoft.Extensions.DependencyInjection;

namespace MasCMS.PageBuilder;

public static class PageBuilderServiceCollectionExtensions
{
    /// <summary>
    /// Registriert Pagebuilder, mitgelieferte Blocktypen, Prüfung und Editor-Hilfen.
    /// Eigene Blöcke danach mit <c>services.AddSingleton&lt;IBlockType, MeinBlock&gt;()</c> ergänzen.
    /// </summary>
    public static IServiceCollection AddMasPageBuilder(this IServiceCollection services)
    {
        services.AddSingleton<IBlockType, HeadingBlock>();
        services.AddSingleton<IBlockType, TextBlock>();
        services.AddSingleton<IBlockType, ImageBlock>();
        services.AddSingleton<IBlockType, GalleryBlock>();
        services.AddSingleton<IBlockType, SliderBlock>();
        services.AddSingleton<IBlockType, VideoBlock>();
        services.AddSingleton<IBlockType, ButtonBlock>();
        services.AddSingleton<IBlockType, ListBlock>();
        services.AddSingleton<IBlockType, TableBlock>();
        services.AddSingleton<IBlockType, SpacerBlock>();
        services.AddSingleton<IBlockType, RawHtmlBlock>();
        services.AddSingleton<IBlockType, ColumnsBlock>();
        services.AddSingleton<IBlockType, TabsBlock>();
        services.AddSingleton<IBlockType, AccordionBlock>();
        services.AddSingleton<IBlockType, MenuBlock>();
        services.AddSingleton<IBlockType, AccountBlock>();

        services.AddSingleton<BlockRegistry>();
        services.AddSingleton<BlockHtmlSanitizer>();
        services.AddSingleton<BlockTree>();
        services.AddSingleton<EditorConfigBuilder>();
        return services;
    }
}
