# Architektur

## Zwei Schichten

**MasCMS.PageBuilder** (Razor Class Library) ist der Pagebuilder als Baustein:

| Ordner | Aufgabe |
|---|---|
| `Model\` | `Block` (`id`, `type`, `settings` als `JsonObject`, `slots` für Container), `FieldDef`/`FieldKind` |
| `Core\` | `IBlockType`/`BlockTypeBase`, `BlockRegistry`, `BlockTree` (Prüfung), `BlockHtmlSanitizer`, `SafeUrl`, `CmsIds`, `BlockWalker` |
| `Blocks\` | Die 15 mitgelieferten Blocktypen (nur Beschreibung: Felder, Vorgaben, Container ja/nein) |
| `Views\Shared\MasBlocks\` | Ein Razor-Partial je Blocktyp (`_heading.cshtml` …), dazu `_MenuItems`, `_AccountLinks` |
| `Views\Shared\MasBlocks\Editor\_Editor.cshtml` | Der Editor (Palette, Arbeitsfläche, Fassungen) |
| `Rendering\` | `IBlockRenderContext` (was die App liefern muss), `BlockView` (Modell der Partials), `Html.RenderBlocksAsync()` |
| `Editor\` | `EditorModel`, `EditorConfigBuilder` (JSON für editor.js), `CssScoper` (Theme-CSS für die Arbeitsfläche) |
| `wwwroot\` | `editor.js`, `editor.css` (Editor) und `blocks.js` (Website: Galerie, Slider) → ausgeliefert unter `/_content/MasCMS.PageBuilder/` |

Registrierung: `services.AddMasPageBuilder()`.

**MasCMS2027** (Web-App) liefert alles drumherum: Speicher, Benutzer, Seiten, Menüs, Medien, Themes, Routen. Aufbau wie MyCMS2026: Singleton-Services mit `SemaphoreSlim` und Cache, JSON in `App_Data`, Razor Pages, Bootstrap 5 + Bootstrap Icons per CDN, Cookie-Auth mit BCrypt.

## Blöcke

```json
{ "id": "b_0123456789ab", "type": "columns",
  "settings": { "columns": "2", "widths": [60, 40], "gap": "md", "stack": "tablet" },
  "slots": [ [ { "id": "b_…", "type": "heading", "settings": { … } } ], [ ] ] }
```

Gleiches Format wie die PHP-Version. `BlockTree.Normalize()` prüft beim Speichern:

- Typ muss registriert sein, sonst Fehler.
- IDs: ungültige oder doppelte werden neu vergeben.
- Höchstens 8 Ebenen und 400 Blöcke.
- Jedes Feld nach seiner Art: Text gekürzt, Auswahl nur aus den Optionen (sonst die Vorgabe des Typs), URL nur `http(s)`, `mailto`, `tel`, `/pfad`, `#anker`, Medien-/Menü-IDs nur im erwarteten Format, Tabellen rechteckig.
- Unbekannte Felder fallen weg, fehlende bekommen die Vorgabe.
- Row (`columns`): 1–6 Slots; `widths` passend zur Anzahl, jede Spalte mindestens 5 %, Summe genau 100 (`ColumnWidths`, dieselben Regeln in `editor.js`). Ältere Rows ohne Breiten werden gleich breit.
- Bilderlisten (Galerie, Slider): nur Einträge mit gültiger Medien-Id, höchstens 60, Alternativtext und Legende je 300 Zeichen.
- Videofelder (`FieldKind.Video`, Video-Block): Medien-Id wie bei Bildern; der Editor bietet in Bildfeldern nur Bilder, in Videofeldern nur MP4 an, PDF in keinem Feld (PDF wird verlinkt). Die Ausgabe prüft den Typ zusätzlich (`MediaRef.IsImage`/`IsVideo`).
- Listen (`FieldKind.ListItems`): je Eintrag ein Text, die Ebene steht als Tabulatoren davor (`"\tUnterpunkt"`); ältere Listen ohne Einrückung gelten unverändert. `ListLevels` prüft und baut für die Ausgabe die verschachtelte Liste. Im Editor sind die Einträge beim Bearbeiten flach (`li[data-level]`).
- Video-Links (`FieldKind.VideoUrl`, Video-Block): `VideoEmbed.Parse` erkennt Links und Einbettungscode von YouTube und Vimeo und speichert sie einheitlich. Die Player-Adresse des iframes baut `VideoEmbed` selbst aus geprüfter Id und Startzeit; fremde Adressen werden nie eingebettet. Unbekannte Links bleiben gespeichert (der Editor meldet sie), ausgegeben wird dafür nichts. `editor.js` hat dieselben Regeln (`parseVideoUrl`) und zeigt statt des Players ein Standbild.
- Text-Block: HTML durch die Allow-List (`BlockHtmlSanitizer`, Ganss HtmlSanitizer). Der Block «HTML» bewusst nicht – er ist ein Werkzeug der Administration.

