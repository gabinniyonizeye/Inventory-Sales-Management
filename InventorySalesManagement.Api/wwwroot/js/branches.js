// Enterprise Branches, Warehouses & Atomic FEFO Inter-Branch Stock Transfers
const msgBox = document.getElementById("message");
const branchesTbody = document.getElementById("branches-tbody");
const explorerBranchSelect = document.getElementById("explorer-branch");
const explorerTbody = document.getElementById("explorer-tbody");
const transfersTbody = document.getElementById("transfers-tbody");

const transferPanel = document.getElementById("transfer-panel");
const transferForm = document.getElementById("transfer-form");
const trfFrom = document.getElementById("trf-from");
const trfTo = document.getElementById("trf-to");
const trfProduct = document.getElementById("trf-product");
const trfQty = document.getElementById("trf-qty");
const trfNotes = document.getElementById("trf-notes");
const trfStockHint = document.getElementById("trf-stock-hint");

const branchFormPanel = document.getElementById("branch-form-panel");
const branchForm = document.getElementById("branch-form");
const branchFormTitle = document.getElementById("branch-form-title");

let currentUser = null;
let branchesCache = [];
let sourceInventoryCache = [];

function showNotice(text, isError) {
  msgBox.textContent = text;
  msgBox.className = isError ? "alert alert-danger" : "alert alert-success";
  msgBox.hidden = false;
}

async function apiJson(url, options) {
  const response = await fetch(url, options);
  if (response.status === 401) {
    location.href = "/";
    throw new Error("Please sign in.");
  }
  const text = await response.text();
  let data = null;
  try {
    data = text ? JSON.parse(text) : null;
  } catch (_) {
    data = { message: text };
  }
  if (!response.ok) {
    throw new Error((data && data.message) || "Request failed.");
  }
  return data;
}

function resetBranchForm() {
  HTMLFormElement.prototype.reset.call(branchForm);
  branchForm.elements.id.value = "";
  branchForm.elements.country.value = "Rwanda";
  branchForm.elements.city.value = "Kigali";
  branchForm.elements.currencyCode.value = "RWF";
  branchForm.elements.timeZoneId.value = "Africa/Kigali";
  branchForm.elements.isActive.checked = true;
  branchFormTitle.textContent = t("addBranchTitle", "Add branch / warehouse");
}

function renderBranches() {
  const isAdmin = currentUser && currentUser.role === "Administrator";
  branchesTbody.replaceChildren();

  let activeCount = 0;
  let totalUnits = 0;
  const countries = new Set();

  for (const b of branchesCache) {
    if (b.isActive) {
      activeCount++;
      countries.add(b.country);
    }
    totalUnits += Number(b.availableUnits || 0);

    const row = document.createElement("tr");

    const tdCode = document.createElement("td");
    const codeEl = document.createElement("code");
    codeEl.className = "fw-semibold";
    codeEl.textContent = b.branchCode;
    tdCode.appendChild(codeEl);

    const tdName = document.createElement("td");
    const nameStrong = document.createElement("div");
    nameStrong.className = "fw-semibold";
    nameStrong.textContent = b.branchName;
    const locSmall = document.createElement("small");
    locSmall.className = "text-secondary";
    locSmall.textContent = `${b.city}, ${b.country}` + (b.address ? ` · ${b.address}` : "");
    tdName.append(nameStrong, locSmall);

    const tdType = document.createElement("td");
    const badge = document.createElement("span");
    badge.className = "branch-badge " + (b.isWarehouse ? "branch-badge-wh" : "branch-badge-store");
    badge.textContent = b.isWarehouse ? t("typeWarehouse", "Warehouse") : t("typeStore", "Retail store");
    tdType.appendChild(badge);

    const tdCurrency = document.createElement("td");
    tdCurrency.textContent = b.currencyCode;

    const tdUnits = document.createElement("td");
    tdUnits.className = "text-end fw-semibold";
    tdUnits.textContent = Number(b.availableUnits || 0).toLocaleString();

    const tdStatus = document.createElement("td");
    tdStatus.textContent = b.isActive ? t("statusActive", "Active") : t("statusInactive", "Inactive");
    tdStatus.className = b.isActive ? "text-success fw-semibold" : "text-secondary";

    row.append(tdCode, tdName, tdType, tdCurrency, tdUnits, tdStatus);

    if (isAdmin) {
      const tdAct = document.createElement("td");
      tdAct.className = "text-end text-nowrap";
      const editBtn = document.createElement("button");
      editBtn.type = "button";
      editBtn.className = "btn btn-sm btn-outline-primary";
      editBtn.textContent = t("editBtn", "Edit");
      editBtn.addEventListener("click", function () {
        branchForm.elements.id.value = b.branchId;
        branchForm.elements.branchCode.value = b.branchCode;
        branchForm.elements.branchName.value = b.branchName;
        branchForm.elements.country.value = b.country;
        branchForm.elements.city.value = b.city;
        branchForm.elements.address.value = b.address || "";
        branchForm.elements.currencyCode.value = b.currencyCode;
        branchForm.elements.timeZoneId.value = b.timeZoneId;
        branchForm.elements.isWarehouse.checked = b.isWarehouse;
        branchForm.elements.isActive.checked = b.isActive;
        branchFormTitle.textContent = t("editBranchTitle", "Edit branch / warehouse");
      });
      tdAct.appendChild(editBtn);

      if (b.branchId !== 1) {
        const toggleBtn = document.createElement("button");
        toggleBtn.type = "button";
        toggleBtn.className = "btn btn-sm btn-outline-secondary ms-1";
        toggleBtn.textContent = b.isActive ? t("deactivateBtn", "Deactivate") : t("activateBtn", "Activate");
        toggleBtn.addEventListener("click", async function () {
          try {
            await apiJson(`/api/branches/${b.branchId}/toggle`, { method: "PUT" });
            await loadAll();
            showNotice("Branch status updated.", false);
          } catch (err) {
            showNotice(err.message, true);
          }
        });
        tdAct.appendChild(toggleBtn);
      }
      row.appendChild(tdAct);
    }

    branchesTbody.appendChild(row);
  }

  document.getElementById("metric-branches").textContent = activeCount;
  document.getElementById("metric-countries").textContent = countries.size;
  document.getElementById("metric-units").textContent = totalUnits.toLocaleString();

  // Sync dropdowns
  const activeBranches = branchesCache.filter((b) => b.isActive);
  fillBranchSelect(explorerBranchSelect, activeBranches, Number(explorerBranchSelect.value) || (window.getSelectedBranchId && window.getSelectedBranchId()) || 1);
  if (isAdmin) {
    fillBranchSelect(trfFrom, activeBranches, Number(trfFrom.value) || 1);
    const defaultTo = activeBranches.find((b) => b.branchId !== Number(trfFrom.value));
    fillBranchSelect(trfTo, activeBranches, Number(trfTo.value) || (defaultTo ? defaultTo.branchId : 1));
  }
}

