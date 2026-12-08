// Executive Navigation Shell with SVG Icons, Active States, Theme, EN/FR/RW Language, and Branch Switcher.
const header = document.getElementById("site-header");
header.innerHTML = `
  <nav class="navbar navbar-expand-xl app-header">
    <div class="container-fluid px-3 px-lg-4">
      <a class="navbar-brand app-brand" href="/">
        <span class="brand-mark small-mark">IS</span>
        <span data-i18n="brandName">Inventory &amp; Sales</span>
      </a>
      <div class="d-flex align-items-center gap-2 order-xl-3 ms-auto ms-xl-2 header-controls">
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
        <button class="navbar-toggler" type="button" data-bs-toggle="collapse" data-bs-target="#main-navigation" aria-controls="main-navigation" aria-expanded="false" aria-label="Toggle navigation" hidden><span class="navbar-toggler-icon"></span></button>
      </div>
      <div class="collapse navbar-collapse order-xl-2 d-none" id="main-navigation" hidden>
        <ul class="navbar-nav me-auto gap-lg-1">
          <li class="nav-item">
            <a class="nav-link" data-nav-match="/" href="/">
              <svg class="nav-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="3" y="3" width="7" height="9" rx="1.5"/><rect x="14" y="3" width="7" height="5" rx="1.5"/><rect x="14" y="12" width="7" height="9" rx="1.5"/><rect x="3" y="16" width="7" height="5" rx="1.5"/></svg>
              <span data-i18n="navOverview">Overview</span>
            </a>
          </li>
          <li class="nav-item dropdown">
            <a class="nav-link dropdown-toggle" data-nav-match="/sales.html,/sales-history,/sale-details" href="#" role="button" data-bs-toggle="dropdown" aria-expanded="false">
              <svg class="nav-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="9" cy="21" r="1"/><circle cx="20" cy="21" r="1"/><path d="M1 1h4l2.68 13.39a2 2 0 0 0 2 1.61h9.72a2 2 0 0 0 2-1.61L23 6H6"/></svg>
              <span data-i18n="navSales">Sales</span>
            </a>
            <ul class="dropdown-menu">
              <li><a class="dropdown-item" data-sub-match="/sales.html" href="/sales.html" data-i18n="navNewSale">New sale</a></li>
              <li><a class="dropdown-item" data-sub-match="/sales-history.html" href="/sales-history.html" data-i18n="navSalesHistory">Sales history</a></li>
            </ul>
          </li>
          <li class="nav-item dropdown">
            <a class="nav-link dropdown-toggle" data-nav-match="/products,/categories,/batches,/suppliers,/receive-stock,/receipts,/stock" href="#" role="button" data-bs-toggle="dropdown" aria-expanded="false">
              <svg class="nav-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z"/><polyline points="3.27 6.96 12 12.01 20.73 6.96"/><line x1="12" y1="22.08" x2="12" y2="12"/></svg>
              <span data-i18n="navInventory">Inventory</span>
            </a>
            <ul class="dropdown-menu">
              <li><h6 class="dropdown-header">Catalog</h6></li>
              <li><a class="dropdown-item" data-sub-match="/products.html" href="/products.html" data-i18n="navProducts">Products</a></li>
              <li><a class="dropdown-item" data-sub-match="/categories.html" href="/categories.html" data-i18n="navCategories">Categories</a></li>
              <li><hr class="dropdown-divider" /></li>
              <li><h6 class="dropdown-header">Stock &amp; Inbound</h6></li>
              <li><a class="dropdown-item" data-sub-match="/batches.html" href="/batches.html" data-i18n="navBatches">Stock batches</a></li>
              <li class="admin-only"><a class="dropdown-item" data-sub-match="/suppliers.html" href="/suppliers.html" data-i18n="navSuppliers">Suppliers</a></li>
              <li class="admin-only"><a class="dropdown-item" data-sub-match="/receive-stock.html" href="/receive-stock.html" data-i18n="navReceiveStock">Receive stock</a></li>
              <li class="admin-only"><a class="dropdown-item" data-sub-match="/receipts.html" href="/receipts.html" data-i18n="navReceiptHistory">Receipt history</a></li>
            </ul>
          </li>
          <li class="nav-item">
            <a class="nav-link" data-nav-match="/branches" href="/branches.html">
              <svg class="nav-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"/><line x1="2" y1="12" x2="22" y2="12"/><path d="M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z"/></svg>
              <span data-i18n="navBranches">Branches</span>
            </a>
          </li>
          <li class="nav-item dropdown">
            <a class="nav-link dropdown-toggle" data-nav-match="/sales-report,/inventory-report,/reports" href="#" role="button" data-bs-toggle="dropdown" aria-expanded="false">
              <svg class="nav-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><line x1="18" y1="20" x2="18" y2="10"/><line x1="12" y1="20" x2="12" y2="4"/><line x1="6" y1="20" x2="6" y2="14"/></svg>
              <span data-i18n="navReports">Reports</span>
            </a>
            <ul class="dropdown-menu">
              <li><a class="dropdown-item" data-sub-match="/sales-report.html" href="/sales-report.html" data-i18n="navSalesReport">Sales report</a></li>
              <li><a class="dropdown-item" data-sub-match="/inventory-report.html" href="/inventory-report.html" data-i18n="navInventoryReport">Inventory report</a></li>
            </ul>
          </li>
          <li class="nav-item">
            <a class="nav-link" data-nav-match="/alerts" href="/alerts.html">
              <svg class="nav-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9"/><path d="M13.73 21a2 2 0 0 1-3.46 0"/></svg>
              <span data-i18n="navAlerts">Alerts</span>
              <span class="badge rounded-pill text-bg-danger" id="nav-alert-count" hidden></span>
            </a>
          </li>
          <li class="nav-item admin-only">
            <a class="nav-link" data-nav-match="/users" href="/users.html?v=3">
              <svg class="nav-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg>
              <span data-i18n="navUsers">Users</span>
            </a>
          </li>
        </ul>
        <div class="d-flex align-items-center gap-2 mt-2 mt-xl-0">
          <div class="user-pill" id="nav-user-pill">
            <span id="nav-user-avatar" class="user-avatar">U</span>
            <span id="nav-user" class="small fw-semibold user-name-clip"></span>
          </div>
          <button id="nav-logout" class="btn btn-outline-secondary btn-sm text-nowrap" type="button" data-i18n="navSignOut">Sign out</button>
        </div>
      </div>
    </div>
  </nav>`;