Der Server ist die Quelle der Wahrheit: nach dem Speichern übernimmt der Editor die normalisierte Fassung aus der Antwort.

## Ausgabe

`Html.RenderBlocksAsync(blocks, ctx)` sucht je Block den Typ in der Registry und rendert dessen Partial mit einem `BlockView`. Container (Row, Tabs, Akkordeon) rufen für ihre Slots wieder `RenderBlocksAsync` auf.

- **Menü (horizontal), ohne JavaScript:** Auf dem Desktop klappen Unterseiten per Maus/Fokus auf. Bis 760 px Breite ersetzt ein Knopf mit drei Strichen (offen: ✕) die Leiste; eine Checkbox (`.nav-toggle`) öffnet die Liste als Fläche über die ganze Breite unter der Kopfzeile. Zuerst ist nur die oberste Ebene zu sehen: Einträge mit Unterseiten (`li.has-children`) haben eine eigene Checkbox (`.nav-sub-toggle`) mit Pfeil, der Name öffnet weiterhin die Seite. Liegt die aktuelle Seite darunter, ist der Zweig offen. Trennlinien (`--color-border`) und die Markierung der aktuellen Seite (`--color-accent`) kommen aus den Theme-Farben; ein Theme mit eigener, z.B. dunkler Kopfzeile setzt sie im eigenen CSS über. Der Text «Menü» bzw. «Unterseiten von …» bleibt für Screenreader (`.nav-sr`).
- **Row:** CSS-Grid, die Breiten kommen als `--cols: minmax(0, 40fr) minmax(0, 20fr) …` aus dem Block. Mit Bruchteilen statt Prozent zählt der Spaltenabstand nicht zur Breite.
- **Text-Block:** Links und Bilder im HTML löst `HtmlLinks.Resolve` beim Ausgeben über `ResolveUrl` auf, wie bei Blockfeldern: `/kontakt` und auch relativ `kontakt`, `./kontakt`, `files/x.pdf` werden zu PathBase + `/…` (Seiten liegen alle auf einer Ebene). Ohne das hinge das Ziel davon ab, ob die Adresse mit «/» endet: unter `/tb` (ohne Schrägstrich) führte `kontakt` auf `/kontakt` – 404. Schema-Adressen, `//`, `#`, `?` und `../` bleiben unverändert. Gespeichert wird immer ohne PathBase.
- **HTML-Block:** `<div class="block block-raw" id="blk-{id}">`, das CSS mit `CssScoper` auf `#blk-{id}` beschränkt, das Skript nach dem HTML (`document.currentScript.parentElement` ist der Block).
- **Galerie, Slider:** Typen mit `NeedsScript = true`. `BlockWalker.NeedsScript()` prüft Seite, Kopf- und Fusszeile; nur dann lädt `_PublicPage` `blocks.js` (`defer`).

`IBlockRenderContext` ist die Naht zur App. MasCMS2027 implementiert sie in `CmsRenderContext`:
- `GetMedia` → URL `/media/{datei}` mit PathBase (Bilder aus Galerie und Slider zählen für die Freigabe wie der Bild-Block: `BlockWalker.ReferencedIds(…, FieldKind.Media)` liefert auch die Bilderlisten),
- `GetMenu` → Menü mit aufgelösten Adressen; Entwürfe und Seiten, die der Benutzer nicht sehen darf, fallen weg,
- `ResolveUrl` → setzt PathBase vor `/…`-Adressen,
- `Account` → Anmelden / Zur Verwaltung / Abmelden.

## Request-Lauf

