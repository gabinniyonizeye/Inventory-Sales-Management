// Dedicated Inventory Health Report Page
let rows = [];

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
  if (!response.ok) throw new Error("Could not load inventory report.");
  return response.json();
}

function getFiltered() {
  const q = document.getElementById("ir-search").value.trim().toLowerCase();
  const cat = document.getElementById("ir-category").value;
  const st = document.getElementById("ir-status").value;

  return rows.filter((r) => {
    if (q && !`${r.ProductName} ${r.CategoryName}`.toLowerCase().includes(q)) return false;
    if (cat && r.CategoryName !== cat) return false;
    const statusLower = String(r.StockStatus || "").toLowerCase();
    const isLow = statusLower.includes("low") || statusLower.includes("out") || Number(r.Available) <= 0;
    if (st === "low" && !isLow) return false;
    if (st === "ok" && isLow) return false;
    if (st === "expired" && Number(r.ExpiredQuantity || 0) <= 0) return false;
    return true;
  });
}

function renderTable() {
  const tbody = document.getElementById("ir-tbody");
  tbody.replaceChildren();
  const list = getFiltered();
  document.getElementById("ir-empty").hidden = list.length > 0;

  for (const r of list) {
    const tr = document.createElement("tr");

    const nameTd = document.createElement("td");
    nameTd.className = "fw-semibold";
    nameTd.textContent = r.ProductName;
    tr.appendChild(nameTd);

    const catTd = document.createElement("td");
    const catPill = document.createElement("span");
    catPill.className = "status-pill";
    catPill.textContent = r.CategoryName;
    catTd.appendChild(catPill);
    tr.appendChild(catTd);

    const availTd = document.createElement("td");
    availTd.className = "text-end tabular-nums fw-semibold";
    availTd.textContent = Number(r.Available || 0).toLocaleString();
    tr.appendChild(availTd);

    const expTd = document.createElement("td");
    expTd.className = "text-end tabular-nums";
    const expQty = Number(r.ExpiredQuantity || 0);
    expTd.textContent = expQty.toLocaleString();
    if (expQty > 0) expTd.classList.add("text-danger", "fw-bold");
    tr.appendChild(expTd);

    const statusTd = document.createElement("td");
    const badge = document.createElement("span");
    const lower = String(r.StockStatus || "").toLowerCase();
    if (lower.includes("out") || Number(r.Available) <= 0) {
      badge.className = "alert-chip alert-chip-expired";
    } else if (lower.includes("low")) {
      badge.className = "alert-chip alert-chip-near";
    } else {
      badge.className = "branch-badge branch-badge-store";
    }
    badge.textContent = r.StockStatus || "OK";
    statusTd.appendChild(badge);
    tr.appendChild(statusTd);

    const actTd = document.createElement("td");
    actTd.className = "text-end report-actions";
    const link = document.createElement("a");
    link.href = "/batches.html";
    link.className = "btn btn-sm btn-outline-primary";
    link.textContent = "Batches →";
    actTd.appendChild(link);
    tr.appendChild(actTd);

    tbody.appendChild(tr);
  }
}

function exportCsv() {
  const list = getFiltered();
  const lines = [["Product", "Category", "Available", "ExpiredQuantity", "StockStatus"].join(",")];
  for (const r of list) {
    lines.push([
      `"${String(r.ProductName).replace(/"/g, '""')}"`,
      `"${String(r.CategoryName).replace(/"/g, '""')}"`,
      r.Available,
      r.ExpiredQuantity,
      `"${String(r.StockStatus || "").replace(/"/g, '""')}"`,
    ].join(","));
  }
  const blob = new Blob([lines.join("\n")], { type: "text/csv;charset=utf-8;" });
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = `inventory-report-${new Date().toISOString().slice(0, 10)}.csv`;
  a.click();
  URL.revokeObjectURL(a.href);
}

document.getElementById("ir-search").addEventListener("input", renderTable);
document.getElementById("ir-category").addEventListener("change", renderTable);
document.getElementById("ir-status").addEventListener("change", renderTable);
document.getElementById("export-inv-csv").addEventListener("click", exportCsv);
document.getElementById("print-inv-report").addEventListener("click", () => window.print());

async function start() {
  try {
    rows = (await get("overview/inventory-report")) || [];
    const totalAvail = rows.reduce((s, r) => s + Number(r.Available || 0), 0);
    const totalExp = rows.reduce((s, r) => s + Number(r.ExpiredQuantity || 0), 0);
    const lowCount = rows.filter((r) => {
      const l = String(r.StockStatus || "").toLowerCase();
      return l.includes("low") || l.includes("out") || Number(r.Available) <= 0;
    }).length;

    document.getElementById("kpi-ir-skus").textContent = rows.length.toLocaleString();
    document.getElementById("kpi-ir-avail").textContent = totalAvail.toLocaleString();
    document.getElementById("kpi-ir-low").textContent = lowCount.toLocaleString();
    document.getElementById("kpi-ir-expired").textContent = totalExp.toLocaleString();

    const cats = [...new Set(rows.map((r) => r.CategoryName).filter(Boolean))].sort();
    const sel = document.getElementById("ir-category");
    for (const c of cats) {
      const opt = document.createElement("option");
      opt.value = c;
      opt.textContent = c;
      sel.appendChild(opt);
    }

    renderTable();
  } catch (err) {
    showError(err);
  }
}
start();