function fillBranchSelect(selectEl, branches, selectedId) {
  selectEl.replaceChildren();
  for (const b of branches) {
    const opt = document.createElement("option");
    opt.value = String(b.branchId);
    opt.textContent = `${b.branchCode} — ${b.branchName} (${b.city})`;
    selectEl.appendChild(opt);
  }
  if (selectedId && branches.some((b) => b.branchId === selectedId)) {
    selectEl.value = String(selectedId);
  }
}

async function loadExplorerInventory() {
  const branchId = Number(explorerBranchSelect.value);
  if (!branchId) return;
  const items = await apiJson(`/api/branches/${branchId}/inventory`);
  explorerTbody.replaceChildren();

  if (items.length === 0) {
    const row = document.createElement("tr");
    const cell = document.createElement("td");
    cell.colSpan = 5;
    cell.className = "text-secondary";
    cell.textContent = t("noBranchInventory", "No active products found.");
    row.appendChild(cell);
    explorerTbody.appendChild(row);
    return;
  }

  for (const item of items) {
    const row = document.createElement("tr");
    const tdProd = document.createElement("td");
    tdProd.className = "fw-semibold";
    tdProd.textContent = `${item.productName} (${item.unit})`;

    const tdCat = document.createElement("td");
    tdCat.textContent = item.categoryName;

    const tdAvail = document.createElement("td");
    tdAvail.className = "text-end fw-semibold " + (item.availableQuantity <= item.reorderLevel ? "text-danger" : "");
    tdAvail.textContent = Number(item.availableQuantity).toLocaleString();

    const tdExp = document.createElement("td");
    tdExp.className = "text-end " + (item.expiredQuantity > 0 ? "text-warning fw-semibold" : "text-secondary");
    tdExp.textContent = Number(item.expiredQuantity).toLocaleString();

    const tdNear = document.createElement("td");
    tdNear.textContent = item.nearestExpiryDate || "—";

    row.append(tdProd, tdCat, tdAvail, tdExp, tdNear);
    explorerTbody.appendChild(row);
  }
}

async function loadTransferProducts() {
  const fromId = Number(trfFrom.value);
  if (!fromId) return;
  sourceInventoryCache = await apiJson(`/api/branches/${fromId}/inventory`);
  const availableItems = sourceInventoryCache.filter((x) => x.availableQuantity > 0);

  trfProduct.replaceChildren();
  if (availableItems.length === 0) {
    const opt = document.createElement("option");
    opt.value = "";
    opt.textContent = "No available stock in source branch";
    trfProduct.appendChild(opt);
    trfStockHint.textContent = "";
    return;
  }

  for (const item of availableItems) {
    const opt = document.createElement("option");
    opt.value = String(item.productId);
    opt.textContent = `${item.productName} (${item.availableQuantity} ${item.unit})`;
    trfProduct.appendChild(opt);
  }
  updateTransferHint();
}

