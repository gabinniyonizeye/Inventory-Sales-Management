// Global enterprise navigation with Dark/Light Theme, EN/FR/RW Language, and Branch Switcher.
const header = document.getElementById("site-header");
header.innerHTML = `
  <nav class="navbar navbar-expand-lg app-header">
    <div class="container-fluid px-lg-4">
      <a class="navbar-brand app-brand" href="/"><span class="brand-mark small-mark">IS</span> <span data-i18n="brandName">Inventory &amp; Sales</span></a>
      <div class="d-flex align-items-center gap-2 order-lg-3 ms-auto ms-lg-3 header-controls">
        <select id="nav-branch-select" class="form-select form-select-sm header-control-select" data-i18n-title="switchBranchTitle" title="Active branch filter" hidden></select>
        <select id="nav-lang-select" class="form-select form-select-sm header-control-select" aria-label="Language" data-i18n-title="switchLangTitle" title="Switch language">
          <option value="en">EN</option>
          <option value="fr">FR</option>
          <option value="rw">RW</option>
        </select>
        <button id="nav-theme-toggle" class="btn btn-outline-secondary btn-sm theme-toggle-btn" type="button" data-i18n-title="switchThemeTitle" title="Switch light / dark theme">
          <span id="nav-theme-icon" aria-hidden="true">🌙</span>
          <span id="nav-theme-label" class="d-none d-sm-inline">Dark</span>
        </button>
        <button class="navbar-toggler" type="button" data-bs-toggle="collapse" data-bs-target="#main-navigation" aria-controls="main-navigation" aria-expanded="false" aria-label="Toggle navigation"><span class="navbar-toggler-icon"></span></button>
      </div>
      <div class="collapse navbar-collapse order-lg-2" id="main-navigation" hidden>
        <ul class="navbar-nav me-auto gap-lg-1">
          <li class="nav-item"><a class="nav-link" href="/" data-i18n="navOverview">Overview</a></li>
          <li class="nav-item dropdown"><a class="nav-link dropdown-toggle" href="#" role="button" data-bs-toggle="dropdown" aria-expanded="false" data-i18n="navSales">Sales</a><ul class="dropdown-menu"><li><a class="dropdown-item" href="/sales.html?v=3" data-i18n="navNewSale">New sale</a></li><li><a class="dropdown-item" href="/sales-history.html?v=3" data-i18n="navSalesHistory">Sales history</a></li></ul></li>
          <li class="nav-item dropdown"><a class="nav-link dropdown-toggle" href="#" role="button" data-bs-toggle="dropdown" aria-expanded="false" data-i18n="navInventory">Inventory</a><ul class="dropdown-menu"><li><a class="dropdown-item" href="/products.html?v=3" data-i18n="navProducts">Products</a></li><li><a class="dropdown-item" href="/products.html?v=3#categories-section" data-i18n="navCategories">Categories</a></li><li><a class="dropdown-item" href="/stock.html?v=3#batches-section" data-i18n="navBatches">Stock batches</a></li><li class="admin-only"><a class="dropdown-item" href="/stock.html?v=3#suppliers-section" data-i18n="navSuppliers">Suppliers</a></li><li class="admin-only"><a class="dropdown-item" href="/stock.html?v=3#receive-section" data-i18n="navReceiveStock">Receive stock</a></li><li class="admin-only"><a class="dropdown-item" href="/stock.html?v=3#receipts-section" data-i18n="navReceiptHistory">Receipt history</a></li></ul></li>
          <li class="nav-item"><a class="nav-link" href="/branches.html?v=1" data-i18n="navBranches">Branches</a></li>
          <li class="nav-item dropdown"><a class="nav-link dropdown-toggle" href="#" role="button" data-bs-toggle="dropdown" aria-expanded="false" data-i18n="navReports">Reports</a><ul class="dropdown-menu"><li><a class="dropdown-item" href="/reports.html?v=4#sales-report" data-i18n="navSalesReport">Sales report</a></li><li><a class="dropdown-item" href="/reports.html?v=4#inventory-report" data-i18n="navInventoryReport">Inventory report</a></li></ul></li>
          <li class="nav-item"><a class="nav-link" href="/reports.html?v=4#alerts-section"><span data-i18n="navAlerts">Alerts</span> <span class="badge text-bg-danger" id="nav-alert-count" hidden></span></a></li>
          <li class="nav-item admin-only"><a class="nav-link" href="/users.html?v=3" data-i18n="navUsers">Users</a></li>
        </ul>
        <div class="d-flex align-items-center gap-2"><span id="nav-user" class="small text-secondary text-nowrap"></span><button id="nav-logout" class="btn btn-outline-secondary btn-sm text-nowrap" type="button" data-i18n="navSignOut">Sign out</button></div>
      </div>
    </div>
  </nav>`;

let navigationTimer;

function syncThemeToggleUi() {
  const isDark = window.ismTheme && window.ismTheme.get() === "dark";
  const icon = document.getElementById("nav-theme-icon");
  const label = document.getElementById("nav-theme-label");
  if (icon) icon.textContent = isDark ? "☀️" : "🌙";
  if (label) {
    const key = isDark ? "themeLight" : "themeDark";
    label.textContent = typeof window.t === "function" ? window.t(key) : (isDark ? "Light" : "Dark");
  }
}

