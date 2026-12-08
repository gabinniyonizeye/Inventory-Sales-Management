// Dedicated Products Catalog workspace with KPIs, category/status filters, CSV export, and Admin CRUD.
let currentUser;
let productList = [];
let categoryList = [];

const message = document.getElementById("message");
const productForm = document.getElementById("product-form");

function notice(text, error) {
  message.textContent = text;
  message.className = error ? "alert alert-danger" : "alert alert-success";
  message.hidden = false;
}

function fmtMoney(v) {
  return Number(v || 0).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

async function request(path, options) {
  const response = await fetch("/api/" + path, options);
  if (response.status === 401) {
    location.href = "/";
    throw new Error("Please sign in.");
  }
  const text = await response.text();
  if (!response.ok) {
    let error = text || "The request failed.";
    try {
      const result = JSON.parse(text);
      error = result.message || result.title || error;
    } catch (_) {}
    throw new Error(error);
  }
  if (!text) return null;
  try {
    return JSON.parse(text);
  } catch (_) {
    return text;
  }
}

function resetProduct() {
  HTMLFormElement.prototype.reset.call(productForm);
  productForm.elements.id.value = "";
  productForm.elements.isActive.checked = true;
  document.getElementById("product-title").textContent = "Add product";
}

function getFilteredProducts() {
  const search = document.getElementById("search").value.trim().toLowerCase();
  const catId = document.getElementById("filter-category").value;
  const status = document.getElementById("filter-status").value;

  return productList.filter((p) => {
    if (search && !`${p.productName} ${p.unit} ${p.categoryName}`.toLowerCase().includes(search)) return false;
    if (catId && String(p.categoryId) !== catId) return false;
    if (status === "low" && !(p.isActive && p.availableQuantity <= p.reorderLevel)) return false;
    if (status === "ok" && !(p.isActive && p.availableQuantity > p.reorderLevel)) return false;
    if (status === "inactive" && p.isActive) return false;
    return true;
  });
}

function renderKpis() {
  const total = productList.length;
  const active = productList.filter((p) => p.isActive).length;
  const units = productList.reduce((s, p) => s + Number(p.availableQuantity || 0), 0);
  const low = productList.filter((p) => p.isActive && p.availableQuantity <= p.reorderLevel).length;
  const value = productList.reduce((s, p) => s + Number(p.availableQuantity || 0) * Number(p.sellingPrice || 0), 0);

  document.getElementById("kpi-total-skus").textContent = total.toLocaleString();
  document.getElementById("kpi-active-skus").textContent = `${active} active · ${total - active} inactive`;
  document.getElementById("kpi-total-units").textContent = units.toLocaleString();
  document.getElementById("kpi-low-skus").textContent = low.toLocaleString();
  document.getElementById("kpi-stock-value").textContent = fmtMoney(value);
}

async function removeProduct(product) {
  const warning =
    `Permanently delete product "${product.productName}"?\n\n` +
    "Its stock batches and sale lines will be deleted. Sales containing other products will have their totals recalculated, and historical reports will change. " +
    "Sales and receipts left empty will also be deleted. This cannot be undone.";
  if (!confirm(warning)) return;
  try {
    await request("products/" + product.productId, { method: "DELETE" });
    resetProduct();
    await load();
    notice("Product deleted successfully.", false);
  } catch (error) {
    notice(error.message, true);
  }
}

function renderProducts() {
  const body = document.getElementById("products");
  body.replaceChildren();
  const rows = getFilteredProducts();
  document.getElementById("products-empty").hidden = rows.length > 0;
  const isAdmin = currentUser && currentUser.role === "Administrator";

  for (const product of rows) {
    const tr = document.createElement("tr");

    const nameTd = document.createElement("td");
    const strong = document.createElement("div");
    strong.className = "fw-semibold";
    strong.textContent = product.productName;
    const unitSmall = document.createElement("small");
    unitSmall.className = "text-secondary";
    unitSmall.textContent = `Unit: ${product.unit}`;
    nameTd.append(strong, unitSmall);
    tr.appendChild(nameTd);

    const catTd = document.createElement("td");
    const catPill = document.createElement("span");
    catPill.className = "status-pill";
    catPill.textContent = product.categoryName;
    catTd.appendChild(catPill);
    tr.appendChild(catTd);

    const priceTd = document.createElement("td");
    priceTd.className = "text-end tabular-nums fw-semibold";
    priceTd.textContent = fmtMoney(product.sellingPrice);
    tr.appendChild(priceTd);

    const stockTd = document.createElement("td");
    stockTd.className = "text-end tabular-nums";
    const low = product.isActive && product.availableQuantity <= product.reorderLevel;
    const stockVal = document.createElement("span");
    stockVal.className = low ? "fw-bold text-danger" : "fw-semibold";
    stockVal.textContent = `${Number(product.availableQuantity).toLocaleString()} ${product.unit}`;
    stockTd.appendChild(stockVal);
    tr.appendChild(stockTd);

    const reorderTd = document.createElement("td");
    reorderTd.className = "text-end tabular-nums text-secondary";
    reorderTd.textContent = product.reorderLevel;
    tr.appendChild(reorderTd);

    const statusTd = document.createElement("td");
    const badge = document.createElement("span");
    if (!product.isActive) {
      badge.className = "badge text-bg-secondary";
      badge.textContent = "Inactive";
    } else if (product.availableQuantity === 0) {
      badge.className = "alert-chip alert-chip-expired";
      badge.textContent = "Out of stock";
    } else if (low) {
      badge.className = "alert-chip alert-chip-near";
      badge.textContent = "Low stock";
    } else {
      badge.className = "branch-badge branch-badge-store";
      badge.textContent = "In stock";
    }
    statusTd.appendChild(badge);
    tr.appendChild(statusTd);

    if (isAdmin) {
      const actionsTd = document.createElement("td");
      actionsTd.className = "text-end text-nowrap";
      const editBtn = document.createElement("button");
      editBtn.type = "button";
      editBtn.className = "btn btn-sm btn-outline-primary";
      editBtn.textContent = "Edit";
      editBtn.addEventListener("click", () => {
        productForm.elements.id.value = product.productId;
        productForm.elements.productName.value = product.productName;
        productForm.elements.categoryId.value = product.categoryId;
        productForm.elements.sellingPrice.value = product.sellingPrice;
        productForm.elements.unit.value = product.unit;
        productForm.elements.reorderLevel.value = product.reorderLevel;
        productForm.elements.isActive.checked = product.isActive;
        document.getElementById("product-title").textContent = "Edit product";
        productForm.scrollIntoView({ behavior: "smooth", block: "nearest" });
      });

      const delBtn = document.createElement("button");
      delBtn.type = "button";
      delBtn.className = "btn btn-sm btn-outline-danger ms-1";
      delBtn.textContent = "Delete";
      delBtn.addEventListener("click", () => removeProduct(product));

      actionsTd.append(editBtn, delBtn);
      tr.appendChild(actionsTd);
    }

    body.appendChild(tr);
  }
}

function populateCategorySelects() {
  const formSelect = productForm.elements.categoryId;
  const filterSelect = document.getElementById("filter-category");
  const prevFilter = filterSelect.value;

  formSelect.replaceChildren();
  filterSelect.replaceChildren();
  const allOpt = document.createElement("option");
  allOpt.value = "";
  allOpt.textContent = "All categories";
  filterSelect.appendChild(allOpt);

  for (const cat of categoryList) {
    const fOpt = document.createElement("option");
    fOpt.value = String(cat.categoryId);
    fOpt.textContent = cat.categoryName;
    filterSelect.appendChild(fOpt);

    if (cat.isActive) {
      const opt = document.createElement("option");
      opt.value = String(cat.categoryId);
      opt.textContent = cat.categoryName;
      formSelect.appendChild(opt);
    }
  }
  filterSelect.value = prevFilter;
}

function exportCsv() {
  const rows = getFilteredProducts();
  const lines = [["Product", "Category", "Unit", "SellingPrice", "AvailableQty", "ReorderLevel", "Status"].join(",")];
  for (const p of rows) {
    lines.push([
      `"${String(p.productName).replace(/"/g, '""')}"`,
      `"${String(p.categoryName).replace(/"/g, '""')}"`,
      `"${String(p.unit).replace(/"/g, '""')}"`,
      p.sellingPrice,
      p.availableQuantity,
      p.reorderLevel,
      p.isActive ? "Active" : "Inactive",
    ].join(","));
  }
  const blob = new Blob([lines.join("\n")], { type: "text/csv;charset=utf-8;" });
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = `products-catalog-${new Date().toISOString().slice(0, 10)}.csv`;
  a.click();
  URL.revokeObjectURL(a.href);
}

async function load() {
  const branchId = typeof window.getSelectedBranchId === "function" ? window.getSelectedBranchId() : null;
  const prodPath = branchId ? "products?branchId=" + encodeURIComponent(branchId) : "products";
  const [prods, cats] = await Promise.all([request(prodPath), request("categories")]);
  productList = prods || [];
  categoryList = cats || [];
  populateCategorySelects();
  renderKpis();
  renderProducts();
}

window.addEventListener("ism:branch-changed", () => {
  if (currentUser) load().catch((err) => notice(err.message, true));
});

productForm.addEventListener("submit", async (event) => {
  event.preventDefault();
  const id = productForm.elements.id.value;
  const data = {
    productId: Number(id),
    productName: productForm.elements.productName.value.trim(),
    categoryId: Number(productForm.elements.categoryId.value),
    sellingPrice: Number(productForm.elements.sellingPrice.value),
    unit: productForm.elements.unit.value.trim(),
    reorderLevel: Number(productForm.elements.reorderLevel.value),
    isActive: productForm.elements.isActive.checked,
  };
  try {
    await request("products" + (id ? "/" + id : ""), {
      method: id ? "PUT" : "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(data),
    });
    resetProduct();
    await load();
    notice(id ? "Product updated successfully." : "Product created successfully.", false);
  } catch (error) {
    notice(error.message, true);
  }
});

document.getElementById("search").addEventListener("input", renderProducts);
document.getElementById("filter-category").addEventListener("change", renderProducts);
document.getElementById("filter-status").addEventListener("change", renderProducts);
document.getElementById("product-reset").addEventListener("click", resetProduct);
document.getElementById("export-products-csv").addEventListener("click", exportCsv);

async function start() {
  try {
    currentUser = await request("auth/me");
    const isAdmin = currentUser.role === "Administrator";
    if (isAdmin) {
      document.getElementById("product-editor").hidden = false;
      document.querySelectorAll(".admin-only-btn").forEach((el) => (el.hidden = false));
    } else {
      document.querySelectorAll(".admin-only-col").forEach((el) => (el.hidden = true));
    }
    await load();
  } catch (error) {
    notice(error.message, true);
  }
}
start();
