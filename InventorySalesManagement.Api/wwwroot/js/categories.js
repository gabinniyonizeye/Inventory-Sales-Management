// Dedicated Categories Management Page
let currentUser;
let categories = [];
let productCounts = new Map();

const message = document.getElementById("message");
const form = document.getElementById("category-form");

function notice(text, error) {
  message.textContent = text;
  message.className = error ? "alert alert-danger" : "alert alert-success";
  message.hidden = false;
}

async function api(path, options) {
  const response = await fetch("/api/" + path, options);
  if (response.status === 401) {
    location.href = "/";
    throw new Error("Please sign in.");
  }
  const text = await response.text();
  if (!response.ok) {
    let err = text || "The request failed.";
    try {
      const parsed = JSON.parse(text);
      err = parsed.message || parsed.title || err;
    } catch (_) {}
    throw new Error(err);
  }
  if (!text) return null;
  try {
    return JSON.parse(text);
  } catch (_) {
    return text;
  }
}

function resetForm() {
  HTMLFormElement.prototype.reset.call(form);
  form.elements.id.value = "";
  form.elements.isActive.checked = true;
  document.getElementById("category-form-title").textContent = "Add category";
}

function renderKpis(totalProducts) {
  const active = categories.filter((c) => c.isActive).length;
  document.getElementById("kpi-cat-total").textContent = categories.length.toLocaleString();
  document.getElementById("kpi-cat-active").textContent = active.toLocaleString();
  document.getElementById("kpi-cat-inactive").textContent = (categories.length - active).toLocaleString();
  document.getElementById("kpi-cat-products").textContent = totalProducts.toLocaleString();
}

function renderTable() {
  const tbody = document.getElementById("categories-tbody");
  tbody.replaceChildren();
  const q = document.getElementById("cat-search").value.trim().toLowerCase();
  const st = document.getElementById("cat-status-filter").value;
  const isAdmin = currentUser && currentUser.role === "Administrator";

  const filtered = categories.filter((c) => {
    if (q && !`${c.categoryName} ${c.description || ""}`.toLowerCase().includes(q)) return false;
    if (st === "active" && !c.isActive) return false;
    if (st === "inactive" && c.isActive) return false;
    return true;
  });

  document.getElementById("categories-empty").hidden = filtered.length > 0;

  for (const cat of filtered) {
    const tr = document.createElement("tr");

    const nameTd = document.createElement("td");
    nameTd.className = "fw-semibold";
    nameTd.textContent = cat.categoryName;
    tr.appendChild(nameTd);

    const descTd = document.createElement("td");
    descTd.className = "text-secondary small";
    descTd.textContent = cat.description || "—";
    tr.appendChild(descTd);

    const countTd = document.createElement("td");
    countTd.className = "text-end";
    const countPill = document.createElement("span");
    countPill.className = "status-pill tabular-nums";
    countPill.textContent = `${productCounts.get(cat.categoryId) || 0} SKU(s)`;
    countTd.appendChild(countPill);
    tr.appendChild(countTd);

    const statusTd = document.createElement("td");
    const badge = document.createElement("span");
    badge.className = cat.isActive ? "branch-badge branch-badge-store" : "badge text-bg-secondary";
    badge.textContent = cat.isActive ? "Active" : "Inactive";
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
        form.elements.id.value = cat.categoryId;
        form.elements.categoryName.value = cat.categoryName;
        form.elements.description.value = cat.description || "";
        form.elements.isActive.checked = cat.isActive;
        document.getElementById("category-form-title").textContent = "Edit category";
        form.scrollIntoView({ behavior: "smooth", block: "nearest" });
      });

      const delBtn = document.createElement("button");
      delBtn.type = "button";
      delBtn.className = "btn btn-sm btn-outline-danger ms-1";
      delBtn.textContent = "Delete";
      delBtn.addEventListener("click", async () => {
        if (!confirm(`Permanently delete category "${cat.categoryName}"? Categories with linked products cannot be deleted.`)) return;
        try {
          await api("categories/" + cat.categoryId, { method: "DELETE" });
          if (form.elements.id.value === String(cat.categoryId)) resetForm();
          await load();
          notice("Category deleted successfully.", false);
        } catch (err) {
          notice(err.message, true);
        }
      });

      actionsTd.append(editBtn, delBtn);
      tr.appendChild(actionsTd);
    }

    tbody.appendChild(tr);
  }
}

async function load() {
  const [cats, prods] = await Promise.all([api("categories"), api("products")]);
  categories = cats || [];
  productCounts = new Map();
  for (const p of prods || []) {
    productCounts.set(p.categoryId, (productCounts.get(p.categoryId) || 0) + 1);
  }
  renderKpis((prods || []).length);
  renderTable();
}

form.addEventListener("submit", async (e) => {
  e.preventDefault();
  const id = form.elements.id.value;
  const payload = {
    categoryId: Number(id),
    categoryName: form.elements.categoryName.value.trim(),
    description: form.elements.description.value.trim() || null,
    isActive: form.elements.isActive.checked,
  };
  try {
    await api("categories" + (id ? "/" + id : ""), {
      method: id ? "PUT" : "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload),
    });
    resetForm();
    await load();
    notice(id ? "Category updated successfully." : "Category created successfully.", false);
  } catch (err) {
    notice(err.message, true);
  }
});

document.getElementById("category-reset").addEventListener("click", resetForm);
document.getElementById("cat-search").addEventListener("input", renderTable);
document.getElementById("cat-status-filter").addEventListener("change", renderTable);

async function start() {
  try {
    currentUser = await api("auth/me");
    if (currentUser.role === "Administrator") {
      document.getElementById("category-editor").hidden = false;
    } else {
      document.querySelectorAll(".admin-only-col").forEach((el) => (el.hidden = true));
    }
    await load();
  } catch (err) {
    notice(err.message, true);
  }
}
start();
