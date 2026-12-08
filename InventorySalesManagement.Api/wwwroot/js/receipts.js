// Dedicated Receipt History & Line Inspector Page (Administrator)
let receipts = [];
let selectedReceiptId = null;

const message = document.getElementById("message");

function notify(text, error) {
  message.textContent = text;
  message.className = error ? "alert alert-danger" : "alert alert-success";
  message.hidden = false;
}

function fmtMoney(v) {
  return Number(v || 0).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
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
  if (response.status === 403) {
    throw new Error("Administrator access is required to view receipt history.");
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

function renderKpis() {
  const active = receipts.filter((r) => !r.isCancelled).length;
  document.getElementById("kpi-rcpt-total").textContent = receipts.length.toLocaleString();
  document.getElementById("kpi-rcpt-active").textContent = active.toLocaleString();
  document.getElementById("kpi-rcpt-cancelled").textContent = (receipts.length - active).toLocaleString();
  document.getElementById("kpi-rcpt-latest").textContent =
    receipts.length > 0 ? String(receipts[0].receivedAt).replace("T", " ").slice(0, 10) : "—";
}

async function inspectReceipt(receiptRow) {
  selectedReceiptId = receiptRow.stockReceiptId;
  renderTable();
  try {
    const data = await api("receipts/" + receiptRow.stockReceiptId);
    document.getElementById("receipt-detail-empty").hidden = true;
    document.getElementById("receipt-detail-content").hidden = false;

    document.getElementById("detail-title").textContent = `Receipt #${data.stockReceiptId} · ${data.supplierName}`;
    document.getElementById("detail-meta").textContent =
      `Received by ${data.receivedByName} on ${String(data.receivedAt).replace("T", " ").slice(0, 16)}`;

    const pill = document.getElementById("detail-status-pill");
    pill.className = receiptRow.isCancelled ? "badge text-bg-secondary" : "branch-badge branch-badge-store";
    pill.textContent = receiptRow.isCancelled ? "Cancelled" : "Active";

    const notesEl = document.getElementById("detail-notes");
    if (data.notes) {
      notesEl.textContent = "Notes: " + data.notes;
      notesEl.hidden = false;
    } else {
      notesEl.hidden = true;
    }

    const cancelBox = document.getElementById("detail-cancel-box");
    if (receiptRow.isCancelled) {
      const when = receiptRow.cancelledAt ? String(receiptRow.cancelledAt).replace("T", " ").slice(0, 16) : "";
      cancelBox.textContent = `Cancelled by ${receiptRow.cancelledByName || "Administrator"}${when ? " on " + when : ""}: ${receiptRow.cancellationReason || "No reason provided"}`;
      cancelBox.hidden = false;
    } else {
      cancelBox.hidden = true;
    }

    const tbody = document.getElementById("detail-lines-tbody");
    tbody.replaceChildren();
    let totalCost = 0;

    for (const line of data.lines || []) {
      totalCost += Number(line.quantityReceived || 0) * Number(line.unitCost || 0);
      const tr = document.createElement("tr");

      const prodTd = document.createElement("td");
      prodTd.className = "fw-semibold small";
      prodTd.textContent = line.productName;
      tr.appendChild(prodTd);

      const qtyTd = document.createElement("td");
      qtyTd.className = "text-end tabular-nums small";
      qtyTd.textContent = `${line.quantityRemaining}/${line.quantityReceived}`;
      qtyTd.title = `${line.quantityRemaining} remaining of ${line.quantityReceived} received`;
      tr.appendChild(qtyTd);

      const costTd = document.createElement("td");
      costTd.className = "text-end tabular-nums small";
      costTd.textContent = fmtMoney(line.unitCost);
      tr.appendChild(costTd);

      const expTd = document.createElement("td");
      expTd.className = "small tabular-nums";
      expTd.textContent = line.expiryDate || "None";
      if (line.isExpired) expTd.classList.add("text-danger", "fw-semibold");
      tr.appendChild(expTd);

      tbody.appendChild(tr);
    }

    document.getElementById("detail-total-cost").textContent = fmtMoney(totalCost);
  } catch (err) {
    notify(err.message, true);
  }
}

function renderTable() {
  const tbody = document.getElementById("receipts-tbody");
  tbody.replaceChildren();
  const q = document.getElementById("receipt-search").value.trim().toLowerCase();
  const st = document.getElementById("receipt-status-filter").value;

  const rows = receipts.filter((r) => {
    if (q && !`#${r.stockReceiptId} ${r.supplierName} ${r.receivedByName} ${r.notes || ""}`.toLowerCase().includes(q)) return false;
    if (st === "active" && r.isCancelled) return false;
    if (st === "cancelled" && !r.isCancelled) return false;
    return true;
  });

  document.getElementById("receipts-empty").hidden = rows.length > 0;

  for (const r of rows) {
    const tr = document.createElement("tr");
    if (r.stockReceiptId === selectedReceiptId) tr.className = "table-active";

    const idTd = document.createElement("td");
    idTd.className = "tabular-nums fw-semibold";
    idTd.textContent = `#${r.stockReceiptId}`;
    tr.appendChild(idTd);

    const dateTd = document.createElement("td");
    dateTd.className = "tabular-nums small text-secondary";
    dateTd.textContent = String(r.receivedAt).replace("T", " ").slice(0, 16);
    tr.appendChild(dateTd);

    const supTd = document.createElement("td");
    supTd.className = "fw-semibold";
    supTd.textContent = r.supplierName;
    tr.appendChild(supTd);

    const byTd = document.createElement("td");
    byTd.className = "small text-secondary";
    byTd.textContent = r.receivedByName;
    tr.appendChild(byTd);

    const stTd = document.createElement("td");
    const badge = document.createElement("span");
    badge.className = r.isCancelled ? "badge text-bg-secondary" : "branch-badge branch-badge-store";
    badge.textContent = r.isCancelled ? "Cancelled" : "Active";
    stTd.appendChild(badge);
    tr.appendChild(stTd);

    const actTd = document.createElement("td");
    actTd.className = "text-end text-nowrap";
    const viewBtn = document.createElement("button");
    viewBtn.type = "button";
    viewBtn.className = "btn btn-sm btn-outline-primary";
    viewBtn.textContent = "Inspect";
    viewBtn.addEventListener("click", () => inspectReceipt(r));
    actTd.appendChild(viewBtn);

    if (!r.isCancelled) {
      const cancelBtn = document.createElement("button");
      cancelBtn.type = "button";
      cancelBtn.className = "btn btn-sm btn-outline-danger ms-1";
      cancelBtn.textContent = "Cancel";
      cancelBtn.addEventListener("click", async () => {
        const reason = window.prompt(`Why are you cancelling receipt #${r.stockReceiptId}? (Required, up to 250 characters)`);
        if (reason === null) return;
        if (!reason.trim() || reason.trim().length > 250) {
          notify("Enter a reason between 1 and 250 characters.", true);
          return;
        }
        if (!window.confirm(`Cancel receipt #${r.stockReceiptId}? Unused stock will be removed.`)) return;
        cancelBtn.disabled = true;
        try {
          await api(`receipts/${r.stockReceiptId}/cancel`, "POST", { reason: reason.trim() });
          await load();
          notify("Receipt cancelled and its stock removed.", false);
        } catch (err) {
          cancelBtn.disabled = false;
          notify(err.message, true);
        }
      });
      actTd.appendChild(cancelBtn);
    }

    tr.appendChild(actTd);
    tbody.appendChild(tr);
  }
}

async function load() {
  receipts = (await api("receipts")) || [];
  renderKpis();
  renderTable();
  if (receipts.length > 0) {
    const target = receipts.find((r) => r.stockReceiptId === selectedReceiptId) || receipts[0];
    await inspectReceipt(target);
  }
}

document.getElementById("receipt-search").addEventListener("input", renderTable);
document.getElementById("receipt-status-filter").addEventListener("change", renderTable);

async function start() {
  try {
    const user = await api("auth/me");
    if (user.role !== "Administrator") {
      notify("Administrator access is required to view receipt history.", true);
      return;
    }
    await load();
  } catch (err) {
    notify(err.message, true);
  }
}
start();
