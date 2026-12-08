// Dedicated Receive Stock (Inbound Delivery) Page
let suppliers = [];
let products = [];
let branches = [];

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
    throw new Error("Administrator access is required to receive stock.");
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

function recalculateSummary() {
  const rows = document.querySelectorAll("#receipt-lines tr");
  let totalUnits = 0;
  let totalCost = 0;

  rows.forEach((tr) => {
    const qty = Number(tr.querySelector(".quantity")?.value || 0);
    const cost = Number(tr.querySelector(".cost")?.value || 0);
    const sub = Math.max(0, qty) * Math.max(0, cost);
    totalUnits += Math.max(0, qty);
    totalCost += sub;
    const subCell = tr.querySelector(".line-subtotal");
    if (subCell) subCell.textContent = fmtMoney(sub);
  });

  document.getElementById("intake-lines-count").textContent = rows.length.toLocaleString();
  document.getElementById("intake-units-total").textContent = totalUnits.toLocaleString();
  document.getElementById("intake-cost-total").textContent = fmtMoney(totalCost);

  const branchSel = document.getElementById("receipt-branch");
  const selectedOpt = branchSel.options[branchSel.selectedIndex];
  document.getElementById("intake-branch-preview").textContent = selectedOpt ? selectedOpt.textContent : "—";
}

function addLine() {
  const tr = document.createElement("tr");

  const prodTd = document.createElement("td");
  const select = document.createElement("select");
  select.className = "form-select form-select-sm product";
  select.required = true;
  const placeholder = document.createElement("option");
  placeholder.value = "";
  placeholder.textContent = "Select product...";
  select.appendChild(placeholder);
  for (const p of products) {
    const opt = document.createElement("option");
    opt.value = p.productId;
    opt.textContent = `${p.productName} (${p.unit || "unit"})`;
    select.appendChild(opt);
  }
  prodTd.appendChild(select);
  tr.appendChild(prodTd);

  const qtyTd = document.createElement("td");
  const qtyInput = document.createElement("input");
  qtyInput.type = "number";
  qtyInput.min = "1";
  qtyInput.step = "1";
  qtyInput.value = "1";
  qtyInput.required = true;
  qtyInput.className = "form-control form-control-sm quantity";
  qtyInput.addEventListener("input", recalculateSummary);
  qtyTd.appendChild(qtyInput);
  tr.appendChild(qtyTd);

  const costTd = document.createElement("td");
  const costInput = document.createElement("input");
  costInput.type = "number";
  costInput.min = "0";
  costInput.step = "0.01";
  costInput.placeholder = "0.00";
  costInput.required = true;
  costInput.className = "form-control form-control-sm cost";
  costInput.addEventListener("input", recalculateSummary);
  costTd.appendChild(costInput);
  tr.appendChild(costTd);

  const subTd = document.createElement("td");
  subTd.className = "text-end tabular-nums fw-semibold small line-subtotal";
  subTd.textContent = "0.00";
  tr.appendChild(subTd);

  const expTd = document.createElement("td");
  const expInput = document.createElement("input");
  expInput.type = "date";
  expInput.className = "form-control form-control-sm expiry";
  expTd.appendChild(expInput);
  tr.appendChild(expTd);

  const actTd = document.createElement("td");
  actTd.className = "text-end";
  const removeBtn = document.createElement("button");
  removeBtn.type = "button";
  removeBtn.className = "btn btn-sm btn-outline-danger";
  removeBtn.textContent = "×";
  removeBtn.title = "Remove line";
  removeBtn.addEventListener("click", () => {
    if (document.querySelectorAll("#receipt-lines tr").length > 1) {
      tr.remove();
      recalculateSummary();
    }
  });
  actTd.appendChild(removeBtn);
  tr.appendChild(actTd);

  document.getElementById("receipt-lines").appendChild(tr);
  recalculateSummary();
}

