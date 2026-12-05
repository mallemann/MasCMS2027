# Eigenes Theme anlegen

## In der Oberfläche

**Themes → Ableiten** bei einem mitgelieferten Theme. Farben, Schriften und Abstände einstellen, optional eigenes CSS. Das Theme liegt dann unter `App_Data\themes\{id}\theme.json` und lässt sich unter **Themes** aktivieren.

Jeder Wert wird beim Speichern geprüft. Ungültiges wird durch den Wert des Basis-Themes ersetzt:

| Art | Erlaubt | Beispiele |
|---|---|---|
| Farbe | `#rgb`, `#rrggbb` | `#1f6a4a` |
| Schrift | Buchstaben, Ziffern, Leerzeichen, Komma, Anführungszeichen, Bindestrich | `Georgia, serif` |
| Grösse | Zahl + `px`, `rem`, `em`, `%` | `18px`, `1.2rem` |
| Zahl | Dezimalzahl | `1.6` |
| Auswahl | feste Werte | Schatten: `none`, `soft`, `sharp` |

## Variablen

`wwwroot\css\site.css` beschreibt das Gerüst der Website und liest nur CSS-Variablen:

`--color-bg`, `--color-surface`, `--color-text`, `--color-muted`, `--color-accent`, `--color-accent-contrast`, `--color-border`, `--color-header`, `--color-footer`, `--color-footer-text`, `--font-body`, `--font-heading`, `--font-size`, `--line-height`, `--heading-style`, `--content-width`, `--radius`, `--space`, `--nav-tracking`, `--nav-transform`, `--shadow`.

## Neues mitgeliefertes Theme

Ordner `MasCMS2027\Themes\{id}\` mit:

- `theme.json` – `id`, `name`, `description`, `variables` (alle Schlüssel oben),
- `style.css` – kurze Eigenheiten (z.B. Wortmarke, Buttons), wird nach den Variablen angehängt.

Die Dateien werden beim Build/Publish mitkopiert. Das neue Theme erscheint automatisch in der Liste.

## Reihenfolge in /theme.css

1. `:root { … }` mit den Variablen (aufgelöst: Basis-Theme + eigene Werte)
2. `style.css` des Basis-Themes
3. eigenes CSS des Themes
4. zusätzliches CSS aus **Einstellungen**
