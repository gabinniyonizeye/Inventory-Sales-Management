// The same navigation is used by every page in the application.
const header = document.getElementById("site-header");
header.innerHTML = `
  <nav class="navbar navbar-expand-lg app-header">
    <div class="container-fluid px-lg-4">
      <a class="navbar-brand app-brand" href="/"><span class="brand-mark small-mark">IS</span> Inventory <span class="text-secondary">&amp; Sales</span></a>
      <button class="navbar-toggler" type="button" data-bs-toggle="collapse" data-bs-target="#main-navigation" aria-controls="main-navigation" aria-expanded="false" aria-label="Toggle navigation"><span class="navbar-toggler-icon"></span></button>
      <div class="collapse navbar-collapse" id="main-navigation" hidden>
        <ul class="navbar-nav me-auto gap-lg-1">
          <li class="nav-item"><a class="nav-link" href="/">Overview</a></li>
          <li class="nav-item dropdown"><a class="nav-link dropdown-toggle" href="#" role="button" data-bs-toggle="dropdown" aria-expanded="false">Sales</a><ul class="dropdown-menu"><li><a class="dropdown-item" href="/sales.html?v=2">New sale</a></li><li><a class="dropdown-item" href="/sales-history.html?v=2">Sales history</a></li></ul></li>
          <li class="nav-item dropdown"><a class="nav-link dropdown-toggle" href="#" role="button" data-bs-toggle="dropdown" aria-expanded="false">Inventory</a><ul class="dropdown-menu"><li><a class="dropdown-item" href="/products.html?v=2">Products</a></li><li><a class="dropdown-item" href="/products.html?v=2#categories-section">Categories</a></li><li><a class="dropdown-item" href="/stock.html?v=2#batches-section">Stock batches</a></li><li class="admin-only"><a class="dropdown-item" href="/stock.html?v=2#suppliers-section">Suppliers</a></li><li class="admin-only"><a class="dropdown-item" href="/stock.html?v=2#receive-section">Receive stock</a></li><li class="admin-only"><a class="dropdown-item" href="/stock.html?v=2#receipts-section">Receipt history</a></li></ul></li>
          <li class="nav-item dropdown"><a class="nav-link dropdown-toggle" href="#" role="button" data-bs-toggle="dropdown" aria-expanded="false">Reports</a><ul class="dropdown-menu"><li><a class="dropdown-item" href="/reports.html?v=3#sales-report">Sales report</a></li><li><a class="dropdown-item" href="/reports.html?v=3#inventory-report">Inventory report</a></li></ul></li>
          <li class="nav-item"><a class="nav-link" href="/reports.html?v=3#alerts-section">Alerts <span class="badge text-bg-danger" id="nav-alert-count" hidden></span></a></li>
          <li class="nav-item admin-only"><a class="nav-link" href="/users.html?v=2">Users</a></li>
        </ul>
        <div class="d-flex align-items-center gap-3"><span id="nav-user" class="small text-secondary"></span><button id="nav-logout" class="btn btn-outline-secondary btn-sm" type="button">Sign out</button></div>
      </div>
    </div>
  </nav>`;

let navigationTimer;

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
  clearInterval(navigationTimer);
  menu.hidden = !user;
  toggle.hidden = !user;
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

  // On the overview page, overview.js already fetches /api/overview/dashboard and updates the badge.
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

async function startNavigation() {
  const user = await window.getCurrentUserOnce();
  await updateNavigation(user, { skipAlertFetch: isOverviewPage() });
}
startNavigation();
