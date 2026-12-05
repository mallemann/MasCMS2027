# Notizen: späterer Einbau in MyCMS2026

Stand 28.11.2026: **kein Thema für jetzt.** MasCMS2027 bleibt eigenständig, MyCMS2026 wurde nicht angefasst.
Diese Notiz hält fest, wie der Pagebuilder später übernommen werden könnte.

## Warum das einfach gehen sollte

- Gleiche Technik: ASP.NET Core (MasCMS2027 seit 04.12.2026 auf .NET 10, MyCMS2026 folgt; der PageBuilder muss dasselbe oder ein tieferes Zielframework haben als die App, die ihn einbindet), Razor Pages, Bootstrap 5.3.3, Bootstrap Icons, Summernote 0.8.20, Ganss HtmlSanitizer, JSON in `App_Data`.
- Der Pagebuilder steckt vollständig in `MasCMS.PageBuilder` (Razor Class Library) und kennt weder Seiten, Benutzer noch Menüs von MasCMS2027.
- Benutzer- und Rollenmodell in MasCMS2027 sind an MyCMS2026 angelehnt (`AppUser`, `Roles`, Rolle `Administrator`, `Member`).

## Möglicher Weg

1. `MasCMS.PageBuilder` als Projekt in die MyCMS2026-Solution aufnehmen (oder als NuGet-Paket bauen) und referenzieren.
2. In `Program.cs`: `builder.Services.AddMasPageBuilder();`
3. Ein neues Widget `wBlockPage` (neben `wHTMLPage`):
   - Inhalt je NavItem z.B. in `App_Data\blockpages\{navItemId}.json` (`blocks`, `revision`).
   - Anzeige: `@await Html.RenderBlocksAsync(blocks, ctx)` mit einer MyCMS2026-Implementierung von `IBlockRenderContext` (Bilder über `/img/{datei}`, Menüs aus `navigation.json` oder leer, `Account` aus dem Cookie).
   - Bearbeiten (Rolle `ExtendedAccessRole`): Seite mit `<partial name="/Views/Shared/MasBlocks/Editor/_Editor.cshtml" model="…" />` und zwei Handlern `Save` / `Preview` wie in `MasCMS2027\Pages\Admin\Seiten\Builder.cshtml.cs`.
4. Öffentliches CSS: Die Block-Klassen (`block-heading`, `block-columns`, …) brauchen Regeln aus `MasCMS2027\wwwroot\css\site.css` – nur den Block-Teil übernehmen, auf MyCMS2026-Farben abstimmen.
   Galerie, Slider und Grossbild stehen dort am Ende. Seiten mit Galerie oder Slider brauchen zusätzlich `/_content/MasCMS.PageBuilder/blocks.js` (Bedingung: `BlockWalker.NeedsScript`).
5. Optional: bestehende `wHTMLPage`-Seiten in einen einzelnen Text-Block umwandeln (HTML → `{"type":"text","settings":{"html":…}}`).

## Offene Punkte für dann

- Die Block-Partials liegen unter `/Views/Shared/MasBlocks/`. MyCMS2026 kann sie durch eigene Dateien am selben Pfad überschreiben.
- Der Block «Menü» passt nur, wenn MyCMS2026 ein Menü liefert; sonst über eine eigene Registrierung ausblenden.
- Der Editor braucht die Seite in voller Breite (eigenes Layout wie `_BuilderLayout.cshtml`), nicht im Inhaltsbereich mit Sidebar.
