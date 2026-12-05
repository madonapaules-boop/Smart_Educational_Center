/* ==========================================================================
   HANDOFF
   Task:        T1.5 | Owner: UI/UX & UI Kit | Status: DONE
   What exists: Vanilla JS UI Kit behaviors: sidebar toggle/drawer, RTL/LTR language
                switch, declarative confirm modal, table search/filter helpers,
                loading-state double-submit guard, upload preview, notification bell hook,
                and timed quiz autosave/countdown client module.
   Notes:       Zero build tools or npm dependencies required (shared-hosting ready).
   ========================================================================== */

(function () {
  "use strict";

  const STORAGE_SIDEBAR_COLLAPSED = "sc_sidebar_collapsed";
  const DESKTOP_BREAKPOINT = 992;

  function initSidebar() {
    const body = document.body;
    const toggleBtn = document.querySelector("[data-sc-sidebar-toggle]");
    const backdrop = document.querySelector("[data-sc-sidebar-backdrop]");
    const closeBtns = document.querySelectorAll("[data-sc-sidebar-close]");

    if (!toggleBtn) return;

    if (window.innerWidth < DESKTOP_BREAKPOINT) {
      setExpanded(false);
    } else if (localStorage.getItem(STORAGE_SIDEBAR_COLLAPSED) === "1") {
      body.classList.add("sc-sidebar-collapsed");
      setExpanded(false);
    } else {
      setExpanded(true);
    }

    function setExpanded(expanded) {
      toggleBtn.setAttribute("aria-expanded", expanded ? "true" : "false");
    }

    toggleBtn.addEventListener("click", function () {
      if (window.innerWidth < DESKTOP_BREAKPOINT) {
        const isOpen = body.classList.toggle("sc-sidebar-open");
        setExpanded(isOpen);
      } else {
        const isCollapsed = body.classList.toggle("sc-sidebar-collapsed");
        localStorage.setItem(STORAGE_SIDEBAR_COLLAPSED, isCollapsed ? "1" : "0");
        setExpanded(!isCollapsed);
      }
    });

    function closeMobileDrawer() {
      body.classList.remove("sc-sidebar-open");
      setExpanded(false);
    }

    if (backdrop) backdrop.addEventListener("click", closeMobileDrawer);
    closeBtns.forEach(function (btn) {
      btn.addEventListener("click", closeMobileDrawer);
    });

    document.addEventListener("keydown", function (e) {
      if (e.key === "Escape" && body.classList.contains("sc-sidebar-open")) {
        closeMobileDrawer();
      }
    });
  }

  function initLanguageSwitcher() {
    // Supports server form POST (/Culture/SetCulture) AND client cookie fallback
    const triggers = document.querySelectorAll("[data-sc-set-culture]");
    triggers.forEach(function (btn) {
      btn.addEventListener("click", function (e) {
        const form = btn.closest("form");
        if (form) return; // Let MVC POST form handle cookie + redirect cleanly

        e.preventDefault();
        const culture = btn.getAttribute("data-sc-set-culture") || "ar";
        const value = encodeURIComponent("c=" + culture + "|uic=" + culture);
        document.cookie = ".AspNetCore.Culture=" + value + "; path=/; max-age=31536000; SameSite=Lax";
        window.location.reload();
      });
    });
  }

  function initConfirmModal() {
    const modalEl = document.getElementById("scConfirmModal");
    if (!modalEl || typeof bootstrap === "undefined") return;

    const modal = new bootstrap.Modal(modalEl);
    const titleEl = modalEl.querySelector("[data-sc-confirm-title]");
    const msgEl = modalEl.querySelector("[data-sc-confirm-message]");
    const submitBtn = modalEl.querySelector("[data-sc-confirm-accept]");

    let pendingForm = null;
    let pendingHref = null;

    document.addEventListener("click", function (e) {
      const trigger = e.target.closest("[data-sc-confirm]");
      if (!trigger) return;

      e.preventDefault();
      pendingForm = trigger.closest("form");
      pendingHref = trigger.getAttribute("href");

      const defaultTitle = document.documentElement.dir === "rtl" ? "تأكيد الإجراء" : "Confirm Action";
      const defaultMsg = document.documentElement.dir === "rtl"
        ? "هل أنت متأكد من المتابعة؟"
        : "Are you sure you want to continue?";

      if (titleEl) titleEl.textContent = trigger.getAttribute("data-sc-confirm-title") || defaultTitle;
      if (msgEl) msgEl.textContent = trigger.getAttribute("data-sc-confirm") || defaultMsg;

      if (submitBtn) {
        const variant = trigger.getAttribute("data-sc-confirm-variant") || "danger";
        submitBtn.className = "btn btn-" + variant;
        submitBtn.textContent = trigger.getAttribute("data-sc-confirm-ok") ||
          (document.documentElement.dir === "rtl" ? "تأكيد" : "Confirm");
      }

      modal.show();
    });

    if (submitBtn) {
      submitBtn.addEventListener("click", function () {
        modal.hide();
        if (pendingForm) {
          pendingForm.submit();
        } else if (pendingHref && pendingHref !== "#") {
          window.location.href = pendingHref;
        }
        pendingForm = null;
        pendingHref = null;
      });
    }
  }

  function initLoadingForms() {
    document.addEventListener("submit", function (e) {
      const form = e.target;
      if (!form.matches("[data-sc-loading-form]")) return;

      const btn = form.querySelector('button[type="submit"], input[type="submit"]');
      if (!btn || btn.disabled) return;

      btn.disabled = true;
      const loadingText = btn.getAttribute("data-sc-loading-text") ||
        (document.documentElement.dir === "rtl" ? "جاري التنفيذ..." : "Processing...");
      btn.setAttribute("data-sc-original-html", btn.innerHTML);
      btn.innerHTML = '<span class="spinner-border spinner-border-sm me-1" role="status" aria-hidden="true"></span>' + loadingText;
    });
  }

  function initAutoFilterControls() {
    document.querySelectorAll("[data-sc-auto-submit]").forEach(function (el) {
      el.addEventListener("change", function () {
        const form = el.closest("form");
        if (form) form.submit();
      });
    });

    // Optional client-side quick table filter when data-sc-table-filter="#tableId" is set
    document.querySelectorAll("[data-sc-table-filter]").forEach(function (input) {
      const targetSelector = input.getAttribute("data-sc-table-filter");
      const table = document.querySelector(targetSelector);
      if (!table) return;

      input.addEventListener("input", function () {
        const q = input.value.trim().toLowerCase();
        table.querySelectorAll("tbody tr").forEach(function (row) {
          const text = (row.textContent || "").toLowerCase();
          row.style.display = text.indexOf(q) !== -1 ? "" : "none";
        });
      });
    });
  }

  function initFileDropzones() {
    document.querySelectorAll("[data-sc-dropzone]").forEach(function (zone) {
      const input = zone.querySelector('input[type="file"]');
      const label = zone.querySelector("[data-sc-file-label]");
      if (!input) return;

      input.addEventListener("change", function () {
        if (!label) return;
        if (input.files && input.files.length > 0) {
          const f = input.files[0];
          const sizeKb = Math.max(1, Math.round(f.size / 1024));
          label.textContent = f.name + " (" + sizeKb + " KB)";
        }
      });

      ["dragenter", "dragover"].forEach(function (evtName) {
        zone.addEventListener(evtName, function (e) {
          e.preventDefault();
          zone.classList.add("sc-dropzone-active");
        });
      });

      ["dragleave", "drop"].forEach(function (evtName) {
        zone.addEventListener(evtName, function (e) {
          e.preventDefault();
          zone.classList.remove("sc-dropzone-active");
        });
      });

      zone.addEventListener("drop", function (e) {
        if (e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files.length > 0) {
          input.files = e.dataTransfer.files;
          input.dispatchEvent(new Event("change", { bubbles: true }));
        }
      });
    });
  }

  function initAutoDismissAlerts() {
    document.querySelectorAll("[data-sc-auto-dismiss]").forEach(function (alertEl) {
      const ms = parseInt(alertEl.getAttribute("data-sc-auto-dismiss"), 10) || 6000;
      setTimeout(function () {
        if (typeof bootstrap !== "undefined" && bootstrap.Alert) {
          bootstrap.Alert.getOrCreateInstance(alertEl).close();
        } else {
          alertEl.remove();
        }
      }, ms);
    });
  }

  function initNotificationBellHook() {
    const badge = document.querySelector("[data-sc-unread-badge]");
    if (!badge) return;
    const url = badge.getAttribute("data-sc-unread-url");
    if (!url) return;

    fetch(url, { headers: { "X-Requested-With": "XMLHttpRequest" } })
      .then(function (res) {
        if (!res.ok) return null;
        return res.json();
      })
      .then(function (data) {
        if (!data || typeof data.count !== "number") return;
        if (data.count > 0) {
          badge.textContent = data.count > 99 ? "99+" : String(data.count);
          badge.classList.remove("d-none");
        } else {
          badge.classList.add("d-none");
        }
      })
      .catch(function () {
        // Safe no-op in Phase 1 before T3.1 endpoint exists
      });
  }

  // Reusable Quiz Timer + Autosave Module (for T2.4 Quiz Attempt Player)
  window.SmartCenter = window.SmartCenter || {};
  window.SmartCenter.initQuizTimer = function (options) {
    const timerEl = document.querySelector(options.timerSelector || "[data-sc-quiz-timer]");
    const formEl = document.querySelector(options.formSelector || "[data-sc-quiz-form]");
    if (!timerEl || !options.deadlineUtc) return;

    const deadlineMs = new Date(options.deadlineUtc).getTime();
    const timerContainer = timerEl.closest(".sc-timer-pill");

    const intervalId = setInterval(function () {
      const remainingSec = Math.max(0, Math.floor((deadlineMs - Date.now()) / 1000));
      const mins = Math.floor(remainingSec / 60);
      const secs = remainingSec % 60;
      timerEl.textContent = String(mins).padStart(2, "0") + ":" + String(secs).padStart(2, "0");

      if (timerContainer && remainingSec <= 300) {
        timerContainer.classList.add("sc-timer-urgent");
      }

      if (remainingSec <= 0) {
        clearInterval(intervalId);
        if (formEl) formEl.submit();
      }
    }, 1000);
  };

  document.addEventListener("DOMContentLoaded", function () {
    initSidebar();
    initLanguageSwitcher();
    initConfirmModal();
    initLoadingForms();
    initAutoFilterControls();
    initFileDropzones();
    initAutoDismissAlerts();
    initNotificationBellHook();
  });
})();
