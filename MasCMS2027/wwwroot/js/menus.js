/* MasCMS – Menü-Editor (Port von menus.js der PHP-Version). Ziehen, Einrücken, höchstens drei Ebenen. */
(function () {
  'use strict';
  var node = document.getElementById('mas-menu-config');
  var root = document.getElementById('menu-editor');
  var form = document.getElementById('menu-form');
  if (!node || !root || !form) return;

  var cfg = JSON.parse(node.textContent);
  var items = cfg.items || [];
  var MAX_DEPTH = 3;
  var dirty = false;

  function uid() {
    var bytes = new Uint8Array(6);
    crypto.getRandomValues(bytes);
    return 'i_' + Array.from(bytes).map(function (b) { return b.toString(16).padStart(2, '0'); }).join('');
  }

  function esc(value) {
    return String(value == null ? '' : value)
      .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  }

  function locate(list, id, parent) {
    for (var i = 0; i < list.length; i++) {
      if (list[i].id === id) return { list: list, index: i, parent: parent || null };
      var found = locate(list[i].children || [], id, list[i]);
      if (found) return found;
    }
    return null;
  }

  function depth(item) {
    var loc = locate(items, item.id, null);
    var d = 1;
    while (loc && loc.parent) {
      d += 1;
      loc = locate(items, loc.parent.id, null);
    }
    return d;
  }

  function height(item) {
    var h = 1;
    (item.children || []).forEach(function (child) { h = Math.max(h, 1 + height(child)); });
    return h;
  }

  function contains(item, id) {
    if (item.id === id) return true;
    return (item.children || []).some(function (child) { return contains(child, id); });
  }

  function gap(parentId, index) {
    return '<li class="adm-menu-gap" data-parent="' + esc(parentId || '') + '" data-index="' + index + '"></li>';
  }

  function row(item) {
    var id = esc(item.id);
    var pageOptions = (cfg.pages || []).map(function (page) {
      var selected = item.pageId === page.id ? ' selected' : '';
      return '<option value="' + esc(page.id) + '"' + selected + '>' + esc(page.title) + '</option>';
    }).join('');
    var target = item.kind === 'url'
      ? '<input class="form-control form-control-sm adm-menu-target" data-prop="url" data-id="' + id + '" value="' + esc(item.url || '') + '" placeholder="https://… oder /seite">'
      : '<select class="form-select form-select-sm adm-menu-target" data-prop="pageId" data-id="' + id + '"><option value="">— Seite wählen —</option>' + pageOptions + '</select>';
    return '<div class="adm-menu-row">' +
      '<button type="button" class="btn btn-sm btn-light adm-menu-handle" data-drag="' + id + '" title="Ziehen zum Verschieben"><i class="bi bi-grip-vertical"></i></button>' +
      '<input class="form-control form-control-sm adm-menu-label" data-prop="label" data-id="' + id + '" value="' + esc(item.label) + '" aria-label="Bezeichnung" maxlength="80">' +
      '<select class="form-select form-select-sm adm-menu-kind" data-prop="kind" data-id="' + id + '">' +
      '<option value="page"' + (item.kind !== 'url' ? ' selected' : '') + '>Seite</option>' +
      '<option value="url"' + (item.kind === 'url' ? ' selected' : '') + '>Adresse</option>' +
      '</select>' + target +
      '<div class="form-check form-check-inline m-0"><input class="form-check-input" type="checkbox" id="nt-' + id + '" data-prop="newTab" data-id="' + id + '"' + (item.newTab ? ' checked' : '') + '>' +
      '<label class="form-check-label small" for="nt-' + id + '">neuer Tab</label></div>' +
      '<div class="btn-group btn-group-sm ms-auto">' +
      '<button type="button" class="btn btn-outline-secondary" data-act="out" data-id="' + id + '" title="Ausrücken"><i class="bi bi-text-indent-right"></i></button>' +
      '<button type="button" class="btn btn-outline-secondary" data-act="in" data-id="' + id + '" title="Einrücken"><i class="bi bi-text-indent-left"></i></button>' +
      '<button type="button" class="btn btn-outline-danger" data-act="del" data-id="' + id + '" title="Entfernen"><i class="bi bi-trash"></i></button>' +
      '</div></div>';
  }

  function renderItems(list, parentId) {
    var html = '<ol class="adm-menu-tree">';
    html += gap(parentId, 0);
    list.forEach(function (item, index) {
      html += '<li data-id="' + esc(item.id) + '">' + row(item) + renderItems(item.children || [], item.id) + '</li>';
      html += gap(parentId, index + 1);
    });
    if (!list.length && !parentId) html += '<li class="adm-menu-empty text-muted small">Noch keine Einträge.</li>';
    html += '</ol>';
    return html;
  }

  function render() {
    root.innerHTML = renderItems(items, '');
  }

  function listOf(parentId) {
    if (!parentId) return items;
    var loc = locate(items, parentId, null);
    if (!loc) return items;
    loc.list[loc.index].children = loc.list[loc.index].children || [];
    return loc.list[loc.index].children;
  }

  function update(el) {
    var loc = locate(items, el.getAttribute('data-id'), null);
    if (!loc) return;
    var item = loc.list[loc.index];
    var prop = el.getAttribute('data-prop');
    item[prop] = el.type === 'checkbox' ? el.checked : el.value;
    dirty = true;
    if (prop === 'kind') render();
  }

  root.addEventListener('input', function (event) {
    var el = event.target.closest('[data-prop]');
    if (el && el.tagName === 'INPUT' && el.type !== 'checkbox') update(el);
  });
  root.addEventListener('change', function (event) {
    var el = event.target.closest('[data-prop]');
    if (el && (el.tagName === 'SELECT' || el.type === 'checkbox')) update(el);
  });

  root.addEventListener('click', function (event) {
    var button = event.target.closest('[data-act]');
    if (!button) return;
    var loc = locate(items, button.getAttribute('data-id'), null);
    if (!loc) return;
    var act = button.getAttribute('data-act');
    if (act === 'del') {
      var item = loc.list[loc.index];
      if ((item.children || []).length && !window.confirm('Der Eintrag hat Untereinträge. Alle entfernen?')) return;
      loc.list.splice(loc.index, 1);
    } else if (act === 'in') {
      if (loc.index === 0) return;
      var sibling = loc.list[loc.index - 1];
      var moving = loc.list[loc.index];
      if (depth(sibling) + height(moving) > MAX_DEPTH) return;
      loc.list.splice(loc.index, 1);
      sibling.children = sibling.children || [];
      sibling.children.push(moving);
    } else if (act === 'out' && loc.parent) {
      var parentLoc = locate(items, loc.parent.id, null);
      if (!parentLoc) return;
      var out = loc.list.splice(loc.index, 1)[0];
      parentLoc.list.splice(parentLoc.index + 1, 0, out);
    } else {
      return;
    }
    dirty = true;
    render();
  });

  root.addEventListener('pointerdown', function (event) {
    var handle = event.target.closest('[data-drag]');
    if (!handle || event.button !== 0) return;
    event.preventDefault();
    var id = handle.getAttribute('data-drag');
    var startX = event.clientX;
    var startY = event.clientY;
    var active = false;
    var ghost = null;

    function move(ev) {
      if (!active && Math.hypot(ev.clientX - startX, ev.clientY - startY) < 4) return;
      if (!active) {
        active = true;
        var loc = locate(items, id, null);
        ghost = document.createElement('div');
        ghost.className = 'mpb-drag-ghost adm-drag-ghost';
        ghost.textContent = loc ? loc.list[loc.index].label : 'Eintrag';
        document.body.appendChild(ghost);
      }
      ghost.style.left = ev.clientX + 12 + 'px';
      ghost.style.top = ev.clientY + 12 + 'px';
      var hot = nearest(ev.clientX, ev.clientY, id);
      root.querySelectorAll('.adm-menu-gap.is-hot').forEach(function (el) { el.classList.remove('is-hot'); });
      if (hot) hot.classList.add('is-hot');
    }

    function up(ev) {
      document.removeEventListener('pointermove', move);
      document.removeEventListener('pointerup', up);
      if (active) {
        var target = nearest(ev.clientX, ev.clientY, id);
        if (target) drop(id, target.getAttribute('data-parent'), parseInt(target.getAttribute('data-index'), 10));
      }
      if (ghost) ghost.remove();
    }

    document.addEventListener('pointermove', move);
    document.addEventListener('pointerup', up);
  });

  function nearest(x, y, id) {
    var best = null;
    var score = Infinity;
    root.querySelectorAll('.adm-menu-gap').forEach(function (el) {
      if (el.closest('li[data-id="' + CSS.escape(id) + '"]')) return;
      var rect = el.getBoundingClientRect();
      var dy = y - (rect.top + rect.height / 2);
      var dx = x < rect.left ? rect.left - x : 0;
      var value = dy * dy + dx * dx;
      if (value < score) { score = value; best = el; }
    });
    return best;
  }

  function drop(id, parentId, index) {
    var loc = locate(items, id, null);
    if (!loc) return;
    var moving = loc.list[loc.index];
    if (parentId && (parentId === id || contains(moving, parentId))) return;
    var parentItem = parentId ? locate(items, parentId, null) : null;
    var parentDepth = parentItem ? depth(parentItem.list[parentItem.index]) : 0;
    if (parentDepth + height(moving) > MAX_DEPTH) return;
    var target = listOf(parentId);
    var same = target === loc.list;
    loc.list.splice(loc.index, 1);
    if (same && loc.index < index) index -= 1;
    target.splice(Math.max(0, index), 0, moving);
    dirty = true;
    render();
  }

  document.getElementById('menu-add').addEventListener('click', function () {
    items.push({ id: uid(), label: 'Neuer Eintrag', kind: 'page', pageId: '', url: '', newTab: false, children: [] });
    dirty = true;
    render();
    var inputs = root.querySelectorAll('.adm-menu-label');
    if (inputs.length) { inputs[inputs.length - 1].focus(); inputs[inputs.length - 1].select(); }
  });

  form.addEventListener('submit', function () {
    document.getElementById('menu-payload').value = JSON.stringify(items);
    dirty = false;
  });

  window.addEventListener('beforeunload', function (event) {
    if (!dirty) return;
    event.preventDefault();
    event.returnValue = '';
  });

  render();
})();
