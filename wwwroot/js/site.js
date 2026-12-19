/* ==========================================================================
   FoodRescue — Client UI Enhancements (Zero Mock Data / Zero Fake State)
   Handles countdown timers, OTP inputs, reservation modal stepper, and previews
   ========================================================================== */

(function (window, document) {
  'use strict';

  function formatCountdown(deadlineMs) {
    const diff = deadlineMs - Date.now();
    if (diff <= 0) return { expired: true, urgent: false, text: 'Expired' };

    const totalSec = Math.floor(diff / 1000);
    const hrs = Math.floor(totalSec / 3600);
    const mins = Math.floor((totalSec % 3600) / 60);
    const secs = totalSec % 60;
    const pad = (n) => String(n).padStart(2, '0');

    return {
      expired: false,
      urgent: diff <= 45 * 60 * 1000,
      text: hrs > 0 ? `${hrs}h ${pad(mins)}m ${pad(secs)}s left` : `${pad(mins)}m ${pad(secs)}s left`
    };
  }

  function initCountdowns() {
    const nodes = document.querySelectorAll('[data-deadline-iso]');
    if (!nodes.length) return;

    function tick() {
      nodes.forEach((node) => {
        const ms = Date.parse(node.getAttribute('data-deadline-iso'));
        if (Number.isNaN(ms)) return;
        const info = formatCountdown(ms);
        node.textContent = info.text;

        if (node.dataset.badgeDynamic === 'true') {
          node.classList.remove('fr-badge-urgent', 'fr-badge-red', 'fr-badge-emerald');
          if (info.expired) node.classList.add('fr-badge-red');
          else if (info.urgent) node.classList.add('fr-badge-urgent');
          else node.classList.add('fr-badge-emerald');
        }
      });
    }

    tick();
    setInterval(tick, 1000);
  }

  function initMobileNav() {
    const btn = document.getElementById('frMobileMenuBtn');
    const nav = document.querySelector('.fr-navbar');
    if (btn && nav) {
      btn.addEventListener('click', () => nav.classList.toggle('mobile-open'));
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

  document.addEventListener('DOMContentLoaded', function () {
    initMobileNav();
    initCountdowns();
    initOtpSixBoxes();
    initRegisterRoleToggle();
    initReservationModal();
    initReportModal();
    initImagePreview();
  });
})(window, document);