1. Sicherheits-Header (`nosniff`, `SAMEORIGIN`, Referrer-Policy; `noindex` für Admin, Account, Setup).
2. Fehlt `App_Data\setup-complete`, führt jede Seite zu `/Setup`.
3. Weiterleitungen (301, nur GET/HEAD, `SiteUrls.ResolveRedirect`), in einem Schritt zusammengefasst:
   Eintrag aus «Weiterleitungen alter Adressen» (`site.json` → `redirects`), sonst `/` am Ende entfernen;
   dazu ein fremder Hostname → Hauptadresse (`primaryUrl`, deren Pfad ersetzt den Unterpfad).
   Ausgenommen von Liste und Hostwechsel: `/Admin`, `/Account`, `/Setup`, `/Status`; vom Hostwechsel zusätzlich localhost.
4. `/robots.txt` aus den Einstellungen (vor den statischen Dateien, damit eine alte `wwwroot\robots.txt` nicht gewinnt):
   Indexieren aus → `Disallow: /`; an → Verwaltung gesperrt und Sitemap-Zeile.
5. Statische Dateien, Routing, Rate-Limiter, Authentifizierung, Autorisierung.
6. Routen:
   - `/` und `/{slug}` → `Pages\Index.cshtml` (öffentlich). Entwürfe: 404. Seite mit Rolle: ohne Anmeldung zum Login, mit falscher Rolle 403. `/{slug-der-startseite}` leitet auf `/` um.
     Öffentliche, veröffentlichte Seiten tragen `<link rel="canonical">` (Hauptadresse bzw. Adresse der Anfrage).
   - `/sitemap.xml` → alle veröffentlichten, öffentlichen Seiten mit `lastmod`; 404, solange Indexieren aus ist.
   - `/Admin/...` → nur Rolle Administrator (`AuthorizeFolder`).
   - `/theme.css` → Variablen des aktiven Themes + Eigenheiten + eigenes CSS, mit ETag.
   - `/media/{datei}` → Bild, PDF oder MP4 aus `App_Data\uploads` (Videos mit Range-Anfragen). Öffentlich, wenn es auf einer öffentlichen Seite, in Kopf-/Fusszeile oder in einem Menü vorkommt – als Blockfeld (Bild, Galerie, Slider, Video samt Vorschaubild) oder als Link auf `/media/{datei}` (`MediaUsage`); sonst nur für Benutzer, die eine Seite damit sehen dürfen.
   - `/Status/{code}` → Fehlerseiten im Stil der Website.

## Editor

`editor.js` zeichnet die Blöcke mit denselben CSS-Klassen wie die Razor-Partials (`block-heading`, `block-table` …).
Die App liefert unter `/Admin/editor-canvas.css` site.css plus Theme, mit `CssScoper` auf `.mpb-canvas` beschränkt
(`EditorModel.CanvasStylesheets`). So sieht die Arbeitsfläche aus wie die Website, die Verwaltung (Bootstrap) bleibt unberührt.
Ohne Stylesheet zeigt der Editor eine neutrale Fläche.

- **Bearbeiten-Modus:** Stift oder Doppelklick öffnet genau einen Block. Felder, die im Block bearbeitet werden, stehen in `INLINE` (editor.js);
  alle anderen einfachen Felder erscheinen in der Leiste über dem Block. Komplexe Felder eigener Blocktypen (Textarea, Liste, Tabelle)
  bekommen ein kleines Formular im Block – eigene Blocktypen funktionieren also ohne Änderung am Editor.
