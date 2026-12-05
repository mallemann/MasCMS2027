/*
 * MasCMS Pagebuilder – Skript der Website.
 * Wird nur auf Seiten geladen, die eine Galerie oder einen Slider enthalten.
 * Ohne dieses Skript bleibt alles benutzbar: Galeriebilder öffnen als Datei,
 * der Slider lässt sich wischen und scrollen.
 */
(function () {
  'use strict';

  var reducedMotion = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  // ── Galerie: Grossbild zum Blättern ───────────────────────────────────────

  var box = null;

  function buildLightbox() {
    var dialog = document.createElement('dialog');
    dialog.className = 'mas-lightbox';
    dialog.setAttribute('aria-label', 'Grossbild');
    dialog.innerHTML =
      '<figure><img alt=""></figure>' +
      '<div class="mas-lightbox-bar"><span class="mas-lightbox-caption"></span><span class="mas-lightbox-count"></span></div>' +
      '<button type="button" class="mas-lightbox-close" aria-label="Schliessen">&#215;</button>' +
      '<button type="button" class="mas-lightbox-prev" aria-label="Vorheriges Bild">&#8249;</button>' +
      '<button type="button" class="mas-lightbox-next" aria-label="Nächstes Bild">&#8250;</button>';
    document.body.appendChild(dialog);

    var state = { items: [], index: 0, opener: null };
    var img = dialog.querySelector('img');
    var caption = dialog.querySelector('.mas-lightbox-caption');
    var count = dialog.querySelector('.mas-lightbox-count');
    var prev = dialog.querySelector('.mas-lightbox-prev');
    var next = dialog.querySelector('.mas-lightbox-next');

    function show(index) {
      var n = state.items.length;
      state.index = (index + n) % n;
      var link = state.items[state.index];
      var thumb = link.querySelector('img');
      img.src = link.getAttribute('href');
      img.alt = thumb ? thumb.alt : '';
      caption.textContent = link.getAttribute('data-caption') || '';
      count.textContent = n > 1 ? (state.index + 1) + ' / ' + n : '';
      prev.hidden = next.hidden = n < 2;
    }

    dialog.addEventListener('click', function (event) {
      if (event.target.closest('.mas-lightbox-close')) dialog.close();
      else if (event.target.closest('.mas-lightbox-prev')) show(state.index - 1);
      else if (event.target.closest('.mas-lightbox-next')) show(state.index + 1);
      else if (event.target === dialog || event.target.tagName === 'FIGURE') dialog.close();
    });
    dialog.addEventListener('keydown', function (event) {
      if (event.key === 'ArrowLeft') { event.preventDefault(); show(state.index - 1); }
      else if (event.key === 'ArrowRight') { event.preventDefault(); show(state.index + 1); }
    });
    dialog.addEventListener('close', function () {
      img.removeAttribute('src');
      if (state.opener) state.opener.focus();
    });

    // Wischen
    var startX = null;
    dialog.addEventListener('pointerdown', function (event) { startX = event.clientX; });
    dialog.addEventListener('pointerup', function (event) {
      if (startX === null) return;
      var dx = event.clientX - startX;
      startX = null;
      if (Math.abs(dx) > 50) show(state.index + (dx < 0 ? 1 : -1));
    });

    return {
      open: function (items, index, opener) {
        state.items = items;
        state.opener = opener;
        show(index);
        if (dialog.showModal) dialog.showModal(); else dialog.setAttribute('open', '');
      }
    };
  }

  document.querySelectorAll('[data-mas-gallery="lightbox"]').forEach(function (gallery) {
    var links = Array.prototype.slice.call(gallery.querySelectorAll('.gallery-item > a[href]'));
    if (!links.length || typeof HTMLDialogElement === 'undefined') return;
    gallery.addEventListener('click', function (event) {
      var link = event.target.closest('a[href]');
      if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.button !== 0) return;
      event.preventDefault();
      box = box || buildLightbox();
      box.open(links, links.indexOf(link), link);
    });
  });

  // ── Slider ────────────────────────────────────────────────────────────────

  document.querySelectorAll('[data-mas-slider]').forEach(function (slider) {
    var track = slider.querySelector('.slider-track');
    var slides = track ? track.querySelectorAll('.slider-slide') : [];
    if (slides.length < 2) return;

    var prev = slider.querySelector('.slider-prev');
    var next = slider.querySelector('.slider-next');
    var dotsBox = slider.querySelector('.slider-dots');
    var dots = [];
    var current = 0;

    function goTo(index) {
      var n = slides.length;
      index = (index + n) % n;
      track.scrollTo({ left: slides[index].offsetLeft - track.offsetLeft, behavior: reducedMotion ? 'auto' : 'smooth' });
      mark(index);
    }

    function mark(index) {
      current = index;
      dots.forEach(function (dot, i) { dot.setAttribute('aria-current', i === index ? 'true' : 'false'); });
    }

    if (prev && next) {
      prev.hidden = next.hidden = false;
      prev.addEventListener('click', function () { goTo(current - 1); restart(); });
      next.addEventListener('click', function () { goTo(current + 1); restart(); });
    }

    if (dotsBox) {
      for (var i = 0; i < slides.length; i++) {
        var dot = document.createElement('button');
        dot.type = 'button';
        dot.setAttribute('aria-label', 'Bild ' + (i + 1));
        dot.addEventListener('click', (function (index) { return function () { goTo(index); restart(); }; })(i));
        dotsBox.appendChild(dot);
        dots.push(dot);
      }
      dotsBox.hidden = false;
    }
    mark(0);

    // Position nachführen, wenn gewischt oder gescrollt wird.
    var scrollTimer = null;
    track.addEventListener('scroll', function () {
      clearTimeout(scrollTimer);
      scrollTimer = setTimeout(function () {
        var width = track.clientWidth || 1;
        mark(Math.max(0, Math.min(slides.length - 1, Math.round(track.scrollLeft / width))));
      }, 80);
    }, { passive: true });

    track.addEventListener('keydown', function (event) {
      if (event.key === 'ArrowLeft') { event.preventDefault(); goTo(current - 1); restart(); }
      else if (event.key === 'ArrowRight') { event.preventDefault(); goTo(current + 1); restart(); }
    });

    // Automatischer Wechsel: pausiert bei Maus, Fokus oder verstecktem Tab.
    var seconds = parseInt(slider.getAttribute('data-autoplay') || '0', 10);
    var timer = null;
    var paused = false;

    function stop() { if (timer) { clearInterval(timer); timer = null; } }
    function start() {
      stop();
      if (!seconds || reducedMotion || paused || document.hidden) return;
      timer = setInterval(function () { goTo(current + 1); }, Math.max(3, seconds) * 1000);
    }
    function restart() { if (seconds) start(); }

    if (seconds && !reducedMotion) {
      slider.addEventListener('mouseenter', function () { paused = true; stop(); });
      slider.addEventListener('mouseleave', function () { paused = slider.contains(document.activeElement); start(); });
      slider.addEventListener('focusin', function () { paused = true; stop(); });
      slider.addEventListener('focusout', function (event) {
        if (slider.contains(event.relatedTarget)) return;
        paused = false;
        start();
      });
      document.addEventListener('visibilitychange', function () { if (document.hidden) stop(); else start(); });
      start();
    }
  });
})();
