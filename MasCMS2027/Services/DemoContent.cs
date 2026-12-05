using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>Beispielwebsite «Bergatelier» (wie in der PHP-Version), optional bei der Ersteinrichtung.</summary>
public sealed class DemoContent
{
    private readonly PageService _pages;
    private readonly MediaService _media;
    private readonly MenuService _menus;
    private readonly LayoutService _layout;
    private readonly SiteService _site;
    private readonly BlockTree _tree;

    public DemoContent(PageService pages, MediaService media, MenuService menus, LayoutService layout, SiteService site, BlockTree tree)
    {
        _tree = tree;
        _pages = pages;
        _media = media;
        _menus = menus;
        _layout = layout;
        _site = site;
    }

    public async Task InstallAsync(string siteName)
    {
        var image = await _media.StoreAsync(PngWriter.Workshop(), "werkstatt.png");
        var morning = await _media.StoreAsync(PngWriter.Landscape(0), "morgen.png");
        var evening = await _media.StoreAsync(PngWriter.Landscape(1), "abend.png");
        var night = await _media.StoreAsync(PngWriter.Landscape(2), "nacht.png");
        var winter = await _media.StoreAsync(PngWriter.Landscape(3), "winter.png");
        const string home = "p_de0000000001", offer = "p_de0000000002", contact = "p_de0000000003",
            draft = "p_de0000000004", members = "p_de0000000005", menuId = "n_de0000000001";
        var now = DateTime.UtcNow;

        await _pages.ImportAsync(Page(home, "Start", "start", "published", "Möbel und Schrift aus der Werkstatt oberhalb von Thun.", now,
        [
            B("b_de0000000010", "heading", new() { ["text"] = "Dinge, die bleiben.", ["level"] = "1", ["align"] = "left" }),
            B("b_de0000000011", "text", new() { ["html"] = "<p>Das Bergatelier baut Möbel, Schilder und kleine Serien aus heimischem Holz. Jedes Stück entsteht in der Werkstatt oberhalb von Thun, von Hand und auf Bestellung.</p>" }),
            C("b_de0000000012", "columns", new() { ["columns"] = "2", ["widths"] = new JsonArray(50, 50), ["gap"] = "lg", ["stack"] = "tablet" },
            [
                [
                    B("b_de0000000013", "image", new()
                    {
                        ["mediaId"] = image.Id, ["alt"] = "Hügel vor einem hellen Himmel, als Bild der Werkstatt am Berg",
                        ["caption"] = "Tageslicht von Norden, den ganzen Vormittag.", ["width"] = "wide", ["align"] = "center",
                        ["href"] = "", ["newTab"] = false
                    })
                ],
                [
                    B("b_de0000000014", "heading", new() { ["text"] = "Die Werkstatt", ["level"] = "2", ["align"] = "left" }),
                    B("b_de0000000015", "text", new() { ["html"] = "<p>Zwei Leute, eine Hobelbank, wenig Maschinen. Wir arbeiten in kleinen Auflagen und sagen den Termin, bevor wir anfangen.</p>" }),
                    B("b_de0000000016", "button", new() { ["label"] = "Angebot ansehen", ["href"] = "/angebot", ["variant"] = "primary", ["align"] = "left", ["newTab"] = false }),
                ]
            ]),
            B("b_de0000000017", "spacer", new() { ["size"] = "md", ["line"] = true }),
            B("b_de0000000018", "heading", new() { ["text"] = "Woran wir gerade sitzen", ["level"] = "2", ["align"] = "left" }),
            B("b_de0000000019", "list", new()
            {
                ["ordered"] = false,
                ["items"] = new JsonArray("Esstisch aus Esche für eine Schule in Spiez", "Wegweiser für den Rundweg am See", "Neue Griffe aus Nussbaum")
            }),
            // Row mit ungleichen Spalten (40 / 20 / 20 / 20)
            C("b_de0000000060", "columns", new() { ["columns"] = "4", ["widths"] = new JsonArray(40, 20, 20, 20), ["gap"] = "md", ["stack"] = "tablet" },
            [
                [
                    B("b_de0000000061", "heading", new() { ["text"] = "Was wir machen", ["level"] = "2", ["align"] = "left" }),
                    B("b_de0000000062", "text", new() { ["html"] = "<p>Drei Arbeiten, die wir seit Jahren gleich gern machen. Alles andere fragen Sie am besten direkt.</p>" }),
                ],
                [
                    B("b_de0000000063", "heading", new() { ["text"] = "Möbel", ["level"] = "3", ["align"] = "left" }),
                    B("b_de0000000064", "text", new() { ["html"] = "<p>Tische, Hocker, Regale. Massiv und verzapft.</p>" }),
                ],
                [
                    B("b_de0000000065", "heading", new() { ["text"] = "Schilder", ["level"] = "3", ["align"] = "left" }),
                    B("b_de0000000066", "text", new() { ["html"] = "<p>Von Hand gemalt, für Haus und Weg.</p>" }),
                ],
                [
                    B("b_de0000000067", "heading", new() { ["text"] = "Reparaturen", ["level"] = "3", ["align"] = "left" }),
                    B("b_de0000000068", "text", new() { ["html"] = "<p>Wenn das Holz noch trägt.</p>" }),
                ],
            ]),
            B("b_de0000000069", "heading", new() { ["text"] = "Aus der Werkstatt", ["level"] = "2", ["align"] = "left" }),
            B("b_de0000000070", "gallery", new()
            {
                ["images"] = Images((morning.Id, "Hügel im Morgenlicht", "Morgens"), (evening.Id, "Hügel im Abendrot", "Abends"),
                                    (night.Id, "Hügel unter dem Nachthimmel", "Nachts"), (winter.Id, "Verschneite Hügel", "Im Winter")),
                ["columns"] = "4", ["ratio"] = "4-3", ["gap"] = "md", ["captions"] = true, ["lightbox"] = true
            }),
        ]));

        await _pages.ImportAsync(Page(offer, "Angebot", "angebot", "published", "Festpreise und der übliche Ablauf.", now,
        [
            B("b_de0000000020", "heading", new() { ["text"] = "Angebot", ["level"] = "1", ["align"] = "left" }),
            B("b_de0000000071", "slider", new()
            {
                ["images"] = Images((image.Id, "Die Werkstatt am Berg", "Die Werkstatt oberhalb von Thun"),
                                    (morning.Id, "Hügel im Morgenlicht", "Holz trocknet zwei Sommer lang"),
                                    (winter.Id, "Verschneite Hügel", "Im Winter entstehen die Schilder")),
                ["ratio"] = "original", ["arrows"] = true, ["dots"] = true, ["captions"] = true, ["autoplay"] = true, ["interval"] = 6
            }),
            B("b_de0000000021", "text", new() { ["html"] = "<p>Festpreise für die häufigsten Arbeiten. Alles andere rechnen wir nach einem kurzen Gespräch ab.</p>" }),
            B("b_de0000000022", "table", new()
            {
                ["caption"] = "Richtpreise 2026", ["hasHeader"] = true,
                ["rows"] = new JsonArray(
                    new JsonArray("Leistung", "Preis"),
                    new JsonArray("Hocker, Eiche", "CHF 280"),
                    new JsonArray("Wandschild, handgemalt", "CHF 160"),
                    new JsonArray("Esstisch nach Mass", "ab CHF 1 800"))
            }),
            B("b_de0000000023", "spacer", new() { ["size"] = "sm", ["line"] = false }),
            C("b_de0000000024", "accordion", new() { ["titles"] = new JsonArray("Wie lange dauert ein Möbel?", "Können Sie reparieren?") },
            [
                [B("b_de0000000025", "text", new() { ["html"] = "<p>Je nach Stück vier bis zehn Wochen. Den Termin nennen wir vor der Anzahlung.</p>" })],
                [B("b_de0000000026", "text", new() { ["html"] = "<p>Ja, wenn es aus Holz ist und die Konstruktion trägt. Schicken Sie uns ein Foto.</p>" })],
            ]),
            C("b_de0000000027", "tabs", new() { ["labels"] = new JsonArray("Holz", "Ablauf") },
            [
                [B("b_de0000000028", "text", new() { ["html"] = "<p>Esche, Eiche und Nussbaum aus der Region. Oberflächen sind Öl oder eine dünne Seife, kein Hochglanzlack.</p>" })],
                [B("b_de0000000029", "list", new()
                {
                    ["ordered"] = true,
                    ["items"] = new JsonArray("Skizze und Mass", "Festpreis und Termin", "Anzahlung, dann die Werkstatt", "Abholung in Thun oder Lieferung")
                })],
            ]),
        ]));

        await _pages.ImportAsync(Page(contact, "Kontakt", "kontakt", "published", "Bergatelier in Thun, Dienstag bis Freitag.", now,
        [
            B("b_de0000000030", "heading", new() { ["text"] = "Kontakt", ["level"] = "1", ["align"] = "left" }),
            B("b_de0000000031", "text", new() { ["html"] = "<p>Bergatelier, Holzweg 12, 3600 Thun. Dienstag bis Freitag, 9–17 Uhr. Eine kurze Nachricht genügt.</p>" }),
            B("b_de0000000032", "button", new() { ["label"] = "E-Mail schreiben", ["href"] = "mailto:hallo@bergatelier.example", ["variant"] = "primary", ["align"] = "left", ["newTab"] = false }),
        ]));

        // Neu gegenüber der PHP-Version: eine Seite nur für Mitglieder (Rolle pro Seite).
        var membersPage = Page(members, "Mitglieder", "mitglieder", "published", "Nur für angemeldete Mitglieder.", now,
        [
            B("b_de0000000035", "heading", new() { ["text"] = "Für Mitglieder", ["level"] = "1", ["align"] = "left" }),
            B("b_de0000000036", "text", new() { ["html"] = "<p>Diese Seite sehen nur angemeldete Benutzer mit der Rolle <strong>Member</strong> (und Administratoren). Im Menü erscheint sie erst nach der Anmeldung.</p>" }),
        ]);
        membersPage.VisibilityRole = CmsRoles.Member;
        await _pages.ImportAsync(membersPage);

        await _pages.ImportAsync(Page(draft, "Intern", "intern", "draft", "Nicht öffentlich.", now,
        [
            B("b_de0000000040", "heading", new() { ["text"] = "Notizen", ["level"] = "1", ["align"] = "left" }),
            B("b_de0000000041", "text", new() { ["html"] = "<p>Diese Seite ist ein Entwurf und öffentlich nicht sichtbar.</p>" }),
        ]));

        await _menus.ReplaceAllAsync(
        [
            new Menu
            {
                Id = menuId, Name = "Hauptmenü",
                Items =
                [
                    Item("i_de0000000001", "Start", home),
                    new MenuItem
                    {
                        Id = "i_de0000000002", Label = "Angebot", Kind = "page", PageId = offer,
                        Children = [Item("i_de0000000003", "Preise", offer), new MenuItem { Id = "i_de0000000004", Label = "Ablauf", Kind = "url", Url = "/angebot" }]
                    },
                    Item("i_de0000000006", "Mitglieder", members),
                    Item("i_de0000000005", "Kontakt", contact),
                ]
            }
        ]);

        await _layout.ReplaceAsync(
            _tree.Normalize([B("b_de0000000050", "menu", new() { ["menuId"] = menuId, ["variant"] = "horizontal" })]),
            _tree.Normalize([B("b_de0000000051", "text", new() { ["html"] = "<p>© Bergatelier, Thun. Möbel und Schrift.</p>" })]));

        var site = await _site.GetCopyAsync();
        site.Name = string.IsNullOrWhiteSpace(siteName) ? "Bergatelier" : siteName;
        site.Tagline = "Werkstatt für Holz und Schrift";
        site.Theme = "klar";
        site.HomePageId = home;
        await _site.SaveAsync(site);
    }

    private static CmsPage Page(string id, string title, string slug, string status, string meta, DateTime now, List<Block> blocks)
        => new()
        {
            Id = id, Title = title, Slug = slug, Status = status, MetaDescription = meta,
            Blocks = blocks, Revision = 1, CreatedAt = now, UpdatedAt = now
        };

    private static JsonArray Images(params (string MediaId, string Alt, string Caption)[] images)
        => new(images.Select(i => (JsonNode?)new JsonObject { ["mediaId"] = i.MediaId, ["alt"] = i.Alt, ["caption"] = i.Caption }).ToArray());

    private static Block B(string id, string type, JsonObject settings) => new() { Id = id, Type = type, Settings = settings };

    private static Block C(string id, string type, JsonObject settings, List<List<Block>> slots)
        => new() { Id = id, Type = type, Settings = settings, Slots = slots };

    private static MenuItem Item(string id, string label, string pageId)
        => new() { Id = id, Label = label, Kind = "page", PageId = pageId };
}