function initHeaderControls() {
  const langSelect = document.getElementById("nav-lang-select");
  if (langSelect && window.ismI18n) {
    langSelect.value = window.ismI18n.get();
    langSelect.addEventListener("change", function () {
      window.ismI18n.set(langSelect.value);
      syncThemeToggleUi();
      refreshBranchSelectAllOption();
    });
  }

  const themeBtn = document.getElementById("nav-theme-toggle");
  if (themeBtn && window.ismTheme) {
    syncThemeToggleUi();
    themeBtn.addEventListener("click", function () {
      window.ismTheme.toggle();
      syncThemeToggleUi();
    });
  }

  const branchSelect = document.getElementById("nav-branch-select");
  if (branchSelect) {
    branchSelect.addEventListener("change", function () {
      if (typeof window.setSelectedBranchId === "function") {
        window.setSelectedBranchId(branchSelect.value || null);
      }
    });
  }

  if (window.ismI18n) window.ismI18n.apply(header);
  syncThemeToggleUi();
}

function refreshBranchSelectAllOption() {
  const branchSelect = document.getElementById("nav-branch-select");
  if (!branchSelect || branchSelect.options.length === 0) return;
  if (branchSelect.options[0].value === "") {
    branchSelect.options[0].textContent = typeof window.t === "function" ? window.t("allBranches") : "All branches";
  }
}

async function populateNavBranches() {
  const branchSelect = document.getElementById("nav-branch-select");
  if (!branchSelect) return;
  try {
    const response = await fetch("/api/branches");
    if (!response.ok) return;
    const branches = await response.json();
    const active = branches.filter((b) => b.isActive);
    branchSelect.replaceChildren();

    const allOpt = document.createElement("option");
    allOpt.value = "";
    allOpt.textContent = typeof window.t === "function" ? window.t("allBranches") : "All branches";
    branchSelect.appendChild(allOpt);

    for (const b of active) {
      const opt = document.createElement("option");
      opt.value = String(b.branchId);
      opt.textContent = `${b.branchCode} · ${b.city}`;
      branchSelect.appendChild(opt);
    }

    const current = typeof window.getSelectedBranchId === "function" ? window.getSelectedBranchId() : null;
    if (current && active.some((b) => b.branchId === current)) {
      branchSelect.value = String(current);
    } else {
      branchSelect.value = "";
    }
    branchSelect.hidden = active.length === 0;
  } catch (_) {
    /* Non-critical if branches endpoint unavailable */
  }
}

// Share a single /api/auth/me request across navigation, app, and assistant scripts on page load.
window.getCurrentUserOnce = function (forceRefresh) {
  if (forceRefresh || !window.__currentUserPromise) {
    window.__currentUserPromise = fetch("/api/auth/me")
      .then((response) => (response.ok ? response.json() : null))
      .catch(() => null);
  }
  return window.__currentUserPromise;
};

window.clearCurrentUserCache = function () {
  window.__currentUserPromise = null;
};

window.setNavigationAlertCount = function (count) {
  const badge = document.getElementById("nav-alert-count");
  if (!badge) return;
  badge.textContent = count;
  badge.hidden = !count;
};

function isOverviewPage() {
  return location.pathname === "/" || location.pathname === "/index.html";
}

async function updateNavigation(user, options) {
  const menu = document.getElementById("main-navigation");
  const toggle = header.querySelector(".navbar-toggler");
  const branchSelect = document.getElementById("nav-branch-select");
  clearInterval(navigationTimer);
  menu.hidden = !user;
  toggle.hidden = !user;
  if (branchSelect && !user) branchSelect.hidden = true;
  if (typeof window.syncAssistantWidget === "function") {
    window.syncAssistantWidget(user);
  }
  if (!user) {
    window.setNavigationAlertCount(0);
    return;
  }
  document.getElementById("nav-user").textContent =
    user.fullName + " · " + user.role;
  for (const element of header.querySelectorAll(".admin-only"))
    element.hidden = user.role !== "Administrator";

  populateNavBranches();

  const skipAlertFetch = options && options.skipAlertFetch;
  if (!skipAlertFetch && !isOverviewPage()) {
    await refreshNavigationAlerts();
  }
  navigationTimer = setInterval(function () {
    if (!isOverviewPage()) refreshNavigationAlerts();
  }, 30000);
}

async function refreshNavigationAlerts() {
  try {
    const response = await fetch("/api/overview/dashboard");
    if (!response.ok) return;
    const data = await response.json();
    const count = data.low.length + data.near.length + data.expired.length;
    window.setNavigationAlertCount(count);
  } catch (_) {
    /* Keep navigation usable if the server is unavailable. */
  }
}

document
  .getElementById("nav-logout")
  .addEventListener("click", async function () {
    try {
      const response = await fetch("/api/auth/logout", { method: "POST" });
      if (!response.ok && response.status !== 401)
        throw new Error("Sign out failed.");
      window.clearCurrentUserCache();
      if (isOverviewPage()) {
        if (typeof showLogin === "function") showLogin();
      } else location.href = "/";
    } catch (_) {
      alert("Could not sign out. Please try again.");
    }
  });

initHeaderControls();

async function startNavigation() {
  const user = await window.getCurrentUserOnce();
  await updateNavigation(user, { skipAlertFetch: isOverviewPage() });
}
startNavigation();