- **Einfügen:** «+» in jeder Lücke öffnet eine Blockauswahl an genau dieser Stelle; die Palette bleibt für Drag-and-drop.
- **Row:** Im offenen Block Prozentanzeige über jeder Spalte und ein Trenner zum Ziehen (verschiebt nur zwischen den zwei Nachbarn). Weniger Spalten: Blöcke der wegfallenden Spalten wandern in die letzte verbleibende.
- **Galerie/Slider:** «+ Bilder» öffnet die Medienauswahl (Mehrfachauswahl), Reihenfolge per Drag-and-drop, Felder für das gewählte Bild unter dem Block.
- **Text-Block (Summernote 0.8.20, bs5):** Die Aufklappmenüs (Stil, Farbe, Absatz, Tabelle) macht `onInit` in `editor.js` für Bootstrap 5 tauglich. Summernote setzt dort noch `data-toggle` (BS4) und hängt an denselben Knopf einen Bootstrap-Tooltip; Bootstrap 5 erlaubt aber nur eine Komponente je Element. Ohne Korrektur öffnet sich kein Menü bzw. es schliesst sich nicht mehr. Bei einem Update von Summernote prüfen, ob das noch nötig ist.
- **HTML-Block:** Reiter HTML / CSS / JavaScript; die Vorschau darunter zeigt das HTML ohne Skripte und `on…`-Attribute, das CSS per CSS-Verschachtelung auf den Block beschränkt.
- **Geräteansicht:** Die Fläche ist ein CSS-Container. Umbrüche (Row untereinander, Galeriespalten) richten sich im Editor nach der Breite der Fläche statt des Fensters.
- **Rückgängig:** Vor jeder Änderung ein Schnappschuss des Baums (höchstens 100). Tippen im selben Feld wird zu einem Schritt zusammengefasst.
  In Eingabefeldern gilt `Ctrl+Z` des Browsers, sonst das des Editors.

## Editor-Endpunkte

Der Editor schickt JSON per `fetch` an Razor-Page-Handler, das Antiforgery-Token im Header `RequestVerificationToken`:

| Handler | Antwort |
|---|---|
| `POST /Admin/Seiten/Builder?handler=Save&id=…` `{revision, blocks}` | `{revision, blocks}`; 409 bei Konflikt, 422 bei ungültigem Inhalt |
| `POST /Admin/Seiten/Builder?handler=Preview&id=…` `{blocks}` | `{url}` – der Entwurf liegt 30 Min. im Speicher, nur für denselben Benutzer |
| `POST /Admin/Layout?handler=Save&area=header\|footer` | wie oben, für Kopf- oder Fusszeile |

Der Editor sendet `X-Requested-With: XMLHttpRequest`. Dadurch antwortet die Cookie-Anmeldung mit 401 oder 403 statt mit einer Umleitung auf die Login-Seite. Ein 400 ohne JSON stammt von der Token-Prüfung: Der Editor lädt seine eigene Seite, übernimmt daraus das neue Token und wiederholt die Anfrage einmal. Die Fassungsnummer bleibt dabei die alte, ein Konflikt wird also weiterhin mit 409 erkannt.

## Speicher

`JsonFile.WriteAsync` schreibt erst in eine temporäre Datei und ersetzt dann atomar (`File.Move(…, overwrite: true)`). `JsonFile.Read` entfernt ein UTF-8-BOM. JSON ist camelCase.

## Sicherheit

- Passwörter BCrypt, mindestens 10 Zeichen; 5 Fehlversuche → 15 Minuten Sperre; Rate-Limit 10/min je IP auf Login, Setup und Passwortänderung.
- Kein Standardkonto: das erste Konto entsteht in der Ersteinrichtung.
- Antiforgery für alle POSTs (Formulare und Editor), Abmelden nur per POST.
- Uploads: Typ am Inhalt erkannt, kein SVG, Dateiname vom System vergeben.
- Theme-Werte gegen feste Grammatik geprüft; freies CSS wird als `text/css` ausgeliefert, nicht in HTML eingebettet.
- Öffentliche Seiten ohne JavaScript (ausser `blocks.js` für Galerie/Slider); Seiten mit Rolle mit `Cache-Control: private, no-store`.
- Besucherstatistik (seit v1.1.0): ein externes Tracker-Skript nur, wenn in den Einstellungen Adresse (`https://`) und Kennung (`[A-Za-z0-9-]`, max. 64) gesetzt sind; beide Werte werden beim Speichern geprüft (`SiteUrls.NormalizeTracker…`). Nie in Vorschau und Verwaltung.

## Bewusst nicht gebaut

- Vorschaubilder in kleinerer Auflösung (Galerie und Slider liefern das Original mit `loading="lazy"`)
- Passwort-Reset per E-Mail, 2FA
- Mehrsprachige Oberfläche
- Bildzuschnitt, Ordner in der Medienverwaltung
- Vollseiten-Caching
- Feinere Redaktionsrollen (heute verwaltet nur «Administrator»)
