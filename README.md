🇩🇪 **Deutsch** | 🇬🇧 [English](README.en.md)

# MasCMS 2027

Schlankes Content-Management-System mit **Pagebuilder auf Basis von Blöcken**, in ASP.NET Core 10 (Razor Pages).
Auf einem Windows-Server unter IIS braucht es das ASP.NET Core 10 Hosting Bundle.

Seiten entstehen aus Blöcken, die man im Browser per Drag and drop anordnet, verschachtelt und einstellt.
Alle Inhalte liegen in JSON-Dateien, eine Datenbank gibt es nicht.

## Projekte in der Solution

| Projekt | Inhalt |
|---|---|
| `MasCMS.PageBuilder` | Razor Class Library: Blockmodell, 16 Blocktypen, Prüfung (`BlockTree`), Ausgabe als Razor-Partials, Editor (`editor.js`, `editor.css`), Website-Skript für Galerie und Slider (`blocks.js`). Kennt weder Seiten noch Benutzer. |
| `MasCMS2027` | Die Web-App: Setup, Login, Benutzer und Rollen, Seiten, Kopf- und Fusszeile, Menüs, Medien, Themes, öffentliche Website. |
| `MasCMS.Tests` | xUnit-Tests (Blockprüfung, Seiten mit Revisionen, Menüs, Themes, Medien, Sichtbarkeit, Demo-Inhalt). |

Die Trennung in zwei Projekte ist bewusst: Eine andere ASP.NET-Core-App kann `MasCMS.PageBuilder` referenzieren, ohne den Rest zu übernehmen (Beispiel: `docs\integration-mycms2026.md`).

## Starten in Visual Studio 2026

1. `MasCMS2027.sln` öffnen.
2. `MasCMS2027` als Startprojekt setzen (falls nicht schon so) und starten (F5). Adresse: `https://localhost:50912`.
3. Beim ersten Aufruf erscheint die **Ersteinrichtung**: Name der Website, Administratorkonto (Passwort mindestens 10 Zeichen), optional die Beispielwebsite «Bergatelier».
4. Danach geht es direkt in die Verwaltung unter `/Admin`.

Tests: Test-Explorer → «Alle ausführen», oder `dotnet test` im Solution-Ordner.

## Was enthalten ist

- **Seiten** mit Titel, Kurzname, Meta-Description, Entwurf/Veröffentlicht, Startseite und **Sichtbarkeit pro Seite** (öffentlich oder eine Rolle).
- **Pagebuilder** im Look der Website (WYSIWYG): Blöcke aus der Palette ziehen oder anklicken, mit «+» zwischen zwei Blöcken einfügen, in Rows, Tabs und Akkordeon verschachteln.
  Blöcke können auch ausserhalb von Rows stehen.
- **Rows** mit 1–6 Spalten, Breiten in Prozent (z.B. 40 / 20 / 20 / 20). Einstellen über Vorlagen, %-Felder in der Leiste oder durch Ziehen des Trenners zwischen zwei Spalten; die Summe bleibt immer 100 %, jede Spalte hat mindestens 5 %. Auf Tablet bzw. Mobil stehen die Spalten untereinander (einstellbar).
  Bearbeitet wird **direkt im Block** (Stift oder Doppelklick): Text mit Summernote, Tabellenzellen mit «+»/«×» für Zeilen und Spalten, Listen mit `Enter`, Überschriften, Beschriftungen und Reiter tippen. Nebeneinstellungen (Ebene, Ausrichtung, Link, Bild …) stehen in einer Leiste über dem offenen Block; `Esc`, «Fertig» oder ein Klick daneben schliessen ihn.
  `Ctrl+Z` / `Ctrl+Y` (oder die Pfeile oben) nehmen bis zu 100 Schritte zurück. Vorschau in Desktop-, Tablet- und Mobilbreite, ohne zu speichern. `Ctrl+S` speichert.
