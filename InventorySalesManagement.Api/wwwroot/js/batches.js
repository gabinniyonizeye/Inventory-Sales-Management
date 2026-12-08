// Dedicated Stock Batches (FEFO) Tracker Page
let currentUser;
let batches = [];
let statusFilter = "all";

const message = document.getElementById("message");

function notify(text, error) {
  message.textContent = text;
  message.className = error ? "alert alert-danger" : "alert alert-success";
  message.hidden = false;
}

async function api(path, method, data) {
  const options = { method: method || "GET" };
  if (data !== undefined) {
    options.headers = { "Content-Type": "application/json" };
    options.body = JSON.stringify(data);
  }
  const response = await fetch("/api/" + path, options);
  if (response.status === 401) {
    location.href = "/";
    throw new Error("Please sign in.");
  }
  const text = await response.text();
  let result = null;
  try {
    result = text ? JSON.parse(text) : null;
  } catch (_) {
    result = text;
  }
  if (!response.ok) throw new Error(result?.message || result?.title || "The request failed.");
  return result;
}

function getBatchCategory(b) {
  if (b.isCancelled) return "cancelled";
  if (b.quantityRemaining <= 0) return "depleted";
  if (b.isExpired) return "expired";
  if (b.isNearExpiry) return "near";
  return "ok";
}

function getFilteredBatches() {
  const q = document.getElementById("batch-search").value.trim().toLowerCase();
  return batches.filter((b) => {
    const cat = getBatchCategory(b);
    if (statusFilter !== "all" && cat !== statusFilter) return false;
    if (q && !`${b.productName} ${b.supplierName} #${b.stockBatchId} #${b.stockReceiptId}`.toLowerCase().includes(q)) return false;
    return true;
  });
}

function renderKpis() {
  const active = batches.filter((b) => !b.isCancelled && b.quantityRemaining > 0);
  const units = active.filter((b) => !b.isExpired).reduce((s, b) => s + Number(b.quantityRemaining || 0), 0);
  const near = active.filter((b) => b.isNearExpiry).length;
  const expired = active.filter((b) => b.isExpired);
  const expiredUnits = expired.reduce((s, b) => s + Number(b.quantityRemaining || 0), 0);

  document.getElementById("kpi-batch-count").textContent = active.length.toLocaleString();
  document.getElementById("kpi-batch-total").textContent = `${batches.length} total recorded`;
  document.getElementById("kpi-batch-units").textContent = units.toLocaleString();
  document.getElementById("kpi-batch-near").textContent = near.toLocaleString();
  document.getElementById("kpi-batch-expired").textContent = expired.length.toLocaleString();
  document.getElementById("kpi-batch-expired-units").textContent = `${expiredUnits.toLocaleString()} expired units remaining`;
}

