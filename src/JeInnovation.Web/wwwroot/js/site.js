/* JE Innovation – lille vanilla-JS til alle sider. Ingen afhængigheder, intet byggetrin. */
(function () {
  'use strict';

  /* ---------- Mobilmenu ---------- */
  var menu = document.getElementById('mobile-menu');
  if (menu) {
    var openers = document.querySelectorAll('[data-menu-open]');
    var closer = menu.querySelector('[data-menu-close]');
    var setOpen = function (open) {
      menu.classList.toggle('is-open', open);
      menu.setAttribute('aria-hidden', open ? 'false' : 'true');
      document.body.classList.toggle('menu-open', open);
      openers.forEach(function (b) { b.setAttribute('aria-expanded', open ? 'true' : 'false'); });
      if (open && closer) closer.focus();
    };
    openers.forEach(function (b) { b.addEventListener('click', function () { setOpen(true); }); });
    if (closer) closer.addEventListener('click', function () { setOpen(false); });
    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' && menu.classList.contains('is-open')) setOpen(false);
    });
  }

  /* ---------- Header der følger med ----------
     Når toppen er scrollet forbi, sættes body.header-stuck, og menuen ligger fast øverst.
     Toppen beholder sin højde, så siden ikke hopper. Helt oppe igen står den som før. */
  var siteTop = document.querySelector('.site-top');
  if (siteTop) {
    var stuck = false;
    var onScroll = function () {
      var y = window.scrollY || window.pageYOffset;
      if (!stuck && y > siteTop.offsetHeight + 40) {
        siteTop.style.height = siteTop.offsetHeight + 'px';
        document.body.classList.add('header-stuck');
        stuck = true;
      } else if (stuck && y < 8) {
        document.body.classList.remove('header-stuck');
        siteTop.style.height = '';
        stuck = false;
      }
    };
    window.addEventListener('scroll', onScroll, { passive: true });
    onScroll();
  }

  /* ---------- Hero-video: pause/afspil + respekter "reducer bevægelse" ---------- */
  var video = document.querySelector('[data-hero-video]');
  if (video) {
    var pauseBtn = document.querySelector('[data-video-toggle]');
    if (window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches) video.pause();
    if (pauseBtn) {
      pauseBtn.addEventListener('click', function () {
        if (video.paused) { video.play(); pauseBtn.setAttribute('aria-label', 'Sæt video på pause'); }
        else { video.pause(); pauseBtn.setAttribute('aria-label', 'Afspil video'); }
      });
    }
  }

  /* ---------- Mega-menu (fx Ydelser) ----------
     Menupunktet er et link til siden selv; pilen ved siden af åbner kortene under headeren.
     Med mus åbnes de også, når man holder over punktet, og lukkes lidt efter, man har forladt
     både punkt og panel. Lukkes ellers med Escape, ved klik udenfor, eller når en anden åbnes. */
  var megaButtons = document.querySelectorAll('[data-mega-open]');
  if (megaButtons.length) {
    var openMega = null;
    var openedAt = 0;
    var closeTimer = null;
    var canHover = window.matchMedia && window.matchMedia('(hover: hover) and (pointer: fine)').matches;
    var closeMega = function (focusButton) {
      clearTimeout(closeTimer);
      if (!openMega) return;
      var panel = document.getElementById(openMega.getAttribute('aria-controls'));
      if (panel) panel.hidden = true;
      openMega.setAttribute('aria-expanded', 'false');
      if (focusButton) openMega.focus();
      openMega = null;
    };
    var showMega = function (button) {
      clearTimeout(closeTimer);
      if (openMega === button) return;
      closeMega(false);
      document.getElementById(button.getAttribute('aria-controls')).hidden = false;
      button.setAttribute('aria-expanded', 'true');
      openMega = button;
      openedAt = Date.now();
    };
    var closeSoon = function () {
      clearTimeout(closeTimer);
      closeTimer = setTimeout(function () { closeMega(false); }, 180);
    };
    megaButtons.forEach(function (button) {
      var panel = document.getElementById(button.getAttribute('aria-controls'));
      if (!panel) return;
      var item = button.closest('[data-mega-item]');
      button.addEventListener('click', function (e) {
        e.stopPropagation();
        // Et klik lige efter hover-åbningen skal ikke lukke panelet igen.
        if (openMega === button && Date.now() - openedAt > 400) closeMega(false);
        else showMega(button);
      });
      panel.addEventListener('click', function (e) { e.stopPropagation(); });
      if (canHover) {
        [item, panel].forEach(function (el) {
          if (!el) return;
          el.addEventListener('mouseenter', function () { showMega(button); });
          el.addEventListener('mouseleave', closeSoon);
        });
      } else {
        panel.addEventListener('mouseleave', function () { closeMega(false); });
      }
    });
    document.addEventListener('click', function () { closeMega(false); });
    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape') closeMega(true);
    });
  }

  /* ---------- Undermenu i mobilmenuen ---------- */
  document.querySelectorAll('[data-sub-open]').forEach(function (button) {
    var list = document.getElementById(button.getAttribute('aria-controls'));
    if (!list) return;
    button.addEventListener('click', function () {
      var open = list.hidden;
      list.hidden = !open;
      button.setAttribute('aria-expanded', open ? 'true' : 'false');
    });
  });

  /* ---------- Karrusel (anmeldelser) ----------
     Uden JavaScript står alle citater under hinanden. Her vises ét ad gangen med pile og
     prikker; skiftet læses op (aria-live på sporet). */
  document.querySelectorAll('[data-carousel]').forEach(function (carousel) {
    var slides = carousel.querySelectorAll('[data-slide]');
    var controls = carousel.querySelector('[data-carousel-controls]');
    if (slides.length < 2 || !controls) return;
    var dots = carousel.querySelectorAll('[data-carousel-dot]');
    var current = 0;
    var show = function (index) {
      current = (index + slides.length) % slides.length;
      slides.forEach(function (slide, i) { slide.hidden = i !== current; });
      dots.forEach(function (dot, i) {
        if (i === current) dot.setAttribute('aria-current', 'true');
        else dot.removeAttribute('aria-current');
      });
    };
    controls.hidden = false;
    carousel.classList.add('is-carousel');
    carousel.querySelector('[data-carousel-prev]').addEventListener('click', function () { show(current - 1); });
    carousel.querySelector('[data-carousel-next]').addEventListener('click', function () { show(current + 1); });
    dots.forEach(function (dot, i) { dot.addEventListener('click', function () { show(i); }); });
    show(0);
  });

  /* ---------- Cookie-samtykke (i stil med Cookiebot) ----------
     Popuppet vises for alle, indtil de har valgt. Valget gemmes i en førsteparts-cookie i
     6 måneder som de tilladte kategorier, fx "statistik" eller "nodvendige".
     Intet fra Google hentes, før en kategori er tilladt - og kun hvis der er sat et ID på Forside.
     Google får besked om præcis hvad der er tilladt (Consent Mode): statistik styrer
     analytics_storage, og annonce-signalerne er altid afvist. Trækkes et ja tilbage, slettes
     Analytics' cookies, og siden indlæses igen uden Google. */
  var consent = document.querySelector('[data-consent]');
  if (consent) {
    var CONSENT_COOKIE = 'je_samtykke';
    var HALF_YEAR = 60 * 60 * 24 * 182;
    var OPTIONAL = ['statistik'];

    var stored = function () {
      var match = document.cookie.match(/(?:^|; )je_samtykke=([^;]*)/);
      if (!match) return null;
      return match[1].split('.').filter(function (key) { return OPTIONAL.indexOf(key) !== -1; });
    };

    var remember = function (allowed) {
      var value = allowed.length ? allowed.join('.') : 'nodvendige';
      document.cookie = CONSENT_COOKIE + '=' + value + '; path=/; max-age=' + HALF_YEAR + '; SameSite=Lax' +
        (location.protocol === 'https:' ? '; Secure' : '');
    };

    var toggles = consent.querySelectorAll('[data-consent-category]');
    var showChoice = function (allowed) {
      toggles.forEach(function (box) {
        if (!box.disabled) box.checked = allowed.indexOf(box.getAttribute('data-consent-category')) !== -1;
      });
    };

    var tagLoaded = false;
    var loadTag = function (allowed) {
      var id = consent.getAttribute('data-tag-id');
      // Intet Google-ID på Forside endnu: valget gemmes, men der er intet at indlæse.
      if (tagLoaded || !id || !allowed.length) return;
      tagLoaded = true;
      window['ga-disable-' + id] = false;
      var stats = allowed.indexOf('statistik') !== -1 ? 'granted' : 'denied';
      // Ingen marketing: annonce-signalerne er altid nej, så et ja til statistik aldrig
      // bliver til annoncebrug hos Google.
      var ads = 'denied';
      var tagManager = consent.getAttribute('data-tag-kind') === 'gtm';
      window.dataLayer = window.dataLayer || [];
      var gtag = function () { window.dataLayer.push(arguments); };
      window.gtag = gtag;
      gtag('consent', 'default', {
        analytics_storage: stats, ad_storage: ads, ad_user_data: ads, ad_personalization: ads
      });
      var script = document.createElement('script');
      script.async = true;
      if (tagManager) {
        window.dataLayer.push({ 'gtm.start': Date.now(), event: 'gtm.js' });
        script.src = 'https://www.googletagmanager.com/gtm.js?id=' + encodeURIComponent(id);
      } else {
        gtag('js', new Date());
        gtag('config', id);
        script.src = 'https://www.googletagmanager.com/gtag/js?id=' + encodeURIComponent(id);
      }
      document.head.appendChild(script);
    };

    // Googles cookies ligger på hele domænet, så de kan være sat fra www. eller et tidligere
    // besøg, selvom Analytics aldrig er indlæst på denne side. De slettes derfor altid, når der
    // ikke er sagt ja til statistik - ikke kun når tagget kører her.
    var forgetGoogle = function () {
      // Kører tagget på siden, stoppes det først, så det ikke skriver cookies'ene tilbage.
      // Ellers røres der ikke ved det, så et ja bagefter på samme side virker med det samme.
      var id = consent.getAttribute('data-tag-id');
      if (tagLoaded && id) {
        window['ga-disable-' + id] = true;
        window.gtag('consent', 'update', { analytics_storage: 'denied' });
      }
      var parts = location.hostname.split('.');
      document.cookie.split('; ').forEach(function (cookie) {
        var name = cookie.split('=')[0];
        if (!/^(_ga|_gid|_gat|_gcl)/.test(name)) return;
        document.cookie = name + '=; path=/; max-age=0';
        for (var i = 0; i < parts.length - 1; i++) {
          document.cookie = name + '=; path=/; max-age=0; domain=.' + parts.slice(i).join('.');
        }
      });
    };

    var choose = function (allowed) {
      var before = stored() || [];
      var withdrawn = before.some(function (key) { return allowed.indexOf(key) === -1; });
      remember(allowed);
      showChoice(allowed);
      consent.hidden = true;
      if (allowed.indexOf('statistik') === -1) forgetGoogle();
      if (tagLoaded && withdrawn) {
        location.reload();
      } else {
        loadTag(allowed);
      }
    };

    // Serveren viser popuppet fra start, når der ikke er truffet et valg; her sikres det samme.
    var given = stored();
    if (given) {
      consent.hidden = true;
      showChoice(given);
      if (given.indexOf('statistik') === -1) forgetGoogle();
      loadTag(given);
    } else {
      consent.hidden = false;
    }

    consent.querySelectorAll('[data-consent-all]').forEach(function (button) {
      button.addEventListener('click', function () {
        choose(button.getAttribute('data-consent-all') === 'ja' ? OPTIONAL.slice() : []);
      });
    });

    var selected = consent.querySelector('[data-consent-selected]');
    if (selected) {
      selected.addEventListener('click', function () {
        var allowed = [];
        toggles.forEach(function (box) {
          var key = box.getAttribute('data-consent-category');
          if (box.checked && OPTIONAL.indexOf(key) !== -1) allowed.push(key);
        });
        choose(allowed);
      });
    }

    var more = consent.querySelector('[data-consent-details]');
    var details = consent.querySelector('#consent-details');
    if (more && details) {
      more.addEventListener('click', function () {
        details.hidden = !details.hidden;
        more.setAttribute('aria-expanded', String(!details.hidden));
        more.textContent = details.hidden ? 'Vis detaljer' : 'Skjul detaljer';
      });
    }

    document.querySelectorAll('[data-consent-open]').forEach(function (button) {
      button.addEventListener('click', function () {
        consent.hidden = false;
        var first = consent.querySelector('button, input:not([disabled])');
        if (first) first.focus();
      });
    });
  }
})();