- **Blöcke**: Überschrift, Text (Summernote), Bild, Galerie, Slider, Video, Button, Liste, Tabelle, Abstand, HTML, Row, Tabs, Akkordeon, Menü, Anmeldung.
- **Galerie**: Bilder im Raster mit 2–6 Spalten (Tablet höchstens 3, Mobil 2), Format (fest und beschnitten, oder «Original»), Legenden, Grossbild zum Blättern (Pfeile, Tastatur, Wischen).
- **Slider**: Bilder zum Durchblättern im Originalformat (Vorgabe, nichts beschnitten) oder in einem festen Format (16:9, 21:9, 3:2, 4:3, Quadrat), mit Pfeilen, Punkten und Legenden, auf Wunsch automatischer Wechsel (3–15 s, pausiert bei Maus/Fokus, entfällt bei «Bewegung reduzieren»).
  Bilder für Galerie und Slider wählt man im Block mit «+ Bilder» (Mehrfachauswahl), Reihenfolge per Ziehen, Alternativtext und Legende je Bild.
- **HTML**: eigenes HTML mit CSS (gilt nur für diesen Block) und JavaScript (läuft auf der Website und in der Vorschau, nicht im Editor). Ungefiltert, nur für die Administration.
- **Revisionen**: Jede Speicherung erhöht die Fassung, die vorige landet unter `App_Data\backups\pages\{id}\`. Hat jemand anderes zwischenzeitlich gespeichert, gibt es einen Konflikt (409) statt eines stillen Überschreibens. Frühere Fassungen lassen sich im Editor wiederherstellen.
- **Speichern nach langer Pause**: Ist das Sicherheits-Token der offenen Editorseite ungültig, holt der Editor ein neues und speichert nochmals. Ist die Anmeldung abgelaufen, sagt er das; der Inhalt bleibt im Editor, und nach der Anmeldung in einem neuen Tab lässt er sich speichern.
- **Kopf- und Fusszeile** im selben Editor, gelten für alle Seiten.
- **Menüs** mit bis zu drei Ebenen, per Ziehen sortierbar. Entwürfe und Seiten, die der Besucher nicht sehen darf, erscheinen nicht. Auf dem Smartphone ein Knopf mit drei Strichen; zuerst nur die oberste Ebene, Unterseiten klappt ein Pfeil auf.
- **Video** (seit 1.2.0): MP4 aus der Medienverwaltung mit Bedienleiste, optional Vorschaubild, Legende, Breite «Klein»/«Mittel»/«Inhalt», Endlos-Wiedergabe. Spulen funktioniert (Range-Anfragen).
  Seit 1.5.0 auch eingebettet von **YouTube** und **Vimeo**: Link (oder Einbettungscode) ins Feld «Video-Link» einfügen, eine Startzeit im Link gilt, Shorts erscheinen im Hochformat. Ein Link hat Vorrang vor dem MP4. Eingebunden wird die datensparsame Variante (`youtube-nocookie.com`, Vimeo mit `dnt=1`), geladen erst, wenn das Video in die Nähe des sichtbaren Bereichs kommt. Der Besucher ist dabei trotzdem mit dem Anbieter verbunden; das gehört in die Datenschutzerklärung der Website.
- **Liste**: Aufzählung oder nummeriert, seit 1.5.0 mit Unterpunkten auf bis zu vier Ebenen (1 / a / i / 1 bzw. • / ◦ / ▪ / •). Einrücken mit `Tab`, ausrücken mit `Shift+Tab` oder mit den Knöpfen in der Leiste.
- **Tabelle**: optionale Kopfzeile und Beschriftung, Rahmen wählbar (seit 1.5.0): Zeilenlinien (Vorgabe), alle Zellen, nur aussen, aussen und Zeilen, nur unter Kopfzeile, keine.
- **Abstand**: Leerraum in vier Höhen oder Trennlinie, Linienstärke 1–10 px (wählbar seit 1.5.0).
- **Medien**: Bilder (JPEG, PNG, GIF, WebP), seit 1.2.0 auch PDF und MP4. Bilder werden unverändert gespeichert und auf der Website nie über ihre Originalgrösse hinaus vergrössert (bleiben scharf); «Klein», «Mittel» und «Inhalt» sind Höchstbreiten. Für die volle Inhaltsbreite braucht ein Bild also mindestens so viele Pixel (rund 1200–1400 px). Der Typ wird am Inhalt geprüft, nicht an der Endung. Medien, die nur auf geschützten Seiten vorkommen, sind auch nur für berechtigte Benutzer abrufbar.
  PDF und Videos zeigt die Medienverwaltung mit ihrer Adresse (`/media/m_….pdf`); diese Adresse setzt man als Link in einen Text, Button oder Menüeintrag. Ein solcher Link zählt als Verwendung (Zugriff und «Verwendet»).
- **Themes** Klar, Nord, Editorial, Labor und Fabrik (beide seit 1.3.0) plus eigene, abgeleitete Themes (Farben, Schriften, Abstände, eigenes CSS).
  Schriften wählt man aus einer Liste gängiger Systemschriften (mit Vorschau); «Eigene Schrift …» erlaubt jeden anderen Schriftstapel.
  Eine eigene Schrift wie Montserrat erscheint beim Besucher nur, wenn sie dort installiert ist oder per `@font-face` im eigenen CSS geladen wird.
- **Adresse und Suchmaschinen** (Admin → Einstellungen):
  - **Hauptadresse**, z.B. `https://www.beispiel.ch`: Aufrufe über andere Hostnamen leiten per 301 dorthin um (Verwaltung und localhost nicht). Leer = Adresse der Anfrage.
  - **Indexieren** (neue Websites starten gesperrt): an = `index, follow`, `/robots.txt` mit Sitemap-Zeile, `/sitemap.xml`; aus = `noindex`, `robots.txt` sperrt alles, keine Sitemap.
  - **canonical** auf jeder öffentlichen Seite.
  - **Weiterleitungen alter Adressen** (301), eine Zeile je Eintrag «/alt /neu»; Adressen mit `/` am Ende leiten von selbst auf die Fassung ohne `/` um.