async function loadRecentReceipts() {
  const list = document.getElementById("recent-receipts-list");
  try {
    const receipts = (await api("receipts")) || [];
    list.replaceChildren();
    const recent = receipts.slice(0, 5);
    if (recent.length === 0) {
      list.innerHTML = `<p class="text-secondary small mb-0">No stock receipts recorded yet.</p>`;
      return;
    }
    for (const r of recent) {
      const item = document.createElement("div");
      item.className = "rank-item";
      const when = String(r.receivedAt).replace("T", " ").slice(0, 16);
      item.innerHTML = `
        <div class="d-flex justify-content-between align-items-center gap-2">
          <div class="fw-semibold small">#${r.stockReceiptId} · ${escapeHtml(r.supplierName)}</div>
          <span class="${r.isCancelled ? "badge text-bg-secondary" : "branch-badge branch-badge-store"}">${r.isCancelled ? "Cancelled" : "Active"}</span>
        </div>
        <div class="text-secondary small mt-1">${escapeHtml(r.receivedByName)} · ${when}</div>
      `;
      list.appendChild(item);
    }
  } catch (_) {}
}

function escapeHtml(s) {
  return String(s ?? "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

document.getElementById("add-line").addEventListener("click", addLine);
document.getElementById("receipt-branch").addEventListener("change", recalculateSummary);

document.getElementById("receipt-form").addEventListener("submit", async (e) => {
  e.preventDefault();
  const btn = document.getElementById("save-receipt-btn");
  const items = [];
  for (const row of document.querySelectorAll("#receipt-lines tr")) {
    items.push({
      productId: Number(row.querySelector(".product").value),
      quantity: Number(row.querySelector(".quantity").value),
      unitCost: row.querySelector(".cost").value === "" ? null : Number(row.querySelector(".cost").value),
      expiryDate: row.querySelector(".expiry").value || null,
    });
  }
  btn.disabled = true;
  try {
    const res = await api("receipts", "POST", {
      supplierId: Number(document.getElementById("receipt-supplier").value),
      branchId: Number(document.getElementById("receipt-branch").value) || 1,
      notes: document.getElementById("receipt-notes").value.trim() || null,
      items,
    });
    document.getElementById("receipt-notes").value = "";
    document.getElementById("receipt-lines").replaceChildren();
    addLine();
    await loadRecentReceipts();
    notify(`Stock receipt #${res.receiptId} saved successfully and batches are now live.`, false);
  } catch (err) {
    notify(err.message, true);
  } finally {
    btn.disabled = false;
  }
});

async function start() {
  try {
    const user = await api("auth/me");
    if (user.role !== "Administrator") {
      notify("Administrator access is required to receive stock.", true);
      return;
    }
    const [supList, prodList, branchList] = await Promise.all([
      api("receipts/suppliers"),
      api("receipts/products"),
      api("branches").catch(() => []),
    ]);
    suppliers = supList || [];
    products = prodList || [];
    branches = (branchList || []).filter((b) => b.isActive);

    const supSel = document.getElementById("receipt-supplier");
    supSel.replaceChildren();
    const first = document.createElement("option");
    first.value = "";
    first.textContent = "Select supplier...";
    supSel.appendChild(first);
    for (const s of suppliers) {
      const opt = document.createElement("option");
      opt.value = s.supplierId;
      opt.textContent = s.supplierName;
      supSel.appendChild(opt);
    }

    const brSel = document.getElementById("receipt-branch");
    brSel.replaceChildren();
    if (branches.length === 0) {
      const opt = document.createElement("option");
      opt.value = "1";
      opt.textContent = "Main Branch";
      brSel.appendChild(opt);
    } else {
      const preferred = typeof window.getSelectedBranchId === "function" ? window.getSelectedBranchId() : null;
      for (const b of branches) {
        const opt = document.createElement("option");
        opt.value = String(b.branchId);
        opt.textContent = `${b.branchCode} · ${b.branchName}`;
        brSel.appendChild(opt);
      }
      if (preferred && branches.some((b) => b.branchId === preferred)) {
        brSel.value = String(preferred);
      }
    }

    addLine();
    await loadRecentReceipts();
  } catch (err) {
    notify(err.message, true);
  }
}
start();
