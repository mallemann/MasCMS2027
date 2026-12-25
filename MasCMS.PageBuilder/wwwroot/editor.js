/*
 * MasCMS Pagebuilder – Editor
 *
 * Die Arbeitsfläche zeigt die Blöcke im Look der Website (gleiche CSS-Klassen wie die
 * Razor-Partials, Theme-CSS auf .mpb-canvas beschränkt). Bearbeitet wird direkt im Block:
 * Stift oder Doppelklick öffnet den Block, Nebeneinstellungen stehen in einer Leiste
 * darüber. «+» zwischen den Blöcken fügt an genau dieser Stelle ein. Ctrl+Z/Ctrl+Y nehmen
 * Änderungen zurück. Der Server bleibt die Quelle der Wahrheit: Speichern liefert den
 * geprüften Baum zurück.
 * Rows: Breiten in % (Vorlage, Felder, Trenner ziehen). Galerie/Slider: Medienauswahl mit
 * Mehrfachauswahl, Reihenfolge per Ziehen. HTML-Block: Reiter HTML/CSS/JS, Skripte laufen hier nicht.
 */
(function () {
  'use strict';

  var configNode = document.getElementById('mpb-config');
  if (!configNode) return;

  var cfg = JSON.parse(configNode.textContent);
  var tokenInput = document.querySelector('#mpb-token input[name="__RequestVerificationToken"]');
  var csrf = tokenInput ? tokenInput.value : '';

  var state = {
    blocks: cfg.blocks || [],
    revision: cfg.revision || 1,
    dirty: false,
    preview: false,
    editing: null,   // Id des offenen Blocks
    tabs: {},        // aktiver Reiter je Tabs-Block (nur Anzeige)
    codeTab: {},     // HTML-Block: offener Reiter (html, css, js)
    imgSel: {}       // Galerie/Slider: gewähltes Bild (beim Slider auch das sichtbare)
  };
  var history = { undo: [], redo: [], lastKey: null, lastTime: 0 };
  var HISTORY_MAX = 100;

  var canvas = document.getElementById('mpb-canvas');
  var status = document.getElementById('mpb-status');
  var frame = document.getElementById('mpb-preview');
  var stage = document.getElementById('mpb-stage-frame');
  var previewButton = document.getElementById('mpb-toggle-preview');
  var undoButton = document.getElementById('mpb-undo');
  var redoButton = document.getElementById('mpb-redo');
  var popover = null;
  var drag = null;

  var hasSummernote = !!(window.jQuery && window.jQuery.fn && window.jQuery.fn.summernote);

  // Felder, die direkt im Block bearbeitet werden. Alle übrigen Felder stehen in der Leiste.
  var INLINE = {
    heading: ['text'],
    text: ['html'],
    'raw-html': ['html', 'css', 'js'],
    gallery: ['images'],
    slider: ['images'],
    list: ['items'],
    table: ['rows', 'caption'],
    button: ['label'],
    image: ['caption', 'alt'],
    video: ['caption'],
    tabs: ['labels'],
    accordion: ['titles']
  };
  // Feldarten, die nicht in die schmale Leiste passen: kommen bei fremden Blocktypen in ein Formular im Block.
  var COMPLEX = ['textarea', 'raw', 'html', 'strings', 'listitems', 'table', 'images'];
  var MAX_LIST_LEVEL = 3;
  var MAX_IMAGES = 60;
  var MIN_WIDTH = 5;

  // Vorlagen für die Spaltenbreiten einer Row, je Anzahl Spalten.
  var WIDTH_PRESETS = {
    1: [[100]],
    2: [[50, 50], [33, 67], [67, 33], [25, 75], [75, 25]],
    3: [[34, 33, 33], [50, 25, 25], [25, 50, 25], [25, 25, 50], [20, 60, 20]],
    4: [[25, 25, 25, 25], [40, 20, 20, 20], [20, 20, 20, 40], [30, 20, 20, 30]],
    5: [[20, 20, 20, 20, 20], [40, 15, 15, 15, 15], [15, 15, 40, 15, 15]],
    6: [[17, 17, 17, 17, 16, 16], [25, 15, 15, 15, 15, 15]]
  };

  // ── Hilfen ────────────────────────────────────────────────────────────────

  function typeDef(id) {
    return (cfg.types || []).find(function (type) { return type.id === id; });
  }

  function uid() {
    var bytes = new Uint8Array(6);
    if (window.crypto && crypto.getRandomValues) {
      crypto.getRandomValues(bytes);
    } else {
      for (var i = 0; i < bytes.length; i++) bytes[i] = Math.floor(Math.random() * 256);
    }
    return 'b_' + Array.from(bytes).map(function (b) { return b.toString(16).padStart(2, '0'); }).join('');
  }

  function esc(value) {
    return String(value == null ? '' : value)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function clone(value) {
    return JSON.parse(JSON.stringify(value));
  }

  function oneOf(value, allowed, fallback) {
    return allowed.indexOf(String(value)) >= 0 ? String(value) : fallback;
  }

  function alignClass(value) {
    return 'align-' + oneOf(value, ['left', 'center', 'right'], 'left');
  }

  function setStatus(text, kind) {
    status.textContent = text || '';
    status.className = 'mpb-status' + (kind ? ' is-' + kind : '');
  }

  function markDirty() {
    state.dirty = true;
    setStatus('Ungespeicherte Änderungen.', 'dirty');
  }

  function isEditableTarget(el) {
    if (!el) return false;
    if (el.isContentEditable) return true;
    var tag = el.tagName;
    return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT';
  }

  function inlineFields(def) {
    return INLINE[def.id] || [];
  }

  function hasSettings(def) {
    return !!(def && (def.fields || []).length);
  }

  // ── Baum ──────────────────────────────────────────────────────────────────

  function slotCount(block) {
    var def = typeDef(block.type);
    if (!def || !def.container) return 0;
    if (def.slotSource === 'columns') {
      var n = parseInt(block.settings.columns || '2', 10);
      return Math.max(1, Math.min(6, n || 2));
    }
    var list = block.settings[def.slotSource] || [];
    return Math.max(1, Math.min(12, list.length || 1));
  }

  function syncSlots(block) {
    var def = typeDef(block.type);
    if (!def || !def.container) {
      delete block.slots;
      return;
    }
    var count = slotCount(block);
    block.slots = block.slots || [];
    while (block.slots.length < count) block.slots.push([]);
    if (block.slots.length > count) {
      // Blöcke wegfallender Slots nicht verlieren: in den letzten verbleibenden Slot übernehmen.
      // (Tabs und Akkordeon entfernen ihren Slot vorher selbst.)
      var extra = block.slots.splice(count);
      extra.forEach(function (slot) { block.slots[count - 1].push.apply(block.slots[count - 1], slot); });
    }
  }

  // ── Spaltenbreiten (gleiche Regeln wie ColumnWidths.cs) ──────────────────

  function equalWidths(n) {
    var result = [];
    for (var i = 0; i < n; i++) result.push(Math.floor(100 / n) + (i < 100 % n ? 1 : 0));
    return result;
  }

  function sum(list) {
    return list.reduce(function (a, b) { return a + b; }, 0);
  }

  function normalizeWidths(values, n) {
    if (!Array.isArray(values) || values.length !== n) return equalWidths(n);
    var w = values.map(function (v) { return Math.round(Number(v)); });
    if (w.some(function (v) { return !(v > 0); })) return equalWidths(n);
    if (n === 1) return [100];
    var max = 100 - MIN_WIDTH * (n - 1);
    w = w.map(function (v) { return Math.max(MIN_WIDTH, Math.min(max, v)); });
    var total = sum(w);
    if (total !== 100) w = w.map(function (v) { return Math.max(MIN_WIDTH, Math.round(v * 100 / total)); });
    return fixRest(w, -1);
  }

  /** Rundungsrest ausgleichen, ohne Spalte «keep» anzutasten: zuerst an der letzten, sonst an der nächsten davor. */
  function fixRest(w, keep) {
    var n = w.length;
    var max = 100 - MIN_WIDTH * (n - 1);
    var guard = 0;
    while (sum(w) !== 100 && guard++ < 50) {
      var diff = 100 - sum(w);
      var target = -1;
      for (var i = n - 1; i >= 0; i--) {
        if (i === keep) continue;
        if (diff > 0 ? w[i] < max : w[i] > MIN_WIDTH) { target = i; break; }
      }
      if (target < 0) return equalWidths(n);
      var room = diff > 0 ? max - w[target] : w[target] - MIN_WIDTH;
      w[target] += Math.sign(diff) * Math.min(Math.abs(diff), room);
    }
    return sum(w) === 100 ? w : equalWidths(n);
  }

  /** Eine Spalte auf «value» % setzen, die übrigen anteilig anpassen. */
  function setWidth(widths, index, value) {
    var n = widths.length;
    if (n === 1) return [100];
    var max = 100 - MIN_WIDTH * (n - 1);
    var v = Math.max(MIN_WIDTH, Math.min(max, Math.round(Number(value) || 0)));
    var others = 0;
    widths.forEach(function (w, i) { if (i !== index) others += w; });
    var rest = 100 - v;
    var result = widths.map(function (w, i) {
      if (i === index) return v;
      return Math.max(MIN_WIDTH, Math.round(others ? w * rest / others : rest / (n - 1)));
    });
    return fixRest(result, index);
  }

  function columnWidths(block) {
    var n = (block.slots || []).length || 1;
    return normalizeWidths(block.settings.widths, n);
  }

  function gridTemplate(widths) {
    return widths.map(function (w) { return 'minmax(0, ' + w + 'fr)'; }).join(' ');
  }

  function createBlock(typeId) {
    var def = typeDef(typeId);
    var block = { id: uid(), type: typeId, settings: clone(def.defaults || {}) };
    syncSlots(block);
    return block;
  }

  function locate(blocks, id, parentId, slot) {
    for (var i = 0; i < blocks.length; i++) {
      if (blocks[i].id === id) {
        return { list: blocks, index: i, parentId: parentId || '', slot: slot || 0 };
      }
      var slots = blocks[i].slots || [];
      for (var s = 0; s < slots.length; s++) {
        var found = locate(slots[s], id, blocks[i].id, s);
        if (found) return found;
      }
    }
    return null;
  }

  function findBlock(id) {
    var loc = id ? locate(state.blocks, id, '', 0) : null;
    return loc ? loc.list[loc.index] : null;
  }

  function listFor(parentId, slot) {
    if (!parentId) return state.blocks;
    var block = findBlock(parentId);
    if (!block) return state.blocks;
    syncSlots(block);
    return block.slots[slot];
  }

  function contains(block, id) {
    if (!block) return false;
    if (block.id === id) return true;
    var slots = block.slots || [];
    for (var s = 0; s < slots.length; s++) {
      for (var i = 0; i < slots[s].length; i++) {
        if (contains(slots[s][i], id)) return true;
      }
    }
    return false;
  }

  function rekey(block) {
    block.id = uid();
    (block.slots || []).forEach(function (slot) { slot.forEach(rekey); });
  }

  // ── Rückgängig / Wiederholen ──────────────────────────────────────────────

  function snapshot() {
    return JSON.stringify(state.blocks);
  }

  /*
   * Vor jeder Änderung aufrufen. Tippen im selben Feld wird zusammengefasst:
   * gleicher Schlüssel innerhalb von 1,5 Sekunden ergibt keinen neuen Schritt.
   */
  function checkpoint(key) {
    var now = Date.now();
    if (key && key === history.lastKey && now - history.lastTime < 1500) {
      history.lastTime = now;
      return;
    }
    history.undo.push(snapshot());
    if (history.undo.length > HISTORY_MAX) history.undo.shift();
    history.redo = [];
    history.lastKey = key || null;
    history.lastTime = now;
    updateHistoryButtons();
  }

  function restoreFrom(from, to) {
    if (!from.length) return;
    to.push(snapshot());
    state.blocks = JSON.parse(from.pop());
    history.lastKey = null;
    if (state.editing && !findBlock(state.editing)) state.editing = null;
    markDirty();
    render();
  }

  function undo() { restoreFrom(history.undo, history.redo); }
  function redo() { restoreFrom(history.redo, history.undo); }

  function updateHistoryButtons() {
    if (undoButton) undoButton.disabled = history.undo.length === 0;
    if (redoButton) redoButton.disabled = history.redo.length === 0;
  }

  // ── Darstellung der Blöcke (gleiche Klassen wie die Razor-Partials) ──────

  function gap(parentId, slot, index) {
    return '<div class="mpb-drop-gap" data-parent="' + esc(parentId) + '" data-slot="' + slot + '" data-index="' + index + '">' +
      '<button type="button" class="mpb-insert" data-insert title="Block hier einfügen" aria-label="Block hier einfügen">+</button></div>';
  }

  function renderList(blocks, parentId, slot) {
    var html = '<div class="mpb-slot' + (blocks.length ? '' : ' is-empty') + '">';
    html += gap(parentId, slot, 0);
    if (!blocks.length) html += '<p class="mpb-slot-empty">Block hierher ziehen oder <b>+</b> klicken</p>';
    blocks.forEach(function (block, index) {
      html += renderBlock(block);
      html += gap(parentId, slot, index + 1);
    });
    return html + '</div>';
  }

  function renderBlock(block) {
    var def = typeDef(block.type) || { id: block.type, label: block.type, icon: 'question-circle', fields: [] };
    var editing = state.editing === block.id;
    var cls = 'mpb-block' + (editing ? ' is-editing' : '') + (def.container ? ' is-container' : '');
    var html = '<div class="' + cls + '" data-block-id="' + esc(block.id) + '" data-type="' + esc(block.type) + '">';
    html += editing ? editBar(block, def) : tools(block, def);
    html += body(block, def, editing);
    if (editing) html += extraPanel(block, def);
    return html + '</div>';
  }

  function tools(block, def) {
    var id = esc(block.id);
    return '<div class="mpb-tools">' +
      '<span class="mpb-tools-label"><i class="bi bi-' + esc(def.icon) + '"></i>' + esc(def.label) + '</span>' +
      '<button type="button" class="mpb-grip" data-drag="move" data-id="' + id + '" title="Ziehen zum Verschieben" aria-label="Verschieben"><i class="bi bi-grip-vertical"></i></button>' +
      (hasSettings(def) ? '<button type="button" data-action="edit" data-id="' + id + '" title="Bearbeiten (Doppelklick)"><i class="bi bi-pencil"></i></button>' : '') +
      '<button type="button" data-action="up" data-id="' + id + '" title="Nach oben"><i class="bi bi-arrow-up"></i></button>' +
      '<button type="button" data-action="down" data-id="' + id + '" title="Nach unten"><i class="bi bi-arrow-down"></i></button>' +
      '<button type="button" data-action="duplicate" data-id="' + id + '" title="Duplizieren"><i class="bi bi-copy"></i></button>' +
      '<button type="button" data-action="delete" data-id="' + id + '" title="Löschen" class="is-danger"><i class="bi bi-trash"></i></button>' +
      '</div>';
  }

  function placeholder(icon, text) {
    return '<div class="mpb-placeholder"><i class="bi bi-' + icon + '"></i> ' + esc(text) + '</div>';
  }

  function ce(edit, extra) {
    // Attribute für ein direkt bearbeitbares Element
    return ' contenteditable="true" spellcheck="true" data-edit="' + edit + '"' + (extra || '');
  }

  function body(block, def, editing) {
    var s = block.settings || {};
    switch (block.type) {
      case 'heading': {
        var level = oneOf(s.level, ['1', '2', '3', '4'], '2');
        return '<h' + level + ' class="block block-heading ' + alignClass(s.align) + '"' +
          (editing ? ce('text', ' data-placeholder="Überschrift …"') : '') + '>' + esc(s.text || '') + '</h' + level + '>';
      }
      case 'text':
        if (editing && hasSummernote) {
          return '<div class="block block-text mpb-text-edit"><textarea class="mpb-summernote">' + esc(s.html || '') + '</textarea></div>';
        }
        return '<div class="block block-text"' + (editing ? ce('html') : '') + '>' + (s.html || '') + '</div>';
      case 'raw-html':
        return rawBody(block, s, editing);
      case 'gallery':
        return galleryBody(block, s, editing);
      case 'slider':
        return sliderBody(block, s, editing);
      case 'image':
        return imageBody(block, s, editing);
      case 'video':
        return videoBody(block, s, editing);
      case 'button': {
        var variant = oneOf(s.variant, ['primary', 'secondary', 'ghost'], 'primary');
        return '<div class="block block-button ' + alignClass(s.align) + '"><a class="btn btn-' + variant + '" role="button"' +
          (editing ? ce('label', ' data-placeholder="Beschriftung"') : '') + '>' + esc(s.label || '') + '</a></div>';
      }
      case 'list': {
        var tag = s.ordered ? 'ol' : 'ul';
        var items = (s.items || []).length ? s.items : (editing ? [''] : []);
        if (!items.length) return placeholder('list-ul', 'Leere Liste');
        return editing ? listEdit(items, tag) : listView(items, tag);
      }
      case 'table':
        return editing ? tableEdit(s) : tableView(s);
      case 'spacer': {
        var size = oneOf(s.size, ['sm', 'md', 'lg', 'xl'], 'md');
        return s.line
          ? '<hr class="block block-spacer size-' + size + ' has-line" style="border-top-width: ' + (parseInt(s.lineWidth, 10) || 1) + 'px">'
          : '<div class="block block-spacer size-' + size + ' mpb-spacer-visible" aria-hidden="true"></div>';
      }
      case 'menu': {
        var field = (def.fields || []).find(function (f) { return f.name === 'menuId'; }) || { options: [] };
        var menu = (field.options || []).find(function (o) { return o.id === s.menuId; });
        var variantNav = oneOf(s.variant, ['horizontal', 'vertical'], 'horizontal');
        return '<nav class="block block-menu nav nav-' + variantNav + ' mpb-menu-preview"><ul class="nav-list"><li><a role="link">' +
          '<i class="bi bi-menu-button-wide"></i> ' + esc(menu ? 'Menü «' + menu.name + '»' : 'Kein Menü gewählt') + '</a></li></ul></nav>';
      }
      case 'account':
        return '<div class="block block-account"><nav class="account-nav"><span class="account-link">Anmelden</span></nav></div>';
      case 'columns':
        return columnsBody(block, s, editing);
      case 'tabs':
        return tabsBody(block, s, editing);
      case 'accordion':
        return accordionBody(block, s, editing);
      default:
        return placeholder(def.icon || 'square', def.label || block.type);
    }
  }

  // Row: Grid mit Breiten in %, im Bearbeiten-Modus mit Prozentanzeige und Trennern zum Ziehen.
  function columnsBody(block, s, editing) {
    var slots = block.slots || [];
    var n = Math.max(1, Math.min(6, slots.length || 1));
    var widths = columnWidths(block);
    var cls = 'block block-columns columns-' + n + ' gap-' + oneOf(s.gap, ['sm', 'md', 'lg'], 'md') +
      ' stack-' + oneOf(s.stack, ['tablet', 'mobile', 'never'], 'tablet') + (editing ? ' mpb-row-edit' : '');
    return '<div class="' + cls + '" style="--cols: ' + gridTemplate(widths) + '">' + slots.map(function (slot, i) {
      return '<div class="column mpb-column">' +
        (editing ? '<span class="mpb-col-width" data-col-label="' + i + '">' + widths[i] + ' %</span>' : '') +
        renderList(slot, block.id, i) +
        (editing && i < n - 1 ? '<span class="mpb-col-resize" data-resize="' + i + '" title="Ziehen ändert die Breite"></span>' : '') +
        '</div>';
    }).join('') + '</div>';
  }

  /** Breiten ohne Neuzeichnen anzeigen (beim Ziehen und Tippen, damit Fokus und Zeiger bleiben). */
  function showWidthsLive(blockEl, widths) {
    var grid = blockEl.querySelector(':scope > .block-columns');
    if (grid) grid.style.setProperty('--cols', gridTemplate(widths));
    widths.forEach(function (w, i) {
      var label = blockEl.querySelector(':scope > .block-columns > .column > [data-col-label="' + i + '"]');
      if (label) label.textContent = w + ' %';
      var input = blockEl.querySelector(':scope > .mpb-edit-bar [data-width-index="' + i + '"]');
      if (input && Number(input.value) !== w) input.value = w;
    });
    var preset = blockEl.querySelector(':scope > .mpb-edit-bar [data-widths-preset]');
    if (preset) {
      preset.value = widths.join(',');
      if (preset.selectedIndex < 0) preset.value = '';
    }
  }

  // HTML-Block: Reiter HTML / CSS / JavaScript, darunter die Vorschau (ohne Skripte).
  function rawBody(block, s, editing) {
    if (!editing) {
      var preview = rawPreview(block);
      if (preview) return preview;
      return placeholder('code-slash', 'HTML' + ((s.js || '').trim() ? ' · nur JavaScript' : ' (leer)'));
    }
    var tab = oneOf(state.codeTab[block.id], ['html', 'css', 'js'], 'html');
    var labels = { html: 'HTML', css: 'CSS', js: 'JavaScript' };
    var hints = {
      html: 'Ungefiltert, wie geschrieben.',
      css: 'Gilt nur für diesen Block.',
      js: 'Läuft auf der Website und in der Vorschau, nicht im Editor.'
    };
    var samples = { html: '<div class="box">…</div>', css: '.box { padding: 1rem; }', js: 'const block = document.currentScript.parentElement;' };
    var html = '<div class="mpb-code-box"><div class="mpb-code-tabs" role="tablist">';
    ['html', 'css', 'js'].forEach(function (key) {
      var filled = (s[key] || '').trim().length > 0;
      html += '<button type="button" role="tab" data-code-tab="' + key + '" aria-selected="' + (key === tab) + '"' +
        (key === tab ? ' class="is-active"' : '') + '>' + labels[key] + (filled ? '<span class="mpb-dot" title="enthält Code"></span>' : '') + '</button>';
    });
    html += '<span class="mpb-code-hint">' + hints[tab] + '</span></div>';
    html += '<textarea class="mpb-code" data-edit="raw" data-key="' + tab + '" rows="10" spellcheck="false" placeholder="' +
      esc(samples[tab]) + '">' + esc(s[tab] || '') + '</textarea></div>';
    html += '<div class="mpb-raw-live" data-raw-preview>' + rawPreview(block) + '</div>';
    return html;
  }

  /** HTML ohne Skripte und Event-Attribute; CSS per Verschachtelung auf den Block beschränkt. */
  function rawPreview(block) {
    var s = block.settings || {};
    var tpl = document.createElement('template');
    tpl.innerHTML = s.html || '';
    tpl.content.querySelectorAll('script').forEach(function (el) { el.remove(); });
    tpl.content.querySelectorAll('*').forEach(function (el) {
      Array.prototype.slice.call(el.attributes).forEach(function (attr) {
        var name = attr.name.toLowerCase();
        if (name.indexOf('on') === 0 || (/^(href|src|action|formaction|xlink:href)$/.test(name) && /^\s*javascript:/i.test(attr.value))) {
          el.removeAttribute(attr.name);
        }
      });
    });
    var content = tpl.innerHTML;
    if (!content.trim()) return '';
    var id = 'mpb-raw-' + String(block.id).replace(/[^a-zA-Z0-9_-]/g, '');
    var css = (s.css || '').trim();
    return (css ? '<style>#' + id + ' { ' + css.replace(/<\/style/gi, '<\\/style') + ' }</style>' : '') +
      '<div class="block block-raw" id="' + id + '">' + content + '</div>';
  }

  // ── Galerie und Slider ────────────────────────────────────────────────────

  function mediaById(id) {
    return (cfg.media || []).find(function (item) { return item.id === id; });
  }

  function selectedImage(block, field) {
    var list = block.settings[field] || [];
    var i = state.imgSel[block.id] || 0;
    return Math.max(0, Math.min(list.length - 1, i));
  }

  function imgTag(media, alt) {
    return media
      ? '<img src="' + esc(media.url) + '" alt="' + esc(alt || '') + '" draggable="false">'
      : '<span class="mpb-img-missing"><i class="bi bi-exclamation-triangle"></i> Bild fehlt</span>';
  }

  /** Bedienung eines Bildes in der Liste: auswählen, ziehen, entfernen. */
  function imgItemAttrs(field, index, selected) {
    return ' data-img-field="' + esc(field) + '" data-img-index="' + index + '" draggable="true"' +
      (selected ? ' aria-current="true"' : '');
  }

  function imgDelete(field, index) {
    return '<button type="button" class="mpb-img-del" data-img="del" data-img-field="' + esc(field) + '" data-index="' + index + '" title="Bild entfernen">×</button>';
  }

  function imgAdd(field, count) {
    return count >= MAX_IMAGES ? '' :
      '<button type="button" class="mpb-img-add" data-img="add" data-img-field="' + esc(field) + '"><i class="bi bi-plus-lg"></i> Bilder</button>';
  }

  function imageFields(block, field) {
    var list = block.settings[field] || [];
    if (!list.length) return '';
    var i = selectedImage(block, field);
    var item = list[i] || {};
    var media = mediaById(item.mediaId);
    return '<div class="mpb-img-fields"><span class="mpb-img-fields-title">Bild ' + (i + 1) + ' von ' + list.length +
      (media ? ' · ' + esc(media.name) : '') + ' · Ziehen ändert die Reihenfolge</span>' +
      '<label class="mpb-inline-field"><span>Alternativtext</span><input type="text" data-edit="img-alt" data-img-field="' + esc(field) +
      '" data-index="' + i + '" value="' + esc(item.alt || '') + '" maxlength="300" placeholder="Was ist auf dem Bild zu sehen?"></label>' +
      '<label class="mpb-inline-field"><span>Legende</span><input type="text" data-edit="img-caption" data-img-field="' + esc(field) +
      '" data-index="' + i + '" value="' + esc(item.caption || '') + '" maxlength="300" placeholder="optional"></label></div>';
  }

  /** Bildstreifen mit Vorschaubildern (Slider, Bilderlisten eigener Blocktypen). */
  function imageStrip(block, field) {
    var list = block.settings[field] || [];
    var sel = selectedImage(block, field);
    var html = '<div class="mpb-img-strip">';
    list.forEach(function (item, i) {
      html += '<div class="mpb-img-thumb"' + imgItemAttrs(field, i, i === sel) + '>' + imgTag(mediaById(item.mediaId), item.alt) + imgDelete(field, i) + '</div>';
    });
    return html + imgAdd(field, list.length) + '</div>' + imageFields(block, field);
  }

  var EMPTY_IMAGES = '<p class="mpb-img-empty">Noch keine Bilder. «+ Bilder» wählt eines oder mehrere aus der Medienverwaltung.</p>';

  function galleryBody(block, s, editing) {
    var list = s.images || [];
    if (!list.length && !editing) return placeholder('grid-3x3-gap', 'Galerie ohne Bilder');
    var cls = 'block block-gallery gallery-cols-' + oneOf(s.columns, ['2', '3', '4', '5', '6'], '3') +
      ' ratio-' + oneOf(s.ratio, ['square', '4-3', '3-2', '16-9', 'original'], '4-3') +
      ' gap-' + oneOf(s.gap, ['sm', 'md', 'lg'], 'md') + (editing ? ' mpb-gallery-edit' : '');
    var sel = selectedImage(block, 'images');
    var html = '<div class="' + cls + '">';
    list.forEach(function (item, i) {
      html += '<figure class="gallery-item' + (editing ? ' mpb-img-item' : '') + '"' + (editing ? imgItemAttrs('images', i, i === sel) : '') + '>' +
        imgTag(mediaById(item.mediaId), item.alt) + (s.captions && item.caption ? '<figcaption>' + esc(item.caption) + '</figcaption>' : '') +
        (editing ? imgDelete('images', i) : '') + '</figure>';
    });
    if (editing) html += imgAdd('images', list.length);
    html += '</div>';
    if (editing) html += list.length ? imageFields(block, 'images') : EMPTY_IMAGES;
    return html;
  }

  function sliderBody(block, s, editing) {
    var list = s.images || [];
    if (!list.length && !editing) return placeholder('images', 'Slider ohne Bilder');
    var html = '';
    if (list.length) {
      var current = selectedImage(block, 'images');
      var item = list[current];
      var ratio = oneOf(s.ratio, ['original', '16-9', '21-9', '3-2', '4-3', 'square'], 'original');
      html += '<div class="block block-slider ratio-' + ratio + '"><div class="slider-track mpb-slider-track"><figure class="slider-slide">' +
        imgTag(mediaById(item.mediaId), item.alt) +
        (s.captions && item.caption ? '<figcaption>' + esc(item.caption) + '</figcaption>' : '') + '</figure></div>';
      if (list.length > 1) {
        if (s.arrows) {
          html += '<button type="button" class="slider-arrow slider-prev" data-slide="prev" aria-label="Vorheriges Bild">&#8249;</button>' +
            '<button type="button" class="slider-arrow slider-next" data-slide="next" aria-label="Nächstes Bild">&#8250;</button>';
        }
        if (s.dots) {
          html += '<div class="slider-dots">' + list.map(function (x, i) {
            return '<button type="button" data-slide="' + i + '" aria-label="Bild ' + (i + 1) + '" aria-current="' + (i === current) + '"></button>';
          }).join('') + '</div>';
        }
      }
      html += '</div>';
      if (!editing && s.autoplay && list.length > 1) {
        html += '<p class="mpb-note"><i class="bi bi-play-circle"></i> Wechselt auf der Website alle ' + esc(s.interval || 5) + ' Sekunden.</p>';
      }
    }
    if (editing) html += imageStrip(block, 'images') + (list.length ? '' : EMPTY_IMAGES);
    return html;
  }

  function imageBody(block, s, editing) {
    var media = (cfg.media || []).find(function (item) { return item.id === s.mediaId; });
    var html = '';
    if (!media) {
      html = placeholder('image', editing ? 'Kein Bild gewählt – oben in der Leiste auswählen' : 'Kein Bild gewählt');
    } else {
      var width = oneOf(s.width, ['small', 'medium', 'wide'], 'wide');
      html = '<figure class="block block-image width-' + width + ' ' + alignClass(s.align || 'center') + '">' +
        '<img src="' + esc(media.url) + '" alt="' + esc(s.alt || '') + '">';
      if (editing) {
        html += '<figcaption' + ce('caption', ' data-placeholder="Bildlegende (optional)"') + '>' + esc(s.caption || '') + '</figcaption>';
      } else if (s.caption) {
        html += '<figcaption>' + esc(s.caption) + '</figcaption>';
      }
      html += '</figure>';
    }
    if (editing) {
      html += '<label class="mpb-inline-field"><span>Alternativtext</span>' +
        '<input type="text" data-edit="alt" value="' + esc(s.alt || '') + '" maxlength="300" placeholder="Was ist auf dem Bild zu sehen?"></label>';
    }
    return html;
  }

  // YouTube- oder Vimeo-Link lesen (gleiche Regeln wie VideoEmbed.cs; massgebend ist der Server).
  function parseVideoUrl(input) {
    var text = String(input || '').trim();
    if (/<iframe/i.test(text)) {
      var src = /<iframe[^>]*?\ssrc\s*=\s*["']([^"']+)["']/i.exec(text);
      if (!src) return null;
      text = src[1].replace(/&amp;/g, '&').trim();
    }
    if (!text) return null;
    if (text.indexOf('//') === 0) text = 'https:' + text;
    else if (text.indexOf('://') < 0) text = 'https://' + text;
    var url;
    try { url = new URL(text); } catch (e) { return null; }
    if (url.protocol !== 'https:' && url.protocol !== 'http:') return null;
    var host = url.hostname.toLowerCase().replace(/^(www|m|music)\./, '');
    var parts = url.pathname.split('/').filter(Boolean);
    if (host === 'youtu.be' || host === 'youtube.com' || host === 'youtube-nocookie.com') {
      var id = null;
      if (host === 'youtu.be') id = parts[0];
      else if (parts[0] === 'watch') id = url.searchParams.get('v');
      else if (['embed', 'live', 'v', 'shorts'].indexOf(parts[0]) >= 0) id = parts[1];
      if (!/^[A-Za-z0-9_-]{11}$/.test(id || '')) return null;
      return { provider: 'YouTube', id: id, portrait: host !== 'youtu.be' && parts[0] === 'shorts' };
    }
    if (host === 'vimeo.com' || host === 'player.vimeo.com') {
      var number = parts.find(function (p) { return /^[0-9]{5,12}$/.test(p); });
      return number ? { provider: 'Vimeo', id: number, portrait: false } : null;
    }
    return null;
  }

  function videoBody(block, s, editing) {
    return '<div class="mpb-video-body">' + videoFigure(s, editing) + '</div>';
  }

  function videoFigure(s, editing) {
    var embed = parseVideoUrl(s.url);
    if (embed) return embedFigure(embed, s, editing);
    if (s.url) {
      return placeholder('exclamation-triangle', 'Video-Link nicht erkannt – möglich sind Links von YouTube und Vimeo');
    }
    var video = (cfg.videos || []).find(function (item) { return item.id === s.mediaId; });
    if (!video) {
      return placeholder('camera-video', editing ? 'Kein Video gewählt – oben in der Leiste einen Link von YouTube oder Vimeo einfügen oder ein MP4 auswählen' : 'Kein Video gewählt');
    }
    var poster = mediaById(s.posterId);
    return videoFrame(s, editing, '',
      '<video src="' + esc(video.url) + '" controls preload="metadata"' + (poster ? ' poster="' + esc(poster.url) + '"' : '') + '></video>');
  }

  // Im Editor steht statt des Players nur ein Standbild: der Player würde Klicks auf den Block abfangen.
  function embedFigure(embed, s, editing) {
    var image = embed.provider === 'YouTube'
      ? '<img src="https://i.ytimg.com/vi/' + esc(embed.id) + '/hqdefault.jpg" alt="" referrerpolicy="no-referrer">' : '';
    return videoFrame(s, editing, embed.portrait ? ' is-portrait' : '',
      '<div class="mpb-embed">' + image + '<span><i class="bi bi-play-circle-fill"></i> ' + esc(embed.provider) + '-Video</span></div>');
  }

  function videoFrame(s, editing, extraClass, player) {
    var width = oneOf(s.width, ['small', 'medium', 'wide'], 'medium');
    var html = '<figure class="block block-video width-' + width + ' ' + alignClass(s.align || 'center') + extraClass + '">' + player;
    if (editing) {
      html += '<figcaption' + ce('caption', ' data-placeholder="Legende (optional)"') + '>' + esc(s.caption || '') + '</figcaption>';
    } else if (s.caption) {
      html += '<figcaption>' + esc(s.caption) + '</figcaption>';
    }
    return html + '</figure>';
  }

  // ── Liste mit Ebenen (Tabulatoren am Anfang eines Eintrags, wie ListLevels.cs) ──

  function listEntries(items) {
    var previous = -1;
    return items.map(function (item) {
      var tabs = /^\t*/.exec(item)[0].length;
      previous = Math.min(tabs, MAX_LIST_LEVEL, previous + 1);
      return { level: previous, text: item.trim() };
    });
  }

  function listView(items, tag) {
    var html = '';
    var level = -1;
    listEntries(items.filter(function (item) { return item.trim(); })).forEach(function (entry) {
      if (entry.level > level) {
        html += '<' + tag + (entry.level === 0 ? ' class="block block-list"' : '') + '>';
      } else {
        for (; level > entry.level; level--) html += '</li></' + tag + '>';
        html += '</li>';
      }
      html += '<li>' + esc(entry.text);
      level = entry.level;
    });
    for (; level >= 0; level--) html += '</li></' + tag + '>';
    return html;
  }

  // Beim Bearbeiten stehen alle Einträge auf einer Ebene im HTML (data-level, Nummer in value):
  // so bleiben Enter, Löschen und Markieren über mehrere Zeilen einfach.
  function listEdit(items, tag) {
    var counts = [];
    return '<' + tag + ' class="block block-list mpb-list-edit"' + ce('items') + '>' + listEntries(items).map(function (entry) {
      return '<li data-level="' + entry.level + '" value="' + listNumber(counts, entry.level) + '">' + (entry.text ? esc(entry.text) : '<br>') + '</li>';
    }).join('') + '</' + tag + '>';
  }

  function listNumber(counts, level) {
    counts.length = Math.min(counts.length, level + 1);
    counts[level] = (counts[level] || 0) + 1;
    return counts[level];
  }

  function listLevel(li) {
    return parseInt(li.getAttribute('data-level'), 10) || 0;
  }

  function fixListLevels(el) {
    var previous = -1;
    var counts = [];
    el.querySelectorAll('li').forEach(function (li) {
      previous = Math.max(0, Math.min(listLevel(li), MAX_LIST_LEVEL, previous + 1));
      li.setAttribute('data-level', previous);
      li.setAttribute('value', listNumber(counts, previous));
    });
  }

  function selectedListItems(el) {
    var sel = window.getSelection();
    if (!sel.rangeCount || !el.contains(sel.anchorNode)) return [];
    var range = sel.getRangeAt(0);
    return Array.prototype.filter.call(el.querySelectorAll('li'), function (li) { return range.intersectsNode(li); });
  }

  // Markierte Einträge ein- (1) oder ausrücken (-1).
  function indentList(el, step) {
    var items = selectedListItems(el);
    if (!items.length) return;
    checkpoint(null);
    items.forEach(function (li) { li.setAttribute('data-level', Math.max(0, listLevel(li) + step)); });
    fixListLevels(el);
    handleInline(el);
  }

  // Tasten wie in Word: Tab und Shift+Tab, Enter im leeren und Rücktaste am Anfang eines eingerückten Eintrags rücken aus.
  function listKey(event, el) {
    if (event.key === 'Tab' && !event.ctrlKey && !event.altKey) {
      event.preventDefault();
      indentList(el, event.shiftKey ? -1 : 1);
      return;
    }
    if ((event.key !== 'Enter' && event.key !== 'Backspace') || event.shiftKey) return;
    var sel = window.getSelection();
    var items = selectedListItems(el);
    if (!sel.isCollapsed || items.length !== 1 || listLevel(items[0]) === 0) return;
    if (event.key === 'Backspace') {
      var before = document.createRange();
      before.setStart(items[0], 0);
      before.setEnd(sel.anchorNode, sel.anchorOffset);
      if (before.toString()) return;
    } else if (plain(items[0]).trim()) {
      return;
    }
    event.preventDefault();
    indentList(el, -1);
  }

  function tableBorders(s) {
    return ' borders-' + oneOf(s.borders, ['rows', 'all', 'outer', 'outer-rows', 'header', 'none'], 'rows');
  }

  function tableView(s) {
    var rows = s.rows || [];
    if (!rows.length) return placeholder('table', 'Leere Tabelle');
    var html = '<div class="block block-table' + tableBorders(s) + '"><table>';
    if (s.caption) html += '<caption>' + esc(s.caption) + '</caption>';
    rows.forEach(function (row, r) {
      var cell = s.hasHeader && r === 0 ? 'th' : 'td';
      html += '<tr>' + row.map(function (value) { return '<' + cell + '>' + esc(value) + '</' + cell + '>'; }).join('') + '</tr>';
    });
    return html + '</table></div>';
  }

  function tableEdit(s) {
    var rows = s.rows && s.rows.length ? s.rows : [['']];
    var cols = rows[0].length;
    var html = '<div class="block block-table mpb-table-edit' + tableBorders(s) + '"><table>';
    html += '<caption' + ce('caption', ' data-placeholder="Beschriftung (optional)"') + '>' + esc(s.caption || '') + '</caption>';
    html += '<tr class="mpb-tctl-row"><td class="mpb-tctl"></td>';
    for (var c = 0; c < cols; c++) {
      html += '<td class="mpb-tctl"><span class="mpb-tctl-group">' +
        '<button type="button" data-table="col-add" data-index="' + c + '" title="Spalte rechts einfügen">+</button>' +
        (cols > 1 ? '<button type="button" data-table="col-del" data-index="' + c + '" title="Spalte löschen">×</button>' : '') +
        '</span></td>';
    }
    html += '</tr>';
    rows.forEach(function (row, r) {
      var cell = s.hasHeader && r === 0 ? 'th' : 'td';
      html += '<tr><td class="mpb-tctl mpb-tctl-left"><span class="mpb-tctl-group">' +
        '<button type="button" data-table="row-add" data-index="' + r + '" title="Zeile darunter einfügen">+</button>' +
        (rows.length > 1 ? '<button type="button" data-table="row-del" data-index="' + r + '" title="Zeile löschen">×</button>' : '') +
        '</span></td>';
      row.forEach(function (value, c) {
        html += '<' + cell + ce('cell', ' data-r="' + r + '" data-c="' + c + '"') + '>' + esc(value) + '</' + cell + '>';
      });
      html += '</tr>';
    });
    return html + '</table></div>';
  }

  function sectionTitle(text, index, editing, count) {
    if (!editing) return esc(text);
    return '<span' + ce('section', ' data-index="' + index + '" data-placeholder="Titel"') + '>' + esc(text) + '</span>' +
      (count > 1 ? '<button type="button" class="mpb-section-del" data-section="del" data-index="' + index + '" title="Abschnitt entfernen">×</button>' : '');
  }

  function tabsBody(block, s, editing) {
    var labels = s.labels && s.labels.length ? s.labels : ['Reiter'];
    var active = Math.min(state.tabs[block.id] || 0, labels.length - 1);
    var html = '<div class="block block-tabs mpb-tabs"><div class="tab-labels" role="tablist">';
    labels.forEach(function (label, i) {
      html += '<span class="mpb-tab-label' + (i === active ? ' is-active' : '') + '" data-tab="' + i + '">' +
        sectionTitle(label, i, editing, labels.length) + '</span>';
    });
    if (editing) html += '<button type="button" class="mpb-section-add" data-section="add">+ Reiter</button>';
    html += '</div><div class="mpb-tab-panel">' + renderList((block.slots || [])[active] || [], block.id, active) + '</div></div>';
    return html;
  }

  function accordionBody(block, s, editing) {
    var titles = s.titles && s.titles.length ? s.titles : ['Abschnitt'];
    var html = '<div class="block block-accordion">';
    titles.forEach(function (title, i) {
      html += '<div class="acc-item mpb-acc-item"><div class="mpb-acc-summary"><i class="bi bi-chevron-down"></i> ' +
        sectionTitle(title, i, editing, titles.length) + '</div>' +
        '<div class="acc-body">' + renderList((block.slots || [])[i] || [], block.id, i) + '</div></div>';
    });
    if (editing) html += '<button type="button" class="mpb-section-add" data-section="add">+ Abschnitt</button>';
    return html + '</div>';
  }

  // ── Leiste über dem offenen Block ─────────────────────────────────────────

  function barFields(def, settings) {
    var inline = inlineFields(def);
    return (def.fields || []).filter(function (f) {
      if (f.showIf && !settings[f.showIf]) return false; // hängt an einem Häkchen
      return inline.indexOf(f.name) < 0 && COMPLEX.indexOf(f.type) < 0;
    });
  }

  function editBar(block, def) {
    var html = '<div class="mpb-edit-bar" role="toolbar" aria-label="Einstellungen ' + esc(def.label) + '">' +
      '<span class="mpb-edit-title"><i class="bi bi-' + esc(def.icon) + '"></i>' + esc(def.label) + '</span>';
    barFields(def, block.settings).forEach(function (field) { html += barControl(block, field); });
    if (block.type === 'list') {
      html += '<span class="mpb-list-tools">' +
        '<button type="button" data-list="-1" title="Ausrücken (Shift+Tab)" aria-label="Ausrücken"><i class="bi bi-text-indent-right"></i></button>' +
        '<button type="button" data-list="1" title="Einrücken (Tab)" aria-label="Einrücken"><i class="bi bi-text-indent-left"></i></button></span>';
    }
    html += '<button type="button" class="mpb-done" data-action="done" title="Fertig (Esc)"><i class="bi bi-check-lg"></i> Fertig</button></div>';
    return html;
  }

  function optionList(field, value, emptyLabel) {
    var html = emptyLabel ? '<option value="">' + esc(emptyLabel) + '</option>' : '';
    (field.options || []).forEach(function (o) {
      html += '<option value="' + esc(o.id) + '"' + (String(value) === String(o.id) ? ' selected' : '') + '>' + esc(o.name) + '</option>';
    });
    return html;
  }

  function barControl(block, field) {
    var value = block.settings[field.name];
    var name = esc(field.name);
    var label = '<span>' + esc(field.label) + '</span>';
    switch (field.type) {
      case 'select':
        return '<label class="mpb-bar-field">' + label + '<select data-field="' + name + '">' + optionList(field, value) + '</select></label>';
      case 'media':
        return '<label class="mpb-bar-field">' + label + '<select data-field="' + name + '">' + optionList(field, value, '— kein Bild —') + '</select></label>';
      case 'video':
        return '<label class="mpb-bar-field">' + label + '<select data-field="' + name + '">' + optionList(field, value, '— kein Video —') + '</select></label>';
      case 'videourl':
        return '<label class="mpb-bar-field">' + label + '<input type="text" class="is-wide" data-field="' + name + '" value="' + esc(value || '') + '" placeholder="Link von YouTube oder Vimeo"></label>';
      case 'menu':
        return '<label class="mpb-bar-field">' + label + '<select data-field="' + name + '">' + optionList(field, value, '— kein Menü —') + '</select></label>';
      case 'checkbox':
        return '<label class="mpb-bar-check"><input type="checkbox" data-field="' + name + '"' + (value ? ' checked' : '') + '>' + esc(field.label) + '</label>';
      case 'color':
        return '<label class="mpb-bar-field">' + label + '<input type="color" data-field="' + name + '" value="' + esc(value || '#000000') + '"></label>';
      case 'number':
        return '<label class="mpb-bar-field">' + label + '<input type="number" class="is-short" data-field="' + name + '" min="' + (field.min || 0) +
          '" max="' + (field.max || 100) + '" value="' + esc(value == null ? '' : value) + '"></label>';
      case 'widths':
        return widthsControl(block);
      case 'url':
        return '<label class="mpb-bar-field">' + label + '<input type="text" class="is-wide" data-field="' + name + '" value="' + esc(value || '') + '" placeholder="https://… oder /seite"></label>';
      default:
        return '<label class="mpb-bar-field">' + label + '<input type="text" data-field="' + name + '" value="' + esc(value || '') + '"' +
          (field.max ? ' maxlength="' + field.max + '"' : '') + '></label>';
    }
  }

  function widthsControl(block) {
    var widths = columnWidths(block);
    var n = widths.length;
    var current = widths.join(',');
    var presets = WIDTH_PRESETS[n] || [];
    var html = '<span class="mpb-bar-field mpb-widths"><span>Breiten</span>';
    if (presets.length > 1) {
      html += '<select data-widths-preset title="Vorlage"><option value="">Vorlage …</option>' + presets.map(function (p) {
        var value = p.join(',');
        return '<option value="' + value + '"' + (value === current ? ' selected' : '') + '>' + p.join(' / ') + '</option>';
      }).join('') + '</select>';
    }
    if (n > 1) {
      widths.forEach(function (w, i) {
        html += '<input type="number" class="is-pct" data-width-index="' + i + '" min="' + MIN_WIDTH + '" max="' + (100 - MIN_WIDTH * (n - 1)) +
          '" value="' + w + '" title="Spalte ' + (i + 1) + ' in %" aria-label="Breite Spalte ' + (i + 1) + ' in Prozent">';
      });
      html += '<span class="mpb-pct">%</span>';
    }
    return html + '</span>';
  }

  // Formular im Block für Felder, die weder direkt noch in der Leiste bearbeitet werden (eigene Blocktypen).
  function extraPanel(block, def) {
    var inline = inlineFields(def);
    var fields = (def.fields || []).filter(function (f) {
      return inline.indexOf(f.name) < 0 && COMPLEX.indexOf(f.type) >= 0;
    });
    if (!fields.length) return '';
    var html = '<div class="mpb-extra">';
    fields.forEach(function (field) {
      var value = block.settings[field.name];
      var name = esc(field.name);
      if (field.type === 'images') {
        html += '<div class="mpb-inline-field"><span>' + esc(field.label) + '</span></div>' + imageStrip(block, field.name);
        return;
      }
      html += '<label class="mpb-inline-field"><span>' + esc(field.label) + '</span>';
      if (field.type === 'strings' || field.type === 'listitems') {
        html += '<textarea data-field="' + name + '" data-kind="strings" rows="4" placeholder="Ein Eintrag pro Zeile">' + esc((value || []).join('\n')) + '</textarea>';
      } else if (field.type === 'table') {
        html += '<textarea data-field="' + name + '" data-kind="table" rows="4" placeholder="Zellen mit | trennen, eine Zeile pro Zeile">' +
          esc((value || []).map(function (r) { return r.join(' | '); }).join('\n')) + '</textarea>';
      } else {
        html += '<textarea data-field="' + name + '" rows="5"' + (field.type === 'raw' ? ' spellcheck="false" class="mpb-code"' : '') + '>' + esc(value || '') + '</textarea>';
      }
      html += '</label>';
    });
    return html + '</div>';
  }

  // ── Rendern ───────────────────────────────────────────────────────────────

  function destroyEditors(root) {
    if (!hasSummernote) return;
    window.jQuery(root).find('.mpb-summernote').each(function () {
      var $el = window.jQuery(this);
      if ($el.next('.note-editor').length) $el.summernote('destroy');
    });
  }

  function render() {
    destroyEditors(canvas);
    canvas.innerHTML = renderList(state.blocks, '', 0);
    afterRender(canvas);
  }

  /** Nur einen Block neu zeichnen (z.B. beim Öffnen/Schliessen). Der Rest der Fläche bleibt stehen. */
  function renderBlockInPlace(id) {
    var el = canvas.querySelector('.mpb-block[data-block-id="' + CSS.escape(id) + '"]');
    var block = findBlock(id);
    if (!el || !block) { render(); return; }
    destroyEditors(el);
    var holder = document.createElement('div');
    holder.innerHTML = renderBlock(block);
    var fresh = holder.firstElementChild;
    el.replaceWith(fresh);
    afterRender(fresh);
  }

  function afterRender(root) {
    updateHistoryButtons();
    if (!hasSummernote || !state.editing) return;
    var editingEl = root.matches && root.matches('.mpb-block.is-editing') ? root : root.querySelector('.mpb-block.is-editing');
    if (!editingEl || editingEl.getAttribute('data-type') !== 'text') return;
    var id = editingEl.getAttribute('data-block-id');
    var textarea = editingEl.querySelector(':scope > .mpb-text-edit > .mpb-summernote');
    if (!textarea) return;
    window.jQuery(textarea).summernote({
      lang: 'de-DE',
      minHeight: 120,
      dialogsInBody: true,
      disableDragAndDrop: true,
      toolbar: [
        ['style', ['style']],
        ['font', ['bold', 'italic', 'underline', 'strikethrough', 'clear']],
        ['color', ['color']],
        ['para', ['ul', 'ol', 'paragraph']],
        ['insert', ['link', 'table', 'hr']],
        ['view', ['codeview']]
      ],
      styleTags: ['p', 'h2', 'h3', 'h4', 'blockquote', 'pre'],
      callbacks: {
        // Aufklappmenüs (Stil, Farbe, Absatz, Tabelle) für Bootstrap 5 tauglich machen. Summernote 0.8.20 (bs5)
        // hat dort zwei Fehler:
        // 1. Es setzt das Bootstrap-4-Attribut data-toggle; Bootstrap 5 reagiert nur auf data-bs-toggle,
        //    das Menü öffnet sich also gar nicht.
        // 2. Es hängt an denselben Knopf einen Bootstrap-Tooltip. Bootstrap 5 erlaubt nur eine Komponente je
        //    Element: das Menü öffnet sich, wird aber nicht registriert und schliesst sich danach weder nach
        //    der Auswahl noch per Klick daneben. Summernote legt den Tooltip zudem bei jedem Klick neu an
        //    (tooltip('hide') im Klick-Handler). Darum: Tooltip und diesen Handler entfernen, die Beschriftung
        //    bleibt als normaler title erhalten.
        onInit: function () {
          var editor = window.jQuery(textarea).next('.note-editor')[0];
          if (!editor) return;
          editor.querySelectorAll('.note-toolbar [data-toggle="dropdown"]').forEach(function (btn) {
            var tip = window.bootstrap && window.bootstrap.Tooltip.getInstance(btn);
            if (tip) tip.dispose();
            window.jQuery(btn).off('click');
            var label = btn.getAttribute('aria-label') || btn.getAttribute('data-bs-original-title') || '';
            if (label) btn.setAttribute('title', label);
            btn.removeAttribute('data-bs-original-title');
            btn.setAttribute('data-bs-toggle', 'dropdown');
            btn.removeAttribute('data-toggle');
          });
        },
        onChange: function (contents) {
          var block = findBlock(id);
          if (!block) return;
          checkpoint('html:' + id);
          block.settings.html = contents;
          markDirty();
        }
      }
    });
  }

  function focusEnd(el) {
    if (!el) return;
    el.focus();
    if (el.isContentEditable && window.getSelection) {
      var range = document.createRange();
      range.selectNodeContents(el);
      range.collapse(false);
      var sel = window.getSelection();
      sel.removeAllRanges();
      sel.addRange(range);
    }
  }

  function focusEditing(selector) {
    var el = canvas.querySelector('.mpb-block.is-editing');
    if (!el) return;
    if (selector) {
      focusEnd(el.querySelector(selector));
      return;
    }
    if (el.getAttribute('data-type') === 'text' && hasSummernote) {
      var ta = el.querySelector('.mpb-summernote');
      if (ta) { window.jQuery(ta).summernote('focus'); return; }
    }
    // erstes direkt bearbeitbares Element dieses Blocks (nicht in verschachtelten Blöcken)
    var candidates = el.querySelectorAll('[data-edit]');
    for (var i = 0; i < candidates.length; i++) {
      if (candidates[i].closest('.mpb-block') === el) { focusEnd(candidates[i]); return; }
    }
  }

  // ── Bearbeiten-Modus ──────────────────────────────────────────────────────

  function startEdit(id, selector) {
    var block = findBlock(id);
    if (!block || !hasSettings(typeDef(block.type))) return;
    if (state.editing === id) { focusEditing(selector); return; }
    var previous = state.editing;
    state.editing = id;
    if (previous && findBlock(previous) && !contains(findBlock(previous), id) && !contains(block, previous)) {
      renderBlockInPlace(previous);
      renderBlockInPlace(id);
    } else {
      render();
    }
    focusEditing(selector);
  }

  function closeEdit() {
    if (!state.editing) return;
    var id = state.editing;
    state.editing = null;
    if (findBlock(id)) renderBlockInPlace(id); else render();
  }

  // ── Eingaben in der Fläche ────────────────────────────────────────────────

  function blockOf(el) {
    var card = el.closest('.mpb-block');
    return card ? findBlock(card.getAttribute('data-block-id')) : null;
  }

  function plain(el) {
    return (el.textContent || '').replace(/ /g, ' ').replace(/[\r\n]+/g, ' ');
  }

  function handleInline(el) {
    var block = blockOf(el);
    if (!block) return;
    var s = block.settings;
    var kind = el.getAttribute('data-edit');
    var key = kind + ':' + block.id + ':' + (el.getAttribute('data-index') || '') + (el.getAttribute('data-r') || '') + '/' + (el.getAttribute('data-c') || '');
    checkpoint(key);
    switch (kind) {
      case 'text': s.text = plain(el); break;
      case 'label': s.label = plain(el); break;
      case 'caption': s.caption = plain(el); break;
      case 'alt': s.alt = el.value; break;
      case 'raw': {
        s[oneOf(el.getAttribute('data-key'), ['html', 'css', 'js'], 'html')] = el.value;
        var card = el.closest('.mpb-block');
        var live = card && card.querySelector(':scope > [data-raw-preview]');
        if (live) live.innerHTML = rawPreview(block);
        break;
      }
      case 'img-alt':
      case 'img-caption': {
        var images = s[el.getAttribute('data-img-field')] || [];
        var image = images[parseInt(el.getAttribute('data-index'), 10)];
        if (image) image[kind === 'img-alt' ? 'alt' : 'caption'] = el.value;
        break;
      }
      case 'html': s.html = el.innerHTML; break;
      case 'items': {
        var lis = el.querySelectorAll('li');
        fixListLevels(el);
        s.items = lis.length
          ? Array.prototype.map.call(lis, function (li) { return '\t'.repeat(listLevel(li)) + plain(li).replace(/^\s+/, ''); })
          : (el.innerText || '').split('\n');
        break;
      }
      case 'cell': {
        var r = parseInt(el.getAttribute('data-r'), 10);
        var c = parseInt(el.getAttribute('data-c'), 10);
        if (s.rows && s.rows[r]) s.rows[r][c] = plain(el);
        break;
      }
      case 'section': {
        var def = typeDef(block.type);
        var list = s[def.slotSource] || [];
        list[parseInt(el.getAttribute('data-index'), 10)] = plain(el);
        s[def.slotSource] = list;
        break;
      }
    }
    markDirty();
  }

  function handleField(el, commit) {
    var block = blockOf(el);
    if (!block) return;
    var name = el.getAttribute('data-field');
    var def = typeDef(block.type);
    var field = (def.fields || []).find(function (f) { return f.name === name; }) || {};
    checkpoint('field:' + block.id + ':' + name);
    var kind = el.getAttribute('data-kind');
    if (el.type === 'checkbox') block.settings[name] = el.checked;
    else if (kind === 'strings') block.settings[name] = el.value.split('\n');
    else if (kind === 'table') block.settings[name] = el.value.split('\n').map(function (line) { return line.split('|').map(function (x) { return x.trim(); }); });
    else block.settings[name] = el.value;
    markDirty();
    if (field.structural) {
      var before = (block.slots || []).length;
      syncSlots(block);
      if (def.slotSource === 'columns') {
        (def.fields || []).forEach(function (f) {
          if (f.type === 'widths') block.settings[f.name] = equalWidths(block.slots.length);
        });
        if (block.slots.length < before) {
          setStatus('Blöcke der entfernten Spalten stehen jetzt in Spalte ' + block.slots.length + '. Rückgängig mit Ctrl+Z.', 'dirty');
        }
      }
    }
    // Auswahl und Häkchen verändern das Aussehen: Block neu zeichnen. Texteingaben nicht (Fokus bleibt).
    if (commit) {
      renderBlockInPlace(block.id);
    } else if (field.type === 'videourl') {
      // Nur das Bild unter der Leiste erneuern, das Eingabefeld bleibt stehen.
      var body = el.closest('.mpb-block').querySelector('.mpb-video-body');
      if (body) body.innerHTML = videoFigure(block.settings, true);
    }
  }

  canvas.addEventListener('input', function (event) {
    var el = event.target;
    if (el.closest('.note-editor')) return; // Summernote meldet sich selbst
    if (el.hasAttribute && el.hasAttribute('data-edit')) { handleInline(el); return; }
    var editable = el.closest ? el.closest('[data-edit]') : null;
    if (editable) { handleInline(editable); return; }
    if (el.hasAttribute && el.hasAttribute('data-field') && el.tagName !== 'SELECT' && el.type !== 'checkbox') {
      handleField(el, false);
    }
  });

  canvas.addEventListener('change', function (event) {
    var el = event.target;
    if (el.hasAttribute && (el.hasAttribute('data-widths-preset') || el.hasAttribute('data-width-index'))) {
      widthsChanged(el);
      return;
    }
    if (el.hasAttribute && el.hasAttribute('data-field') && (el.tagName === 'SELECT' || el.type === 'checkbox')) {
      handleField(el, true);
    }
  });

  function widthsChanged(el) {
    var block = blockOf(el);
    if (!block) return;
    var widths = columnWidths(block);
    if (el.hasAttribute('data-widths-preset')) {
      if (!el.value) return;
      var preset = el.value.split(',').map(Number);
      if (preset.length !== widths.length) return;
      widths = normalizeWidths(preset, widths.length);
    } else {
      widths = setWidth(widths, parseInt(el.getAttribute('data-width-index'), 10), el.value);
    }
    checkpoint('widths:' + block.id);
    block.settings.widths = widths;
    markDirty();
    showWidthsLive(el.closest('.mpb-block'), widths);
  }

  // Einfügen nur als reiner Text (ausser im Text-Block mit Summernote).
  canvas.addEventListener('paste', function (event) {
    var el = event.target.closest ? event.target.closest('[contenteditable="true"][data-edit]') : null;
    if (!el || el.getAttribute('data-edit') === 'html') return;
    event.preventDefault();
    var text = (event.clipboardData || window.clipboardData).getData('text/plain') || '';
    if (el.getAttribute('data-edit') !== 'items') text = text.replace(/[\r\n]+/g, ' ');
    document.execCommand('insertText', false, text);
  });

  canvas.addEventListener('keydown', function (event) {
    // Tab rückt im Code-Feld ein (Esc verlässt den Block wie gewohnt).
    if (event.key === 'Tab' && !event.shiftKey && event.target.matches && event.target.matches('textarea.mpb-code')) {
      event.preventDefault();
      document.execCommand('insertText', false, '  ');
      return;
    }
    var el = event.target.closest ? event.target.closest('[data-edit]') : null;
    if (el && el.getAttribute('data-edit') === 'items') { listKey(event, el); return; }
    if (!el || event.key !== 'Enter') return;
    var kind = el.getAttribute('data-edit');
    if (kind === 'text' || kind === 'label') {
      event.preventDefault();
      closeEdit();
    } else if (kind === 'caption' || kind === 'section') {
      event.preventDefault();
    } else if (kind === 'cell') {
      event.preventDefault();
      var r = parseInt(el.getAttribute('data-r'), 10) + 1;
      var next = el.closest('table').querySelector('[data-r="' + r + '"][data-c="' + el.getAttribute('data-c') + '"]');
      if (next) focusEnd(next);
    }
  });

  // ── Klicks in der Fläche ──────────────────────────────────────────────────

  // Die Knöpfe zum Einrücken dürfen der Liste den Cursor nicht wegnehmen.
  canvas.addEventListener('mousedown', function (event) {
    if (event.target.closest('[data-list]')) event.preventDefault();
  });

  canvas.addEventListener('click', function (event) {
    var target = event.target;

    var listTool = target.closest('[data-list]');
    if (listTool) {
      var listEl = listTool.closest('.mpb-block').querySelector('.mpb-list-edit');
      if (listEl) indentList(listEl, parseInt(listTool.getAttribute('data-list'), 10));
      return;
    }

    // Links in Inhalten nicht öffnen
    var link = target.closest('a[href]');
    if (link && !target.closest('.note-editor')) event.preventDefault();

    var insert = target.closest('[data-insert]');
    if (insert) { openInserter(insert.closest('.mpb-drop-gap')); return; }

    var action = target.closest('[data-action]');
    if (action) {
      var id = action.getAttribute('data-id');
      switch (action.getAttribute('data-action')) {
        case 'edit': startEdit(id); break;
        case 'done': closeEdit(); break;
        case 'delete': remove(id); break;
        case 'duplicate': duplicate(id); break;
        case 'up': move(id, -1); break;
        case 'down': move(id, 1); break;
      }
      return;
    }

    var tableOp = target.closest('[data-table]');
    if (tableOp) { tableAction(tableOp); return; }

    var section = target.closest('[data-section]');
    if (section) { sectionAction(section); return; }

    var codeTab = target.closest('[data-code-tab]');
    if (codeTab) {
      var rawBlock = blockOf(codeTab);
      if (rawBlock) {
        state.codeTab[rawBlock.id] = codeTab.getAttribute('data-code-tab');
        renderBlockInPlace(rawBlock.id);
        focusEditing('textarea.mpb-code');
      }
      return;
    }

    var imgOp = target.closest('[data-img]');
    if (imgOp) { imageAction(imgOp); return; }

    var slide = target.closest('[data-slide]');
    if (slide) { slideAction(slide); return; }

    var imgItem = target.closest('[data-img-index]');
    if (imgItem && state.editing) {
      var imgBlock = blockOf(imgItem);
      if (imgBlock && imgBlock.id === state.editing) {
        state.imgSel[imgBlock.id] = parseInt(imgItem.getAttribute('data-img-index'), 10);
        renderBlockInPlace(imgBlock.id);
        focusEditing('[data-edit="img-alt"]');
      }
      return;
    }

    var tab = target.closest('[data-tab]');
    if (tab && !target.closest('[contenteditable="true"]')) {
      var tabsBlock = blockOf(tab);
      var index = parseInt(tab.getAttribute('data-tab'), 10);
      if (tabsBlock && (state.tabs[tabsBlock.id] || 0) !== index) {
        state.tabs[tabsBlock.id] = index;
        renderBlockInPlace(tabsBlock.id);
      }
    }
  });

  canvas.addEventListener('dblclick', function (event) {
    if (event.target.closest('.mpb-tools, .mpb-edit-bar, [data-insert], .note-editor, [data-slide], [data-img], [data-resize]')) return;
    var card = event.target.closest('.mpb-block');
    if (!card) return;
    var id = card.getAttribute('data-block-id');
    if (state.editing === id) return;
    // Auf welchem Element wurde doppelgeklickt? Nach dem Öffnen dort weiterschreiben.
    var selector = null;
    var cell = event.target.closest('[data-r]');
    if (cell) selector = '[data-edit="cell"][data-r="' + cell.getAttribute('data-r') + '"][data-c="' + cell.getAttribute('data-c') + '"]';
    window.getSelection && window.getSelection().removeAllRanges();
    startEdit(id, selector);
  });

  // Klick ausserhalb des offenen Blocks schliesst ihn.
  document.addEventListener('mousedown', function (event) {
    if (popover && !popover.contains(event.target) && !event.target.closest('[data-insert], [data-img="add"]')) closePopover();
    if (!state.editing) return;
    var open = canvas.querySelector('.mpb-block.is-editing');
    if (!open || open.contains(event.target)) return;
    if (event.target.closest('.note-modal, .modal, .modal-backdrop, .note-popover, .note-dropdown-menu, .dropdown-menu, .mpb-popover, .mpb-stage-bar')) return;
    // Bedienelemente anderer Blöcke erledigen das Schliessen selbst (startEdit / Aktionen)
    if (event.target.closest('[data-action], [data-drag], [data-insert]')) return;
    closeEdit();
  });

  function tableAction(button) {
    var block = blockOf(button);
    if (!block) return;
    var s = block.settings;
    var rows = s.rows && s.rows.length ? s.rows : [['']];
    var index = parseInt(button.getAttribute('data-index'), 10);
    var op = button.getAttribute('data-table');
    var focus = null;
    checkpoint(null);
    if (op === 'row-add' && rows.length < 40) {
      rows.splice(index + 1, 0, rows[0].map(function () { return ''; }));
      focus = '[data-edit="cell"][data-r="' + (index + 1) + '"][data-c="0"]';
    } else if (op === 'row-del' && rows.length > 1) {
      rows.splice(index, 1);
    } else if (op === 'col-add' && rows[0].length < 12) {
      rows.forEach(function (row) { row.splice(index + 1, 0, ''); });
      focus = '[data-edit="cell"][data-r="0"][data-c="' + (index + 1) + '"]';
    } else if (op === 'col-del' && rows[0].length > 1) {
      rows.forEach(function (row) { row.splice(index, 1); });
    } else {
      return;
    }
    s.rows = rows;
    markDirty();
    renderBlockInPlace(block.id);
    if (focus) focusEditing(focus);
  }

  function imageAction(button) {
    var block = blockOf(button);
    if (!block) return;
    var field = button.getAttribute('data-img-field') || 'images';
    var list = block.settings[field] || [];
    if (button.getAttribute('data-img') === 'add') {
      openMediaPicker(button, block.id, field);
      return;
    }
    var index = parseInt(button.getAttribute('data-index'), 10);
    if (!(index >= 0 && index < list.length)) return;
    checkpoint(null);
    list.splice(index, 1);
    block.settings[field] = list;
    state.imgSel[block.id] = Math.max(0, Math.min(index, list.length - 1));
    markDirty();
    renderBlockInPlace(block.id);
  }

  function slideAction(button) {
    var block = blockOf(button);
    if (!block) return;
    var list = block.settings.images || [];
    if (!list.length) return;
    var current = selectedImage(block, 'images');
    var value = button.getAttribute('data-slide');
    var next = value === 'prev' ? current - 1 : value === 'next' ? current + 1 : parseInt(value, 10);
    state.imgSel[block.id] = ((next % list.length) + list.length) % list.length;
    renderBlockInPlace(block.id);
  }

  // Bilder in Galerie und Slider per Ziehen umsortieren (natives Drag and drop, nur innerhalb des offenen Blocks).
  var imgDrag = null;
  canvas.addEventListener('dragstart', function (event) {
    var item = event.target.closest && event.target.closest('[data-img-index]');
    var block = item && blockOf(item);
    if (!item || !block || block.id !== state.editing) { event.preventDefault(); return; }
    imgDrag = { block: block.id, field: item.getAttribute('data-img-field'), from: parseInt(item.getAttribute('data-img-index'), 10) };
    event.dataTransfer.effectAllowed = 'move';
    try { event.dataTransfer.setData('text/plain', 'mpb-image'); } catch (e) { /* älterer Browser */ }
    item.classList.add('is-dragged');
  });
  canvas.addEventListener('dragover', function (event) {
    if (!imgDrag) return;
    var item = event.target.closest('[data-img-index]');
    var block = item && blockOf(item);
    if (!item || !block || block.id !== imgDrag.block || item.getAttribute('data-img-field') !== imgDrag.field) return;
    event.preventDefault();
    event.dataTransfer.dropEffect = 'move';
    canvas.querySelectorAll('.is-drop-target').forEach(function (el) { if (el !== item) el.classList.remove('is-drop-target'); });
    item.classList.add('is-drop-target');
  });
  canvas.addEventListener('drop', function (event) {
    if (!imgDrag) return;
    event.preventDefault();
    var info = imgDrag;
    imgDrag = null;
    var item = event.target.closest('[data-img-index]');
    var block = findBlock(info.block);
    if (!block) return;
    var to = item ? parseInt(item.getAttribute('data-img-index'), 10) : -1;
    if (to < 0 || to === info.from) { renderBlockInPlace(block.id); return; }
    checkpoint(null);
    var list = block.settings[info.field] || [];
    var moved = list.splice(info.from, 1)[0];
    list.splice(to, 0, moved);
    state.imgSel[block.id] = to;
    markDirty();
    renderBlockInPlace(block.id);
  });
  canvas.addEventListener('dragend', function () {
    canvas.querySelectorAll('.is-drop-target, .is-dragged').forEach(function (el) { el.classList.remove('is-drop-target', 'is-dragged'); });
    imgDrag = null;
  });

  function sectionAction(button) {
    var block = blockOf(button);
    if (!block) return;
    var def = typeDef(block.type);
    var key = def.slotSource;
    var list = block.settings[key] || [];
    syncSlots(block);
    if (button.getAttribute('data-section') === 'add') {
      if (list.length >= 12) return;
      checkpoint(null);
      list.push(block.type === 'tabs' ? 'Neuer Reiter' : 'Neuer Abschnitt');
      block.settings[key] = list;
      syncSlots(block);
      if (block.type === 'tabs') state.tabs[block.id] = list.length - 1;
      markDirty();
      renderBlockInPlace(block.id);
      focusEditing('[data-edit="section"][data-index="' + (list.length - 1) + '"]');
      return;
    }
    var index = parseInt(button.getAttribute('data-index'), 10);
    if (list.length <= 1) return;
    var inside = (block.slots[index] || []).length;
    if (inside && !window.confirm('Der Abschnitt «' + list[index] + '» enthält ' + inside + ' Block/Blöcke. Mit entfernen?')) return;
    checkpoint(null);
    list.splice(index, 1);
    block.slots.splice(index, 1);
    block.settings[key] = list;
    if (block.type === 'tabs') state.tabs[block.id] = Math.max(0, Math.min(index, list.length - 1));
    markDirty();
    renderBlockInPlace(block.id);
  }

  // ── Aktionen an Blöcken ───────────────────────────────────────────────────

  function move(id, direction) {
    var loc = locate(state.blocks, id, '', 0);
    if (!loc) return;
    var next = loc.index + direction;
    if (next < 0 || next >= loc.list.length) return;
    checkpoint(null);
    var item = loc.list.splice(loc.index, 1)[0];
    loc.list.splice(next, 0, item);
    markDirty();
    render();
  }

  function duplicate(id) {
    var loc = locate(state.blocks, id, '', 0);
    if (!loc) return;
    checkpoint(null);
    var copy = clone(loc.list[loc.index]);
    rekey(copy);
    loc.list.splice(loc.index + 1, 0, copy);
    markDirty();
    render();
  }

  function remove(id) {
    var loc = locate(state.blocks, id, '', 0);
    if (!loc) return;
    var block = loc.list[loc.index];
    var nested = 0;
    (block.slots || []).forEach(function (slot) { nested += slot.length; });
    if (nested && !window.confirm('Dieser Block enthält weitere Blöcke. Alles löschen?')) return;
    checkpoint(null);
    loc.list.splice(loc.index, 1);
    if (state.editing && (state.editing === id || contains(block, state.editing))) state.editing = null;
    markDirty();
    render();
    setStatus('Block gelöscht. Rückgängig mit Ctrl+Z.', 'dirty');
  }

  function insertAt(typeId, parentId, slot, index) {
    checkpoint(null);
    var created = createBlock(typeId);
    listFor(parentId, slot).splice(index, 0, created);
    state.editing = hasSettings(typeDef(typeId)) ? created.id : null;
    markDirty();
    render();
    var card = canvas.querySelector('[data-block-id="' + CSS.escape(created.id) + '"]');
    if (card) card.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    if (state.editing) focusEditing();
  }

  // ── «+» zwischen den Blöcken ──────────────────────────────────────────────

  function openInserter(gapEl) {
    closePopover();
    if (!gapEl) return;
    var parentId = gapEl.getAttribute('data-parent');
    var slot = parseInt(gapEl.getAttribute('data-slot'), 10);
    var index = parseInt(gapEl.getAttribute('data-index'), 10);

    var groups = {};
    var order = [];
    (cfg.types || []).forEach(function (t) {
      if (!groups[t.category]) { groups[t.category] = []; order.push(t.category); }
      groups[t.category].push(t);
    });
    var html = '<div class="mpb-popover-head">Block einfügen<button type="button" data-close title="Schliessen">×</button></div>';
    order.forEach(function (category) {
      html += '<p class="mpb-popover-cat">' + esc(category) + '</p><div class="mpb-popover-grid">';
      groups[category].forEach(function (t) {
        html += '<button type="button" data-new-type="' + esc(t.id) + '" title="' + esc(t.description) + '"><i class="bi bi-' + esc(t.icon) + '"></i>' + esc(t.label) + '</button>';
      });
      html += '</div>';
    });

    showPopover(gapEl, html, '');

    popover.addEventListener('click', function (event) {
      if (event.target.closest('[data-close]')) { closePopover(); return; }
      var choice = event.target.closest('[data-new-type]');
      if (!choice) return;
      var typeId = choice.getAttribute('data-new-type');
      closePopover();
      insertAt(typeId, parentId, slot, index);
    });
    var first = popover.querySelector('[data-new-type]');
    if (first) first.focus();
  }

  function showPopover(anchor, html, extraClass) {
    popover = document.createElement('div');
    popover.className = 'mpb-popover' + (extraClass ? ' ' + extraClass : '');
    popover.innerHTML = html;
    document.body.appendChild(popover);
    var rect = anchor.getBoundingClientRect();
    var width = popover.offsetWidth;
    var height = popover.offsetHeight;
    var left = Math.max(8, Math.min(window.innerWidth - width - 8, rect.left + rect.width / 2 - width / 2));
    var top = rect.bottom + 6;
    if (top + height > window.innerHeight - 8) top = Math.max(8, rect.top - height - 6);
    popover.style.left = left + 'px';
    popover.style.top = top + 'px';
  }

  // Medienauswahl mit Mehrfachauswahl (Galerie, Slider)
  function openMediaPicker(anchor, blockId, field) {
    closePopover();
    var media = cfg.media || [];
    var html = '<div class="mpb-popover-head">Bilder hinzufügen<button type="button" data-close title="Schliessen">×</button></div>';
    if (!media.length) {
      html += '<p class="mpb-pick-empty">Noch keine Bilder vorhanden. Zuerst in der Verwaltung unter «Medien» hochladen.</p>';
    } else {
      html += '<p class="mpb-pick-hint">Ein oder mehrere Bilder anklicken.</p><div class="mpb-pick-grid">' + media.map(function (m) {
        return '<button type="button" data-pick="' + esc(m.id) + '" aria-pressed="false" title="' + esc(m.name) + '">' +
          '<img src="' + esc(m.url) + '" alt="" loading="lazy"><span>' + esc(m.name) + '</span></button>';
      }).join('') + '</div><div class="mpb-pick-foot"><button type="button" class="mpb-pick-add" data-pick-add disabled>Hinzufügen</button></div>';
    }
    showPopover(anchor, html, 'is-wide');
    var chosen = [];
    var addButton = popover.querySelector('[data-pick-add]');
    popover.addEventListener('click', function (event) {
      if (event.target.closest('[data-close]')) { closePopover(); return; }
      var pick = event.target.closest('[data-pick]');
      if (pick) {
        var id = pick.getAttribute('data-pick');
        var at = chosen.indexOf(id);
        if (at >= 0) chosen.splice(at, 1); else chosen.push(id);
        pick.setAttribute('aria-pressed', at < 0 ? 'true' : 'false');
        addButton.disabled = chosen.length === 0;
        addButton.textContent = chosen.length ? chosen.length + ' hinzufügen' : 'Hinzufügen';
        return;
      }
      if (event.target.closest('[data-pick-add]') && chosen.length) {
        var block = findBlock(blockId);
        if (!block) { closePopover(); return; }
        checkpoint(null);
        var list = block.settings[field] || [];
        var first = list.length;
        chosen.forEach(function (mediaId) {
          if (list.length < MAX_IMAGES) list.push({ mediaId: mediaId, alt: '', caption: '' });
        });
        block.settings[field] = list;
        state.imgSel[block.id] = Math.min(first, list.length - 1);
        markDirty();
        closePopover();
        renderBlockInPlace(block.id);
      }
    });
    var firstPick = popover.querySelector('[data-pick]');
    if (firstPick) firstPick.focus();
  }

  function closePopover() {
    if (popover) { popover.remove(); popover = null; }
  }

  // ── Drag and drop (Pointer-Events, keine Bibliothek) ──────────────────────

  function onPointerDown(event) {
    var handle = event.target.closest('[data-drag]');
    if (!handle || event.button !== 0) return;
    event.preventDefault();
    var originX = event.clientX;
    var originY = event.clientY;
    var active = false;
    var ghost = null;

    function movePointer(ev) {
      if (!active) {
        if (Math.hypot(ev.clientX - originX, ev.clientY - originY) < 4) return;
        active = true;
        drag = { kind: handle.getAttribute('data-drag'), type: handle.getAttribute('data-type'), id: handle.getAttribute('data-id') };
        ghost = document.createElement('div');
        ghost.className = 'mpb-drag-ghost';
        var label = 'Block';
        if (drag.kind === 'new') {
          var createdDef = typeDef(drag.type);
          label = createdDef ? createdDef.label : label;
        } else {
          var moving = findBlock(drag.id);
          var movingDef = moving ? typeDef(moving.type) : null;
          label = movingDef ? movingDef.label : label;
        }
        ghost.textContent = label;
        document.body.appendChild(ghost);
        document.body.classList.add('mpb-is-dragging');
      }
      ghost.style.left = ev.clientX + 12 + 'px';
      ghost.style.top = ev.clientY + 12 + 'px';
      autoScroll(ev.clientY);
      var hot = nearestGap(ev.clientX, ev.clientY);
      canvas.querySelectorAll('.mpb-drop-gap.is-hot').forEach(function (el) { el.classList.remove('is-hot'); });
      if (hot) hot.classList.add('is-hot');
    }

    function upPointer(ev) {
      document.removeEventListener('pointermove', movePointer);
      document.removeEventListener('pointerup', upPointer);
      if (active) {
        var target = nearestGap(ev.clientX, ev.clientY);
        if (target) {
          drop(target.getAttribute('data-parent'), parseInt(target.getAttribute('data-slot'), 10), parseInt(target.getAttribute('data-index'), 10));
        }
      } else if (handle.getAttribute('data-drag') === 'new') {
        // Klick ohne Ziehen auf einen Palettenblock: ans Ende anhängen.
        insertAt(handle.getAttribute('data-type'), '', 0, state.blocks.length);
      }
      drag = null;
      document.body.classList.remove('mpb-is-dragging');
      canvas.querySelectorAll('.mpb-drop-gap.is-hot').forEach(function (el) { el.classList.remove('is-hot'); });
      if (ghost) ghost.remove();
    }

    document.addEventListener('pointermove', movePointer);
    document.addEventListener('pointerup', upPointer);
  }

  function autoScroll(y) {
    var rect = stage.getBoundingClientRect();
    if (y < rect.top + 40) stage.scrollTop -= 12;
    else if (y > rect.bottom - 40) stage.scrollTop += 12;
  }

  document.querySelectorAll('.mpb-palette [data-drag="new"]').forEach(function (el) {
    el.addEventListener('pointerdown', onPointerDown);
  });
  canvas.addEventListener('pointerdown', function (event) {
    if (event.target.closest('[data-resize]')) { onResizeDown(event); return; }
    if (event.target.closest('[data-drag]')) onPointerDown(event);
  });

  // Spaltenbreite ziehen: verschiebt nur zwischen den beiden benachbarten Spalten, in ganzen Prozent.
  function onResizeDown(event) {
    if (event.button !== 0) return;
    var handle = event.target.closest('[data-resize]');
    var blockEl = handle.closest('.mpb-block');
    var block = blockOf(handle);
    if (!block || !blockEl) return;
    event.preventDefault();
    var index = parseInt(handle.getAttribute('data-resize'), 10);
    var grid = handle.closest('.block-columns');
    var total = 0;
    Array.prototype.forEach.call(grid.children, function (col) { total += col.getBoundingClientRect().width; });
    var start = columnWidths(block);
    var pair = start[index] + start[index + 1];
    var originX = event.clientX;
    var current = start;
    var moved = false;
    document.body.classList.add('mpb-is-resizing');
    handle.classList.add('is-active');

    function movePointer(ev) {
      var delta = Math.round((ev.clientX - originX) / Math.max(1, total) * 100);
      var left = Math.max(MIN_WIDTH, Math.min(pair - MIN_WIDTH, start[index] + delta));
      if (left === current[index]) return;
      if (!moved) { checkpoint(null); moved = true; }
      current = start.slice();
      current[index] = left;
      current[index + 1] = pair - left;
      showWidthsLive(blockEl, current);
    }

    function upPointer() {
      document.removeEventListener('pointermove', movePointer);
      document.removeEventListener('pointerup', upPointer);
      document.body.classList.remove('mpb-is-resizing');
      handle.classList.remove('is-active');
      if (moved) {
        block.settings.widths = current;
        markDirty();
      }
    }

    document.addEventListener('pointermove', movePointer);
    document.addEventListener('pointerup', upPointer);
  }

  function nearestGap(x, y) {
    var best = null;
    var bestScore = Infinity;
    canvas.querySelectorAll('.mpb-drop-gap').forEach(function (el) {
      if (drag && drag.kind === 'move' && el.closest('[data-block-id="' + CSS.escape(drag.id) + '"]')) return;
      var rect = el.getBoundingClientRect();
      if (!rect.width && !rect.height) return;
      var dx = x < rect.left ? rect.left - x : x > rect.right ? x - rect.right : 0;
      var dy = y - (rect.top + rect.height / 2);
      var score = dx * dx * 3 + dy * dy;
      if (score < bestScore) { bestScore = score; best = el; }
    });
    return best;
  }

  function drop(parentId, slot, index) {
    if (!drag) return;
    if (drag.kind === 'new') {
      insertAt(drag.type, parentId, slot, index);
      return;
    }
    var loc = locate(state.blocks, drag.id, '', 0);
    if (!loc) return;
    var moving = loc.list[loc.index];
    if (parentId && (parentId === moving.id || contains(moving, parentId))) return;
    checkpoint(null);
    var target = listFor(parentId, slot);
    var same = target === loc.list;
    loc.list.splice(loc.index, 1);
    if (same && loc.index < index) index -= 1;
    target.splice(Math.max(0, index), 0, moving);
    markDirty();
    render();
  }

  // ── Speichern und Vorschau ────────────────────────────────────────────────

  // Mit X-Requested-With antwortet die Anmeldung mit 401/403 statt mit einer Umleitung auf die
  // Login-Seite; deren 200 sähe sonst wie ein erfolgreiches Speichern aus.
  async function sendJson(url, payload) {
    var response = await fetch(url, {
      method: 'POST',
      credentials: 'same-origin',
      headers: {
        'Content-Type': 'application/json',
        'Accept': 'application/json',
        'X-Requested-With': 'XMLHttpRequest',
        'RequestVerificationToken': csrf
      },
      body: JSON.stringify(payload)
    });
    var data = null;
    try { data = await response.json(); } catch (error) { data = null; }
    return { response: response, data: data || {}, isJson: !!data };
  }

  // Holt ein neues Token (samt Cookie) über die Editorseite. Der Inhalt im Editor und die
  // Fassungsnummer bleiben unberührt, damit ein Konflikt (409) weiterhin erkannt wird.
  async function refreshToken() {
    var response = await fetch(window.location.href, {
      credentials: 'same-origin',
      cache: 'no-store',
      headers: { 'X-Requested-With': 'XMLHttpRequest' }
    });
    if (!response.ok) return response.status;
    var page = new DOMParser().parseFromString(await response.text(), 'text/html');
    var input = page.querySelector('#mpb-token input[name="__RequestVerificationToken"]');
    if (!input) return 0;
    csrf = input.value;
    // Auch die Formulare der Seite (Fassung wiederherstellen, Abmelden) brauchen das neue Token.
    document.querySelectorAll('input[name="__RequestVerificationToken"]').forEach(function (el) { el.value = csrf; });
    return 200;
  }

  // Ein 400 ohne JSON kommt von der Token-Prüfung, z.B. wenn der Browser das Sitzungs-Cookie
  // verloren hat, die Anmeldung aber noch gilt. Dann einmal mit neuem Token wiederholen.
  async function postJson(url, payload) {
    var result = await sendJson(url, payload);
    var status = result.response.status;
    if (status === 400 && !result.isJson) {
      status = await refreshToken();
      if (status === 200) {
        result = await sendJson(url, payload);
        status = result.response.status;
      }
    }
    result.ok = result.response.ok && result.isJson;
    result.error = result.data.error || accessError(status);
    return result;
  }

  function accessError(status) {
    if (status === 401) return 'Du bist nicht mehr angemeldet. Dieses Fenster offen lassen, in einem neuen Tab anmelden und hier nochmals versuchen.';
    if (status === 403) return 'Der angemeldete Benutzer darf diese Seite nicht bearbeiten. Dieses Fenster offen lassen, in einem neuen Tab als Administrator anmelden und hier nochmals versuchen.';
    return '';
  }

  async function save() {
    setStatus('Speichert …');
    try {
      var result = await postJson(cfg.saveUrl, { revision: state.revision, blocks: state.blocks });
      if (result.response.status === 409) {
        setStatus(result.error || 'Die Seite wurde zwischenzeitlich geändert. Bitte neu laden.', 'error');
        return;
      }
      if (!result.ok) {
        setStatus(result.error ? 'Nicht gespeichert: ' + result.error
          : 'Speichern fehlgeschlagen (' + result.response.status + '). Änderungen sichern und die Seite neu laden.', 'error');
        return;
      }
      state.blocks = result.data.blocks || state.blocks;
      state.revision = result.data.revision;
      state.dirty = false;
      if (state.editing && !findBlock(state.editing)) state.editing = null;
      setStatus('Gespeichert (Fassung ' + state.revision + ').', 'ok');
      // Ein offener Block bleibt offen, damit Cursor und Eingabe nicht verloren gehen.
      if (!state.editing) render();
    } catch (error) {
      setStatus('Speichern fehlgeschlagen: keine Verbindung zum Server.', 'error');
    }
  }

  async function showPreview() {
    setStatus('Vorschau wird aufgebaut …');
    try {
      var result = await postJson(cfg.previewUrl, { blocks: state.blocks });
      if (!result.ok || !result.data.url) {
        setStatus(result.error || 'Vorschau fehlgeschlagen.', 'error');
        return;
      }
      state.preview = true;
      canvas.hidden = true;
      frame.hidden = false;
      frame.src = result.data.url;
      previewButton.querySelector('span').textContent = 'Bearbeiten';
      previewButton.querySelector('i').className = 'bi bi-pencil me-1';
      setStatus('Vorschau. Speichern übernimmt den Stand dauerhaft.');
    } catch (error) {
      setStatus('Vorschau fehlgeschlagen: keine Verbindung zum Server.', 'error');
    }
  }

  function showEditor() {
    state.preview = false;
    frame.hidden = true;
    frame.removeAttribute('src');
    canvas.hidden = false;
    previewButton.querySelector('span').textContent = 'Vorschau';
    previewButton.querySelector('i').className = 'bi bi-eye me-1';
    setStatus(state.dirty ? 'Ungespeicherte Änderungen.' : '', state.dirty ? 'dirty' : '');
  }

  // ── Bedienleiste und Tastatur ─────────────────────────────────────────────

  document.getElementById('mpb-save').addEventListener('click', function () { save(); });
  previewButton.addEventListener('click', function () {
    if (state.preview) showEditor(); else { closeEdit(); showPreview(); }
  });
  if (undoButton) undoButton.addEventListener('click', undo);
  if (redoButton) redoButton.addEventListener('click', redo);
  document.querySelectorAll('[data-device]').forEach(function (button) {
    button.addEventListener('click', function () {
      document.querySelectorAll('[data-device]').forEach(function (el) { el.classList.remove('active'); });
      button.classList.add('active');
      stage.setAttribute('data-device', button.getAttribute('data-device'));
    });
  });

  document.addEventListener('keydown', function (event) {
    var mod = event.ctrlKey || event.metaKey;
    var key = event.key.toLowerCase();
    if (mod && key === 's') {
      event.preventDefault();
      save();
      return;
    }
    if (mod && (key === 'z' || key === 'y')) {
      // In einem Eingabefeld nimmt der Browser selbst das letzte Tippen zurück.
      if (isEditableTarget(document.activeElement)) return;
      event.preventDefault();
      if (key === 'y' || event.shiftKey) redo(); else undo();
      return;
    }
    if (key === 'escape') {
      if (document.querySelector('.modal.show')) return; // Summernote-Dialog offen
      if (popover) { closePopover(); return; }
      if (state.editing) { event.preventDefault(); closeEdit(); }
    }
  });

  window.addEventListener('beforeunload', function (event) {
    if (!state.dirty) return;
    event.preventDefault();
    event.returnValue = '';
  });

  render();
})();