- **Website-Icon** (Admin → Einstellungen, seit 1.4.0): quadratisches PNG (180 bis 2048 Pixel, empfohlen 512, höchstens 2 MB), abgelegt als `site-icon.png` im Datenordner. Ausgeliefert als `/site-icon.png` (Browser-Tab), `/apple-touch-icon.png` (Home-Bildschirm iPhone/iPad) und `/site.webmanifest` (Android); ohne Icon gilt `favicon.svg`, die drei Adressen antworten dann mit 404.
- **Besucherstatistik** (Admin → Einstellungen, je Website): Adresse eines Tracker-Skripts (nur `https://`) und Website-Kennung (Buchstaben, Ziffern, `-`). Sind beide gesetzt, laden die öffentlichen Seiten `<script defer src="…" data-site="…">`, nicht aber Vorschau und Verwaltung. Leer = keine Statistik (Standard).
- **Versionsanzeige** (seit 1.4.1): unten in der Seitenleiste der Verwaltung, z.B. «MasCMS 2027 · v1.4.1», aus `<Version>` in `MasCMS2027.csproj`. Nur nach der Anmeldung sichtbar, nicht auf der öffentlichen Website.
- **Benutzer und Rollen** wie in MyCMS2026 (`users.json`, `roles.json`, BCrypt, Sperre nach 5 Fehlversuchen für 15 Minuten, Rate-Limit auf Login und Setup).

Die öffentliche Website braucht kein JavaScript: Menü, Tabs und Akkordeon funktionieren mit HTML und CSS.
Nur Seiten mit Galerie oder Slider laden das kleine `blocks.js`; ohne Skript öffnen Galeriebilder als Datei und der Slider lässt sich wischen und scrollen.
Dazu kommt nur, falls eingestellt, das Skript der Besucherstatistik.