function renderBatches() {
  const tbody = document.getElementById("batches-tbody");
  tbody.replaceChildren();
  const rows = getFilteredBatches();
  document.getElementById("batches-empty").hidden = rows.length > 0;
  const isAdmin = currentUser && currentUser.role === "Administrator";

  for (const b of rows) {
    const tr = document.createElement("tr");

    const idTd = document.createElement("td");
    idTd.className = "tabular-nums text-secondary small";
    idTd.innerHTML = `<div class="fw-semibold text-body">#${b.stockBatchId}</div><div>Rcpt #${b.stockReceiptId}</div>`;
    tr.appendChild(idTd);

    const prodTd = document.createElement("td");
    prodTd.className = "fw-semibold";
    prodTd.textContent = b.productName;
    tr.appendChild(prodTd);

    const supTd = document.createElement("td");
    supTd.className = "text-secondary";
    supTd.textContent = b.supplierName;
    tr.appendChild(supTd);

    const qtyTd = document.createElement("td");
    qtyTd.className = "text-end";
    const pct = b.quantityReceived > 0 ? Math.round((b.quantityRemaining / b.quantityReceived) * 100) : 0;
    const qtyLabel = document.createElement("div");
    qtyLabel.className = "tabular-nums fw-semibold small";
    qtyLabel.textContent = `${b.quantityRemaining} / ${b.quantityReceived}`;
    const barTrack = document.createElement("div");
    barTrack.className = "rank-bar-track ms-auto";
    barTrack.style.maxWidth = "110px";
    const barFill = document.createElement("div");
    barFill.className = "rank-bar-fill";
    barFill.style.width = `${pct}%`;
    if (b.isExpired) barFill.style.background = "var(--rose)";
    else if (b.isNearExpiry) barFill.style.background = "var(--amber)";
    barTrack.appendChild(barFill);
    qtyTd.append(qtyLabel, barTrack);
    tr.appendChild(qtyTd);

    if (isAdmin) {
      const costTd = document.createElement("td");
      costTd.className = "text-end tabular-nums";
      costTd.textContent = b.unitCost != null ? Number(b.unitCost).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : "—";
      tr.appendChild(costTd);
    }

    const expTd = document.createElement("td");
    expTd.className = "tabular-nums small";
    expTd.textContent = b.expiryDate || "No expiry";
    tr.appendChild(expTd);

    const statusTd = document.createElement("td");
    const chip = document.createElement("span");
    const cat = getBatchCategory(b);
    if (cat === "cancelled") {
      chip.className = "badge text-bg-secondary";
      chip.textContent = "Cancelled";
    } else if (cat === "expired") {
      chip.className = "alert-chip alert-chip-expired";
      chip.textContent = "Expired";
    } else if (cat === "near") {
      chip.className = "alert-chip alert-chip-near";
      chip.textContent = "Near expiry";
    } else if (cat === "depleted") {
      chip.className = "badge text-bg-light border text-secondary";
      chip.textContent = "Depleted";
    } else {
      chip.className = "branch-badge branch-badge-store";
      chip.textContent = "Healthy";
    }
    statusTd.appendChild(chip);
    tr.appendChild(statusTd);

    const actionsTd = document.createElement("td");
    actionsTd.className = "text-end";
    if (b.isCancelled) {
      const info = document.createElement("small");
      info.className = "text-secondary d-block";
      const when = b.cancelledAt ? String(b.cancelledAt).replace("T", " ").slice(0, 16) : "";
      info.textContent = `By ${b.cancelledByName || "admin"}${when ? " · " + when : ""}: ${b.cancellationReason || ""}`;
      actionsTd.appendChild(info);
    } else if (isAdmin && b.quantityRemaining === b.quantityReceived && b.quantityReceived > 0) {
      const cancelBtn = document.createElement("button");
      cancelBtn.type = "button";
      cancelBtn.className = "btn btn-sm btn-outline-danger";
      cancelBtn.textContent = "Cancel batch";
      cancelBtn.addEventListener("click", async () => {
        const reason = window.prompt(`Why are you cancelling batch #${b.stockBatchId}? (Required, up to 250 characters)`);
        if (reason === null) return;
        if (!reason.trim() || reason.trim().length > 250) {
          notify("Enter a reason between 1 and 250 characters.", true);
          return;
        }
        if (!window.confirm("Cancel this untouched batch and remove its stock?")) return;
        cancelBtn.disabled = true;
        try {
          await api(`batches/${b.stockBatchId}/cancel`, "POST", { reason: reason.trim() });
          await load();
          notify("Batch cancelled and its stock removed.", false);
        } catch (err) {
          cancelBtn.disabled = false;
          notify(err.message, true);
        }
      });
      actionsTd.appendChild(cancelBtn);
    } else {
      actionsTd.innerHTML = `<span class="text-secondary small">—</span>`;
    }
    tr.appendChild(actionsTd);

    tbody.appendChild(tr);
  }
}

function exportCsv() {
  const rows = getFilteredBatches();
  const lines = [["BatchId", "ReceiptId", "Product", "Supplier", "Received", "Remaining", "ExpiryDate", "Status"].join(",")];
  for (const b of rows) {
    lines.push([
      b.stockBatchId,
      b.stockReceiptId,
      `"${String(b.productName).replace(/"/g, '""')}"`,
      `"${String(b.supplierName).replace(/"/g, '""')}"`,
      b.quantityReceived,
      b.quantityRemaining,
      b.expiryDate || "",
      getBatchCategory(b),
    ].join(","));
  }
  const blob = new Blob([lines.join("\n")], { type: "text/csv;charset=utf-8;" });
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = `stock-batches-${new Date().toISOString().slice(0, 10)}.csv`;
  a.click();
  URL.revokeObjectURL(a.href);
}

async function load() {
  batches = (await api("batches")) || [];
  renderKpis();
  renderBatches();
}

document.querySelectorAll("#batch-status-tabs button").forEach((btn) => {
  btn.addEventListener("click", () => {
    statusFilter = btn.dataset.filter;
    document.querySelectorAll("#batch-status-tabs button").forEach((b) => b.classList.toggle("active", b === btn));
    renderBatches();
  });
});

document.getElementById("batch-search").addEventListener("input", renderBatches);
document.getElementById("export-batches-csv").addEventListener("click", exportCsv);

async function start() {
  try {
    currentUser = await api("auth/me");
    const isAdmin = currentUser.role === "Administrator";
    if (isAdmin) {
      document.querySelectorAll(".admin-only-btn").forEach((el) => (el.hidden = false));
    } else {
      document.querySelectorAll(".admin-only-col").forEach((el) => (el.hidden = true));
    }
    await load();
  } catch (err) {
    notify(err.message, true);
  }
}
start();
