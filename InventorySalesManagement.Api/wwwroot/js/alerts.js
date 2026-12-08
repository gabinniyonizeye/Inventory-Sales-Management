// Dedicated Operational Alerts Center
let currentUser;
let allAlerts = [];
let typeFilter = "all";

function showError(err) {
  const box = document.getElementById("message");
  box.textContent = err.message || String(err);
  box.hidden = false;
}

async function get(path) {
  const response = await fetch("/api/" + path);
  if (response.status === 401) {
    location.href = "/";
    throw new Error("Please sign in.");
  }
  if (!response.ok) throw new Error("Could not load alerts.");
  return response.json();
}

function getFiltered() {
  const q = document.getElementById("alert-search").value.trim().toLowerCase();
  return allAlerts.filter((a) => {
    if (typeFilter !== "all" && a.type !== typeFilter) return false;
    if (q && !a.productName.toLowerCase().includes(q)) return false;
    return true;
  });
}

function renderAlerts() {
  const tbody = document.getElementById("alerts-tbody");
  tbody.replaceChildren();
  const rows = getFiltered();
  document.getElementById("alerts-empty").hidden = rows.length > 0;
  const isAdmin = currentUser && currentUser.role === "Administrator";

  for (const a of rows) {
    const tr = document.createElement("tr");

    const sevTd = document.createElement("td");
    const chip = document.createElement("span");
    chip.className =
      a.type === "expired"
        ? "alert-chip alert-chip-expired"
        : a.type === "near"
          ? "alert-chip alert-chip-near"
          : "alert-chip alert-chip-low";
    chip.textContent = a.label;
    sevTd.appendChild(chip);
    tr.appendChild(sevTd);

    const prodTd = document.createElement("td");
    prodTd.className = "fw-semibold";
    prodTd.textContent = a.productName;
    tr.appendChild(prodTd);

    const qtyTd = document.createElement("td");
    qtyTd.className = "text-end tabular-nums fw-semibold";
    qtyTd.textContent = Number(a.quantity).toLocaleString();
    tr.appendChild(qtyTd);

    const expTd = document.createElement("td");
    expTd.className = "tabular-nums small text-secondary";
    expTd.textContent = a.expiry || "—";
    tr.appendChild(expTd);

    const actTd = document.createElement("td");
    actTd.className = "text-end text-nowrap";
    const link = document.createElement("a");
    link.className = "btn btn-sm btn-outline-primary";
    if (a.type === "low") {
      link.href = isAdmin ? "/receive-stock.html" : "/products.html";
      link.textContent = isAdmin ? "Replenish stock →" : "View product →";
    } else {
      link.href = "/batches.html";
      link.textContent = "Inspect batch →";
    }
    actTd.appendChild(link);
    tr.appendChild(actTd);

    tbody.appendChild(tr);
  }
}

function exportCsv() {
  const rows = getFiltered();
  const lines = [["Type", "Product", "Quantity", "ExpiryDate"].join(",")];
  for (const r of rows) {
    lines.push([`"${r.label}"`, `"${r.productName.replace(/"/g, '""')}"`, r.quantity, r.expiry || ""].join(","));
  }
  const blob = new Blob([lines.join("\n")], { type: "text/csv;charset=utf-8;" });
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = `inventory-alerts-${new Date().toISOString().slice(0, 10)}.csv`;
  a.click();
  URL.revokeObjectURL(a.href);
}

document.querySelectorAll("#alert-type-tabs button").forEach((btn) => {
  btn.addEventListener("click", () => {
    typeFilter = btn.dataset.type;
    document.querySelectorAll("#alert-type-tabs button").forEach((b) => b.classList.toggle("active", b === btn));
    renderAlerts();
  });
});

document.getElementById("alert-search").addEventListener("input", renderAlerts);
document.getElementById("export-alerts-csv").addEventListener("click", exportCsv);

async function start() {
  try {
    currentUser = await get("auth/me");
    if (currentUser.role === "Administrator") {
      document.querySelectorAll(".admin-only-btn").forEach((el) => (el.hidden = false));
    }
    const data = await get("overview/dashboard");
    allAlerts = [];
    for (const x of data.expired || []) {
      allAlerts.push({ type: "expired", label: "Expired", productName: x.ProductName, quantity: x.QuantityRemaining, expiry: String(x.ExpiryDate).slice(0, 10) });
    }
    for (const x of data.near || []) {
      allAlerts.push({ type: "near", label: "Near expiry", productName: x.ProductName, quantity: x.QuantityRemaining, expiry: String(x.ExpiryDate).slice(0, 10) });
    }
    for (const x of data.low || []) {
      allAlerts.push({ type: "low", label: "Low stock", productName: x.ProductName, quantity: x.Available, expiry: "" });
    }

    document.getElementById("kpi-alert-total").textContent = allAlerts.length.toLocaleString();
    document.getElementById("kpi-alert-expired").textContent = (data.expired || []).length.toLocaleString();
    document.getElementById("kpi-alert-near").textContent = (data.near || []).length.toLocaleString();
    document.getElementById("kpi-alert-low").textContent = (data.low || []).length.toLocaleString();
    if (typeof window.setNavigationAlertCount === "function") window.setNavigationAlertCount(allAlerts.length);
    renderAlerts();
  } catch (err) {
    showError(err);
  }
}
start();