## Daten

Alles liegt in `MasCMS2027\App_Data\` (wird nie publiziert, nicht im Git):

```
App_Data\
  site.json  layout.json  menus.json  media.json  users.json  roles.json  setup-complete
  pages\p_….json          eine Datei je Seite
  uploads\m_….png         Bilder, PDF (.pdf) und Videos (.mp4)
  themes\{id}\theme.json  eigene Themes
  backups\pages\{id}\{revision}.json   frühere Fassungen (die letzten 50)
  backups\layout\…        frühere Kopf-/Fusszeilen
  backups\deleted\…       gelöschte Seiten
  DataProtection-Keys\    Schlüssel für Anmelde-Cookies
```

Ein anderer Ort ist über `MasCMS:DataPath` möglich (appsettings oder Umgebungsvariable `MasCMS__DataPath`), z.B. ausserhalb des App-Ordners auf dem Server.

**Neu einrichten:** `App_Data` leeren (bzw. `setup-complete` und `users.json` entfernen), dann erscheint die Ersteinrichtung wieder.

PDF und MP4 gehören seit 1.2.0 in die Medienverwaltung (also zu den Inhalten in `App_Data`). `MasCMS2027\wwwroot\files\` (nicht im Git) bleibt nur für ältere Instanzen, die Dateien dort abgelegt haben.

## Deployment (IIS)

1. `MasCMS2027` veröffentlichen (Visual Studio «Veröffentlichen» in einen Ordner, oder `dotnet publish MasCMS2027 -c Release -o <Ordner>`).
   Der Publish-Ordner enthält nie `App_Data` – ein Update überschreibt also keine Inhalte. Er gehört nicht ins Repo.
2. Auf dem Server eine IIS-Anwendung (oder Site) mit eigenem App-Pool anlegen, «Kein verwalteter Code».
3. Dem App-Pool Schreibrechte (Ändern) auf `App_Data` geben.
4. Beim ersten Aufruf erscheint die Ersteinrichtung. Es gibt kein Standardpasswort.

Unterpfad: Unter IIS ist nichts einzutragen, das ASP.NET Core Module übergibt den Pfad der IIS-Anwendung (z.B. `/cms`) selbst.
`PathBase` in den appsettings braucht es nur ohne IIS (Kestrel hinter einem Reverse-Proxy).
Wartung: `_app_offline.htm` in `app_offline.htm` umbenennen.

## Releases

Fertige Versionen stehen als ZIP unter [GitHub Releases](https://github.com/mallemann/MasCMS2027/releases) (aktuell v1.5.1).
Neue Version: `<Version>` in `MasCMS2027/MasCMS2027.csproj` erhöhen, committen, pushen, dann auf GitHub ein Release mit Tag `v<Version>` veröffentlichen.
Der Workflow `.github/workflows/release.yml` baut das ZIP aus genau diesem Tag, bricht ab, wenn Tag und `<Version>` nicht übereinstimmen, und hängt ZIP und SHA256-Prüfsumme an.

## Weitere Doku

- `docs\MasCMS-Benutzerhandbuch.pdf` (und `.docx` zum Anpassen) – Benutzerhandbuch für Administratoren einer Website: Seiten, Seiteneditor, Menüs, Medien, Themes, Einstellungen, Benutzer und Rollen. Die Bilder zeigen die mitgelieferte Beispielwebsite «Bergatelier».
- `docs\architektur.md` – Aufbau, Request-Lauf, Sicherheit
- `docs\eigenen-blocktyp-schreiben.md`
- `docs\eigenes-theme-anlegen.md`
- `docs\integration-mycms2026.md` – Notizen zur Einbindung des Pagebuilders in eine bestehende App (MyCMS2026)

## Lizenz

MIT – siehe `LICENSE`. Verwendete Bibliotheken: BCrypt.Net-Next, HtmlSanitizer, Bootstrap, Bootstrap Icons, jQuery und Summernote (alle MIT).