function updateTransferHint() {
  const pid = Number(trfProduct.value);
  const found = sourceInventoryCache.find((x) => x.productId === pid);
  if (!found) {
    trfStockHint.textContent = "";
    return;
  }
  trfQty.max = String(found.availableQuantity);
  trfStockHint.textContent = `${t("thAvailable", "Available")}: ${found.availableQuantity} ${found.unit}`;
}

async function loadTransfers() {
  const transfers = await apiJson("/api/transfers");
  document.getElementById("metric-transfers").textContent = transfers.length;
  transfersTbody.replaceChildren();

  if (transfers.length === 0) {
    const row = document.createElement("tr");
    const cell = document.createElement("td");
    cell.colSpan = 6;
    cell.className = "text-secondary";
    cell.textContent = t("noTransfersYet", "No stock transfers recorded yet.");
    row.appendChild(cell);
    transfersTbody.appendChild(row);
    return;
  }

  for (const tr of transfers) {
    const row = document.createElement("tr");
    const tdNo = document.createElement("td");
    const code = document.createElement("code");
    code.textContent = tr.transferNumber;
    tdNo.appendChild(code);

    const tdRoute = document.createElement("td");
    tdRoute.textContent = `${tr.fromBranchCode} → ${tr.toBranchCode}`;

    const tdProd = document.createElement("td");
    tdProd.textContent = tr.productName;

    const tdQty = document.createElement("td");
    tdQty.className = "text-end fw-semibold";
    tdQty.textContent = Number(tr.quantity).toLocaleString();

    const tdBy = document.createElement("td");
    tdBy.textContent = tr.createdByName;

    const tdDate = document.createElement("td");
    tdDate.className = "text-nowrap small text-secondary";
    tdDate.textContent = new Date(tr.createdAt).toLocaleString();

    row.append(tdNo, tdRoute, tdProd, tdQty, tdBy, tdDate);
    transfersTbody.appendChild(row);
  }
}

async function loadAll() {
  branchesCache = await apiJson("/api/branches");
  renderBranches();
  await Promise.all([
    loadExplorerInventory(),
    loadTransfers(),
    currentUser && currentUser.role === "Administrator" ? loadTransferProducts() : Promise.resolve()
  ]);
}

explorerBranchSelect.addEventListener("change", loadExplorerInventory);
trfFrom.addEventListener("change", loadTransferProducts);
trfProduct.addEventListener("change", updateTransferHint);

transferForm.addEventListener("submit", async function (e) {
  e.preventDefault();
  msgBox.hidden = true;
  const payload = {
    fromBranchId: Number(trfFrom.value),
    toBranchId: Number(trfTo.value),
    productId: Number(trfProduct.value),
    quantity: Number(trfQty.value),
    notes: trfNotes.value.trim() || null
  };
  try {
    const res = await apiJson("/api/transfers", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    });
    trfQty.value = "1";
    trfNotes.value = "";
    await loadAll();
    showNotice(res.message || "Transfer completed.", false);
  } catch (err) {
    showNotice(err.message, true);
  }
});

branchForm.addEventListener("submit", async function (e) {
  e.preventDefault();
  msgBox.hidden = true;
  const id = branchForm.elements.id.value;
  const payload = {
    branchCode: branchForm.elements.branchCode.value.trim(),
    branchName: branchForm.elements.branchName.value.trim(),
    country: branchForm.elements.country.value.trim(),
    city: branchForm.elements.city.value.trim(),
    address: branchForm.elements.address.value.trim() || null,
    currencyCode: branchForm.elements.currencyCode.value,
    timeZoneId: branchForm.elements.timeZoneId.value.trim(),
    isWarehouse: branchForm.elements.isWarehouse.checked,
    isActive: branchForm.elements.isActive.checked
  };
  try {
    const res = await apiJson(id ? `/api/branches/${id}` : "/api/branches", {
      method: id ? "PUT" : "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    });
    resetBranchForm();
    await loadAll();
    showNotice(res.message || "Branch saved.", false);
  } catch (err) {
    showNotice(err.message, true);
  }
});

document.getElementById("reset-branch-form").addEventListener("click", resetBranchForm);

window.addEventListener("ism:lang-changed", function () {
  if (branchesCache.length > 0) renderBranches();
});

window.addEventListener("ism:branch-changed", function (ev) {
  if (ev.detail && ev.detail.branchId) {
    explorerBranchSelect.value = String(ev.detail.branchId);
    loadExplorerInventory();
  }
});

async function start() {
  currentUser = typeof window.getCurrentUserOnce === "function"
    ? await window.getCurrentUserOnce()
    : await apiJson("/api/auth/me");
  if (!currentUser) {
    location.href = "/";
    return;
  }
  const isAdmin = currentUser.role === "Administrator";
  transferPanel.hidden = !isAdmin;
  branchFormPanel.hidden = !isAdmin;
  for (const col of document.querySelectorAll(".admin-only-col")) {
    col.hidden = !isAdmin;
  }
  await loadAll();
}
start().catch((err) => showNotice(err.message, true));
