// Dedicated Suppliers Management Page (Administrator)
let suppliers = [];
const message = document.getElementById("message");
const form = document.getElementById("supplier-form");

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
  if (response.status === 403) {
    throw new Error("Administrator access is required to manage suppliers.");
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

function resetForm() {
  HTMLFormElement.prototype.reset.call(form);
  form.elements.id.value = "";
  form.elements.isActive.checked = true;
  document.getElementById("supplier-form-title").textContent = "Add supplier";
}

function renderKpis() {
  const active = suppliers.filter((s) => s.isActive).length;
  const withEmail = suppliers.filter((s) => s.email && s.email.trim()).length;
  document.getElementById("kpi-sup-total").textContent = suppliers.length.toLocaleString();
  document.getElementById("kpi-sup-active").textContent = active.toLocaleString();
  document.getElementById("kpi-sup-inactive").textContent = (suppliers.length - active).toLocaleString();
  document.getElementById("kpi-sup-email").textContent = withEmail.toLocaleString();
}

function renderTable() {
  const tbody = document.getElementById("suppliers-tbody");
  tbody.replaceChildren();
  const q = document.getElementById("supplier-search").value.trim().toLowerCase();
  const st = document.getElementById("supplier-status-filter").value;

  const rows = suppliers.filter((s) => {
    if (q && !`${s.supplierName} ${s.phone || ""} ${s.email || ""} ${s.address || ""}`.toLowerCase().includes(q)) return false;
    if (st === "active" && !s.isActive) return false;
    if (st === "inactive" && s.isActive) return false;
    return true;
  });

  document.getElementById("suppliers-empty").hidden = rows.length > 0;

  for (const s of rows) {
    const tr = document.createElement("tr");

    const nameTd = document.createElement("td");
    const nameEl = document.createElement("div");
    nameEl.className = "fw-semibold";
    nameEl.textContent = s.supplierName;
    nameTd.appendChild(nameEl);
    if (s.address) {
      const addrEl = document.createElement("small");
      addrEl.className = "text-secondary";
      addrEl.textContent = s.address;
      nameTd.appendChild(addrEl);
    }
    tr.appendChild(nameTd);

    const phoneTd = document.createElement("td");
    phoneTd.className = "tabular-nums small";
    phoneTd.textContent = s.phone || "—";
    tr.appendChild(phoneTd);

    const emailTd = document.createElement("td");
    emailTd.className = "small text-secondary";
    emailTd.textContent = s.email || "—";
    tr.appendChild(emailTd);

    const statusTd = document.createElement("td");
    const badge = document.createElement("span");
    badge.className = s.isActive ? "branch-badge branch-badge-store" : "badge text-bg-secondary";
    badge.textContent = s.isActive ? "Active" : "Inactive";
    statusTd.appendChild(badge);
    tr.appendChild(statusTd);

    const actionsTd = document.createElement("td");
    actionsTd.className = "text-end text-nowrap";
    const editBtn = document.createElement("button");
    editBtn.type = "button";
    editBtn.className = "btn btn-sm btn-outline-primary";
    editBtn.textContent = "Edit";
    editBtn.addEventListener("click", () => {
      form.elements.id.value = s.supplierId;
      form.elements.supplierName.value = s.supplierName;
      form.elements.phone.value = s.phone || "";
      form.elements.email.value = s.email || "";
      form.elements.address.value = s.address || "";
      form.elements.isActive.checked = s.isActive;
      document.getElementById("supplier-form-title").textContent = "Edit supplier";
      form.scrollIntoView({ behavior: "smooth", block: "nearest" });
    });

    const delBtn = document.createElement("button");
    delBtn.type = "button";
    delBtn.className = "btn btn-sm btn-outline-danger ms-1";
    delBtn.textContent = "Delete";
    delBtn.addEventListener("click", async () => {
      if (!confirm(`Permanently delete supplier "${s.supplierName}"? Suppliers linked to receipts cannot be deleted.`)) return;
      delBtn.disabled = true;
      try {
        await api("suppliers/" + s.supplierId, "DELETE");
        if (form.elements.id.value === String(s.supplierId)) resetForm();
        await load();
        notify("Supplier deleted successfully.", false);
      } catch (err) {
        delBtn.disabled = false;
        notify(err.message, true);
      }
    });

    actionsTd.append(editBtn, delBtn);
    tr.appendChild(actionsTd);
    tbody.appendChild(tr);
  }
}

async function load() {
  suppliers = (await api("suppliers")) || [];
  renderKpis();
  renderTable();
}

form.addEventListener("submit", async (e) => {
  e.preventDefault();
  const id = form.elements.id.value;
  const payload = {
    supplierName: form.elements.supplierName.value.trim(),
    phone: form.elements.phone.value.trim() || null,
    email: form.elements.email.value.trim() || null,
    address: form.elements.address.value.trim() || null,
    isActive: form.elements.isActive.checked,
  };
  try {
    await api("suppliers" + (id ? "/" + id : ""), id ? "PUT" : "POST", payload);
    resetForm();
    await load();
    notify(id ? "Supplier updated successfully." : "Supplier created successfully.", false);
  } catch (err) {
    notify(err.message, true);
  }
});

document.getElementById("supplier-reset").addEventListener("click", resetForm);
document.getElementById("supplier-search").addEventListener("input", renderTable);
document.getElementById("supplier-status-filter").addEventListener("change", renderTable);

async function start() {
  try {
    const user = await api("auth/me");
    if (user.role !== "Administrator") {
      notify("Administrator access is required to manage suppliers.", true);
      return;
    }
    await load();
  } catch (err) {
    notify(err.message, true);
  }
}
start();