let navigationTimer;

function highlightActiveNav() {
  const path = location.pathname.toLowerCase();
  header.querySelectorAll("[data-nav-match]").forEach((el) => {
    const patterns = el.getAttribute("data-nav-match").split(",");
    const matched = patterns.some((p) =>
      p === "/" ? path === "/" || path === "/index.html" : path.startsWith(p),
    );
    el.classList.toggle("active", matched);
  });
  header.querySelectorAll("[data-sub-match]").forEach((el) => {
    const target = el.getAttribute("data-sub-match").toLowerCase();
    el.classList.toggle("active", path === target);
  });
}

function syncThemeToggleUi() {
  const isDark = window.ismTheme && window.ismTheme.get() === "dark";
  const icon = document.getElementById("nav-theme-icon");
  const label = document.getElementById("nav-theme-label");
  if (icon) icon.textContent = isDark ? "☀️" : "🌙";
  if (label) {
    const key = isDark ? "themeLight" : "themeDark";
    label.textContent =
      typeof window.t === "function"
        ? window.t(key)
        : isDark
          ? "Light"
          : "Dark";
  }
}

function initHeaderControls() {
  highlightActiveNav();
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
    branchSelect.options[0].textContent =
      typeof window.t === "function" ? window.t("allBranches") : "All branches";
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
    allOpt.textContent =
      typeof window.t === "function" ? window.t("allBranches") : "All branches";
    branchSelect.appendChild(allOpt);

    for (const b of active) {
      const opt = document.createElement("option");
      opt.value = String(b.branchId);
      opt.textContent = `${b.branchCode} · ${b.city}`;
      branchSelect.appendChild(opt);
    }

    const current =
      typeof window.getSelectedBranchId === "function"
        ? window.getSelectedBranchId()
        : null;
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
  menu.classList.toggle("d-none", !user);
  toggle.hidden = !user;
  if (branchSelect && !user) branchSelect.hidden = true;
  if (typeof window.syncAssistantWidget === "function") {
    window.syncAssistantWidget(user);
  }
  if (!user) {
    window.setNavigationAlertCount(0);
    return;
  }
  const fullName = user.fullName || "User";
  const userEl = document.getElementById("nav-user");
  userEl.textContent = fullName;
  const pill = document.getElementById("nav-user-pill");
  if (pill) pill.title = `${fullName} · ${user.role}`;
  const avatar = document.getElementById("nav-user-avatar");
  if (avatar) {
    const initials = fullName
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((w) => w[0].toUpperCase())
      .join("");
    avatar.textContent = initials || "U";
  }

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

function syncNavOffset() {
  if (!header) return;
  const h = Math.ceil(header.getBoundingClientRect().height);
  if (h > 0) document.documentElement.style.setProperty("--nav-offset", h + "px");
}

initHeaderControls();
syncNavOffset();
if (typeof ResizeObserver === "function") {
  new ResizeObserver(syncNavOffset).observe(header);
}
window.addEventListener("resize", syncNavOffset);

async function startNavigation() {
  const user = await window.getCurrentUserOnce();
  await updateNavigation(user, { skipAlertFetch: isOverviewPage() });
}
startNavigation();
