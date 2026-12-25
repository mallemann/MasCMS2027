🇩🇪 [Deutsch](README.md) | 🇬🇧 **English**

# MasCMS 2027

Lightweight content management system with a **block-based page builder**, built with ASP.NET Core 10 (Razor Pages).
On a Windows server running IIS it needs the ASP.NET Core 10 Hosting Bundle.

Pages are built from blocks that you arrange, nest and configure in the browser by drag and drop.
All content is stored in JSON files; there is no database.

The user interface is in German.

## Projects in the solution

| Project | Contents |
|---|---|
| `MasCMS.PageBuilder` | Razor Class Library: block model, 16 block types, validation (`BlockTree`), rendering as Razor partials, editor (`editor.js`, `editor.css`), website script for gallery and slider (`blocks.js`). Knows nothing about pages or users. |
| `MasCMS2027` | The web app: setup, login, users and roles, pages, header and footer, menus, media, themes, public website. |
| `MasCMS.Tests` | xUnit tests (block validation, pages with revisions, menus, themes, media, visibility, demo content). |

The split into two projects is intentional: another ASP.NET Core app can reference `MasCMS.PageBuilder` without taking over the rest (example: `docs\integration-mycms2026.md`, German).

## Running in Visual Studio 2026

1. Open `MasCMS2027.sln`.
2. Set `MasCMS2027` as the startup project (if it isn't already) and start it (F5). Address: `https://localhost:50912`.
3. On first launch the **initial setup** appears: website name, administrator account (password at least 10 characters), optionally the sample website «Bergatelier».
4. After that you go straight to the administration at `/Admin`.

Tests: Test Explorer → "Run All", or `dotnet test` in the solution folder.

## What's included

- **Pages** with title, slug, meta description, draft/published, home page and **visibility per page** (public or a role).
- **Page builder** in the look of the website (WYSIWYG): drag blocks from the palette or click them, insert with «+» between two blocks, nest them in rows, tabs and accordions.
  Blocks can also stand outside of rows.
- **Rows** with 1–6 columns, widths in percent (e.g. 40 / 20 / 20 / 20). Set via presets, %-fields in the toolbar or by dragging the divider between two columns; the total always stays 100 %, every column has at least 5 %. On tablet or mobile the columns stack (configurable).
  Editing happens **directly in the block** (pencil or double-click): text with Summernote, table cells with «+»/«×» for rows and columns, lists with `Enter`, headings, captions and tabs are typed in place. Secondary settings (level, alignment, link, image …) are in a toolbar above the open block; `Esc`, «Fertig» (Done) or a click outside closes it.
  `Ctrl+Z` / `Ctrl+Y` (or the arrows at the top) undo up to 100 steps. Preview in desktop, tablet and mobile width without saving. `Ctrl+S` saves.
- **Blocks**: heading, text (Summernote), image, gallery, slider, video, button, list, table, spacer, HTML, row, tabs, accordion, menu, login.
- **Gallery**: images in a grid with 2–6 columns (tablet at most 3, mobile 2), format (fixed and cropped, or «Original»), captions, lightbox for browsing (arrows, keyboard, swipe).
- **Slider**: images to browse through in their original format (default, nothing cropped) or in a fixed format (16:9, 21:9, 3:2, 4:3, square), with arrows, dots and captions, optional automatic advance (3–15 s, pauses on mouse/focus, disabled with "reduce motion").
  Images for gallery and slider are chosen in the block with «+ Bilder» (add images, multiple selection), order by dragging, alt text and caption per image.
- **HTML**: custom HTML with CSS (applies only to this block) and JavaScript (runs on the website and in the preview, not in the editor). Unfiltered, for administrators only.
- **Revisions**: every save increases the revision, the previous one goes to `App_Data\backups\pages\{id}\`. If someone else has saved in the meantime, you get a conflict (409) instead of a silent overwrite. Earlier revisions can be restored in the editor.
- **Saving after a long break**: if the security token of the open editor page is no longer valid, the editor fetches a new one and saves again. If the sign-in has expired, it says so; the content stays in the editor and can be saved after signing in from a new tab.
- **Header and footer** in the same editor, applied to all pages.
- **Menus** with up to three levels, sortable by dragging. Drafts and pages the visitor is not allowed to see do not appear. On smartphones a hamburger button; at first only the top level, an arrow expands sub-pages.
- **Video** (since 1.2.0): MP4 from the media library with player controls, optional poster image, caption, width «Klein»/«Mittel»/«Inhalt», loop. Seeking works (range requests).
  Since 1.5.0 also embedded from **YouTube** and **Vimeo**: paste the link (or embed code) into the field «Video-Link»; a start time in the link is respected, Shorts are shown in portrait format. A link takes precedence over the MP4. The privacy-friendly variant is used (`youtube-nocookie.com`, Vimeo with `dnt=1`), loaded only when the video gets close to the visible area. The visitor is still connected to the provider, which belongs in the website's privacy policy.
- **List**: bulleted or numbered, since 1.5.0 with sub-items on up to four levels (1 / a / i / 1 or • / ◦ / ▪ / •). Indent with `Tab`, outdent with `Shift+Tab` or with the buttons in the toolbar.
- **Table**: optional header row and caption, selectable borders (since 1.5.0): row lines (default), all cells, outside only, outside and rows, below the header only, none.
- **Spacer**: white space in four heights or a divider line, line width 1–10 px (selectable since 1.5.0).
- **Media**: images (JPEG, PNG, GIF, WebP), since 1.2.0 also PDF and MP4. Images are stored unchanged and are never scaled up beyond their original size on the website (they stay sharp); «Klein», «Mittel» and «Inhalt» (small, medium, content) are maximum widths. So for the full content width an image needs at least that many pixels (around 1200–1400 px). The type is checked by content, not by file extension. Media that only appear on protected pages can only be retrieved by authorized users.
  The media library shows PDFs and videos with their address (`/media/m_….pdf`); use that address as a link in a text, button or menu item. Such a link counts as usage (access and «Verwendet»).
- **Themes** Klar, Nord, Editorial, Labor and Fabrik (both since 1.3.0) plus custom, derived themes (colors, fonts, spacing, custom CSS).
  Fonts are chosen from a list of common system fonts (with preview); «Eigene Schrift …» (custom font) allows any other font stack.
  A custom font such as Montserrat only appears for the visitor if it is installed there or loaded via `@font-face` in the custom CSS.
- **Address and search engines** (Admin → Einstellungen / Settings):
  - **Primary address**, e.g. `https://www.example.com`: requests via other host names are redirected there with 301 (not the administration and localhost). Empty = address of the request.
  - **Indexing** (new websites start blocked): on = `index, follow`, `/robots.txt` with sitemap line, `/sitemap.xml`; off = `noindex`, `robots.txt` blocks everything, no sitemap.
  - **canonical** on every public page.
  - **Redirects of old addresses** (301), one line per entry "/old /new"; addresses ending in `/` automatically redirect to the version without `/`.
- **Website icon** (Admin → Einstellungen / Settings, since 1.4.0): square PNG (180 to 2048 pixels, 512 recommended, at most 2 MB), stored as `site-icon.png` in the data folder. Served as `/site-icon.png` (browser tab), `/apple-touch-icon.png` (iPhone/iPad home screen) and `/site.webmanifest` (Android); without an icon `favicon.svg` applies and the three addresses answer 404.
- **Visitor statistics** (Admin → Einstellungen / Settings, per website): address of a tracker script (`https://` only) and site ID (letters, digits, `-`). If both are set, the public pages load `<script defer src="…" data-site="…">`, but preview and administration do not. Empty = no statistics (default).
- **Version display** (since 1.4.1): at the bottom of the administration sidebar, e.g. «MasCMS 2027 · v1.4.1», from `<Version>` in `MasCMS2027.csproj`. Only visible after login, not on the public website.
- **Users and roles** as in MyCMS2026 (`users.json`, `roles.json`, BCrypt, lockout for 15 minutes after 5 failed attempts, rate limit on login and setup).

The public website needs no JavaScript: menu, tabs and accordion work with HTML and CSS.
Only pages with a gallery or slider load the small `blocks.js`; without the script, gallery images open as a file and the slider can be swiped and scrolled.
The only other addition, if configured, is the visitor statistics script.

## Data

Everything is stored in `MasCMS2027\App_Data\` (never published, not in Git):

```
App_Data\
  site.json  layout.json  menus.json  media.json  users.json  roles.json  setup-complete
  pages\p_….json          one file per page
  uploads\m_….png         images, PDF (.pdf) and videos (.mp4)
  themes\{id}\theme.json  custom themes
  backups\pages\{id}\{revision}.json   earlier revisions (the last 50)
  backups\layout\…        earlier headers/footers
  backups\deleted\…       deleted pages
  DataProtection-Keys\    keys for login cookies
```

A different location is possible via `MasCMS:DataPath` (appsettings or environment variable `MasCMS__DataPath`), e.g. outside the app folder on the server.

**Set up again:** empty `App_Data` (or remove `setup-complete` and `users.json`), then the initial setup appears again.

Since 1.2.0, PDF and MP4 belong in the media library (i.e. with the content in `App_Data`). `MasCMS2027\wwwroot\files\` (not in Git) only remains for older instances that stored files there.

## Deployment (IIS)

1. Publish `MasCMS2027` (Visual Studio "Publish" to a folder, or `dotnet publish MasCMS2027 -c Release -o <folder>`).
   The publish folder never contains `App_Data` – so an update never overwrites content. It does not belong in the repo.
2. On the server, create an IIS application (or site) with its own app pool, "No Managed Code".
3. Give the app pool write permission (Modify) on `App_Data`.
4. On first access the initial setup appears. There is no default password.

Sub-path: under IIS nothing needs to be configured, the ASP.NET Core Module passes the path of the IIS application (e.g. `/cms`) itself.
`PathBase` in the appsettings is only needed without IIS (Kestrel behind a reverse proxy).
Maintenance: rename `_app_offline.htm` to `app_offline.htm`.

## Releases

Finished versions are available as ZIP under [GitHub Releases](https://github.com/mallemann/MasCMS2027/releases) (currently v1.5.1).
New version: increase `<Version>` in `MasCMS2027/MasCMS2027.csproj`, commit, push, then publish a release on GitHub with tag `v<Version>`.
The workflow `.github/workflows/release.yml` builds the ZIP from exactly this tag, aborts if tag and `<Version>` do not match, and attaches the ZIP and a SHA256 checksum.

## Further documentation (German)

- `docs\MasCMS-Benutzerhandbuch.pdf` (and `.docx` for adapting it) – user manual for website administrators: pages, page editor, menus, media, themes, settings, users and roles. The screenshots show the bundled example website «Bergatelier».
- `docs\architektur.md` – structure, request flow, security
- `docs\eigenen-blocktyp-schreiben.md` – writing your own block type
- `docs\eigenes-theme-anlegen.md` – creating your own theme
- `docs\integration-mycms2026.md` – notes on integrating the page builder into an existing app (MyCMS2026)

## License

MIT – see `LICENSE`. Libraries used: BCrypt.Net-Next, HtmlSanitizer, Bootstrap, Bootstrap Icons, jQuery and Summernote (all MIT).
