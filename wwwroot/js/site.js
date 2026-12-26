/* ==========================================================================
   FoodRescue — Client UI Enhancements
   Splash fan interactivity, auto-hiding countdown timers, OTP inputs & modals
   ========================================================================== */

(function (window, document) {
  'use strict';

  function formatCountdown(deadlineMs) {
    const diff = deadlineMs - Date.now();
    if (diff <= 0) return { expired: true, urgent: false, text: '00:00' };

    const totalSec = Math.floor(diff / 1000);
    const hrs = Math.floor(totalSec / 3600);
    const mins = Math.floor((totalSec % 3600) / 60);
    const secs = totalSec % 60;
    const pad = (n) => String(n).padStart(2, '0');

    return {
      expired: false,
      urgent: diff <= 45 * 60 * 1000,
      text: hrs > 0 ? `${hrs}h ${pad(mins)}m ${pad(secs)}s` : `${pad(mins)}:${pad(secs)}`
    };
  }

  function hideExpiredCard(node) {
    // Only auto-hide marketplace food cards and hero preview items
    // (keep management tables and reservation history visible).
    const card = node.closest('[data-auto-hide="true"], .fr-food-card, .fr-phone-item');
    if (!card || card.dataset.expiryRemoved === 'true') return;

    card.dataset.expiryRemoved = 'true';
    card.classList.add('is-hiding');
    window.setTimeout(() => {
      card.remove();
      const phoneList = document.querySelector('.fr-phone-list');
      if (phoneList && phoneList.querySelectorAll('.fr-phone-item').length === 0) {
        if (!phoneList.querySelector('.fr-phone-empty')) {
          const empty = document.createElement('div');
          empty.className = 'fr-phone-empty';
          empty.textContent = 'All closing deals have ended. Check back soon!';
          phoneList.appendChild(empty);
        }
      }
    }, 320);
  }

  function initCountdowns() {
    const nodes = Array.from(document.querySelectorAll('[data-deadline-iso]'));
    if (!nodes.length) return;

    function tick() {
      nodes.forEach((node) => {
        if (!document.body.contains(node)) return;
        const ms = Date.parse(node.getAttribute('data-deadline-iso'));
        if (Number.isNaN(ms)) return;

        const info = formatCountdown(ms);
        if (info.expired) {
          node.textContent = 'Expired';
          if (node.dataset.badgeDynamic === 'true') {
            node.classList.remove('fr-badge-urgent', 'fr-badge-emerald');
            node.classList.add('fr-badge-red');
          }
          if (node.dataset.keepExpired !== 'true') {
            hideExpiredCard(node);
          }
          return;
        }

        node.textContent = info.text + (node.dataset.compactTimer === 'true' ? '' : ' left');

        if (node.dataset.badgeDynamic === 'true') {
          node.classList.remove('fr-badge-urgent', 'fr-badge-red', 'fr-badge-emerald');
          if (info.urgent) node.classList.add('fr-badge-urgent');
          else node.classList.add('fr-badge-emerald');
        }
      });
    }

    tick();
    window.setInterval(tick, 1000);
  }

  function initSplashOverlay() {
    const splash = document.getElementById('frSplashOverlay');
    if (!splash) return;

    const SPLASH_KEY = 'fr_splash_seen';
    const enterBtn = document.getElementById('frSplashEnterBtn');
    const stage = document.getElementById('frSplashStage');
    const cards = Array.from(splash.querySelectorAll('.fr-fan-card'));

    // Skip splash if already visited in this browser session
    try {
      if (window.sessionStorage.getItem(SPLASH_KEY) === '1') {
        splash.remove();
        document.body.classList.remove('fr-splash-locked');
        return;
      }
    } catch (_) {
      // Ignore storage errors in restricted browsing modes
    }

    document.body.classList.add('fr-splash-locked');

    function dismissSplash() {
      try {
        window.sessionStorage.setItem(SPLASH_KEY, '1');
      } catch (_) {}
      splash.classList.add('is-leaving');
      document.body.classList.remove('fr-splash-locked');
      window.setTimeout(() => splash.remove(), 700);
    }

    if (enterBtn) {
      enterBtn.addEventListener('click', dismissSplash);
    }

    // Smooth hover lift, straighten, scale, and cursor tilt on all 7 fan cards
    if (stage && cards.length) {
      const centerIdx = (cards.length - 1) / 2;

      cards.forEach((card) => {
        card.addEventListener('mouseenter', () => {
          card.classList.add('is-active');
        });

        card.addEventListener('mousemove', (e) => {
          const rect = card.getBoundingClientRect();
          const x = (e.clientX - rect.left) / rect.width - 0.5;
          const y = (e.clientY - rect.top) / rect.height - 0.5;
          const tiltY = x * 14;
          const tiltX = -y * 12;
          card.style.transform = `translateY(-24px) rotate(0deg) rotateX(${tiltX.toFixed(1)}deg) rotateY(${tiltY.toFixed(1)}deg) scale(1.08)`;
        });

        card.addEventListener('mouseleave', () => {
          card.classList.remove('is-active');
          card.style.transform = '';
        });

        card.addEventListener('focus', () => {
          card.classList.add('is-active');
          card.style.transform = 'translateY(-24px) rotate(0deg) scale(1.08)';
        });

        card.addEventListener('blur', () => {
          card.classList.remove('is-active');
          card.style.transform = '';
        });
      });

      // Gentle horizontal parallax across the 7-card arc
      stage.addEventListener('mousemove', (e) => {
        const rect = stage.getBoundingClientRect();
        const nx = (e.clientX - rect.left) / rect.width - 0.5;
        cards.forEach((card, idx) => {
          if (card.classList.contains('is-active')) return;
          const depth = (idx - centerIdx) * 4.5;
          card.style.marginLeft = `${-20 + nx * depth * 0.45}px`;
        });
      });

      stage.addEventListener('mouseleave', () => {
        cards.forEach((card) => {
          card.style.marginLeft = '';
        });
      });
    }
  }

  function initOtpSixBoxes() {
    const boxes = Array.from(document.querySelectorAll('.fr-otp-digit'));
    const hiddenInput = document.getElementById('frHiddenOtpCode');
    if (!boxes.length || !hiddenInput) return;

    function syncHidden() {
      hiddenInput.value = boxes.map((b) => b.value.trim()).join('');
    }

    boxes.forEach((box, idx) => {
      box.addEventListener('input', (e) => {
        const val = e.target.value.replace(/\D/g, '');
        e.target.value = val.slice(-1);
        syncHidden();
        if (val && idx < boxes.length - 1) boxes[idx + 1].focus();
      });

      box.addEventListener('keydown', (e) => {
        if (e.key === 'Backspace' && !box.value && idx > 0) {
          boxes[idx - 1].focus();
        }
      });

      box.addEventListener('paste', (e) => {
        const pasted = (e.clipboardData || window.clipboardData)
          .getData('text')
          .replace(/\D/g, '')
          .slice(0, 6);
        if (pasted.length === 6) {
          e.preventDefault();
          boxes.forEach((b, i) => { b.value = pasted[i] || ''; });
          syncHidden();
          boxes[5].focus();
        }
      });
    });

    boxes[0].focus();
  }

  function initRegisterRoleToggle() {
    const buttons = document.querySelectorAll('[data-register-role]');
    const roleInput = document.getElementById('Role');
    const shopFields = document.getElementById('frShopFieldsWrap');
    if (!buttons.length || !roleInput || !shopFields) return;

    function applyRole(role) {
      roleInput.value = role;
      buttons.forEach((b) => b.classList.toggle('active', b.getAttribute('data-register-role') === role));
      shopFields.classList.toggle('fr-hidden', role !== 'Shopkeeper');
    }

    buttons.forEach((btn) => {
      btn.addEventListener('click', () => applyRole(btn.getAttribute('data-register-role')));
    });

    applyRole(roleInput.value || 'Customer');
  }

  function initReservationModal() {
    const backdrop = document.getElementById('frReserveModalBackdrop');
    if (!backdrop) return;

    const closeBtn = document.getElementById('frReserveCloseBtn');
    const minusBtn = document.getElementById('frQtyMinusBtn');
    const plusBtn = document.getElementById('frQtyPlusBtn');
    const qtyDisplay = document.getElementById('frQtyVal');
    const qtyInput = document.getElementById('frReserveQuantityInput');
    const listingIdInput = document.getElementById('frReserveListingIdInput');
    const totalEl = document.getElementById('frReserveTotalCash');

    let maxStock = 1;
    let unitPrice = 0;
    let currentQty = 1;

    function updateTotals() {
      qtyDisplay.textContent = currentQty;
      qtyInput.value = currentQty;
      totalEl.textContent = 'Rs. ' + (unitPrice * currentQty).toLocaleString('en-PK');
      minusBtn.disabled = currentQty <= 1;
      plusBtn.disabled = currentQty >= maxStock;
    }

    document.querySelectorAll('[data-open-reserve]').forEach((btn) => {
      btn.addEventListener('click', () => {
        listingIdInput.value = btn.getAttribute('data-listing-id');
        document.getElementById('frReserveItemName').textContent = btn.getAttribute('data-title');
        document.getElementById('frReserveShopInfo').textContent = btn.getAttribute('data-shop');
        document.getElementById('frReserveImg').src = btn.getAttribute('data-image');
        unitPrice = Number(btn.getAttribute('data-price')) || 0;
        maxStock = Number(btn.getAttribute('data-stock')) || 1;
        document.getElementById('frReserveDiscPrice').textContent = 'Rs. ' + unitPrice.toLocaleString('en-PK');
        document.getElementById('frReserveOrigPrice').textContent = 'Rs. ' + Number(btn.getAttribute('data-orig-price')).toLocaleString('en-PK');
        document.getElementById('frReserveStockNote').textContent = `${maxStock} available • Cash at counter`;

        currentQty = 1;
        updateTotals();
        backdrop.classList.add('open');
      });
    });

    minusBtn.addEventListener('click', () => {
      if (currentQty > 1) {
        currentQty -= 1;
        updateTotals();
      }
    });

    plusBtn.addEventListener('click', () => {
      if (currentQty < maxStock) {
        currentQty += 1;
        updateTotals();
      }
    });

    closeBtn.addEventListener('click', () => backdrop.classList.remove('open'));
    backdrop.addEventListener('click', (e) => {
      if (e.target === backdrop) backdrop.classList.remove('open');
    });
  }

  function initReportModal() {
    const backdrop = document.getElementById('frReportModalBackdrop');
    if (!backdrop) return;

    const closeBtn = document.getElementById('frReportCloseBtn');
    const idInput = document.getElementById('frReportListingIdInput');
    const titleLabel = document.getElementById('frReportListingTitle');

    document.querySelectorAll('[data-open-report]').forEach((btn) => {
      btn.addEventListener('click', () => {
        idInput.value = btn.getAttribute('data-listing-id');
        titleLabel.textContent = btn.getAttribute('data-title');
        backdrop.classList.add('open');
      });
    });

    closeBtn.addEventListener('click', () => backdrop.classList.remove('open'));
    backdrop.addEventListener('click', (e) => {
      if (e.target === backdrop) backdrop.classList.remove('open');
    });
  }

  function initImagePreview() {
    const input = document.getElementById('frImageFileInput');
    const preview = document.getElementById('frImageFilePreview');
    if (!input || !preview) return;

    input.addEventListener('change', (e) => {
      const file = e.target.files[0];
      if (!file) return;
      const reader = new FileReader();
      reader.onload = () => {
        preview.src = reader.result;
        preview.classList.remove('fr-hidden');
      };
      reader.readAsDataURL(file);
    });
  }

  function initUserAvatarMenu() {
    const btn = document.getElementById('frAvatarBtn');
    const wrap = btn ? btn.closest('.fr-avatar-wrap') : null;
    if (!btn || !wrap) return;

    function closeMenu() {
      wrap.classList.remove('is-open');
      btn.setAttribute('aria-expanded', 'false');
    }

    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      const willOpen = !wrap.classList.contains('is-open');
      wrap.classList.toggle('is-open', willOpen);
      btn.setAttribute('aria-expanded', String(willOpen));
    });

    document.addEventListener('click', (e) => {
      if (!wrap.contains(e.target)) closeMenu();
    });

    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape') closeMenu();
    });
  }

  function initScrollReveal() {
    const targets = Array.from(document.querySelectorAll('.fr-reveal'));
    if (!targets.length) return;

    if (!('IntersectionObserver' in window)) {
      targets.forEach((el) => el.classList.add('is-visible'));
      return;
    }

    const observer = new IntersectionObserver(
      (entries, obs) => {
        entries.forEach((entry) => {
          if (!entry.isIntersecting) return;
          const el = entry.target;
          const delay = Number(el.getAttribute('data-reveal-delay')) || 0;
          window.setTimeout(() => {
            el.classList.add('is-visible');
          }, delay);
          obs.unobserve(el);
        });
      },
      { threshold: 0.14, rootMargin: '0px 0px -36px 0px' }
    );

    targets.forEach((el) => observer.observe(el));
  }

  function initMobileNav() {
    const btn = document.getElementById('frMobileMenuBtn');
    const nav = document.querySelector('.fr-navbar');
    if (btn && nav) {
      btn.addEventListener('click', () => nav.classList.toggle('mobile-open'));
    }
  }

  document.addEventListener('DOMContentLoaded', function () {
    initSplashOverlay();
    initScrollReveal();
    initMobileNav();
    initUserAvatarMenu();
    initCountdowns();
    initOtpSixBoxes();
    initRegisterRoleToggle();
    initReservationModal();
    initReportModal();
    initImagePreview();
  });
})(window, document);

