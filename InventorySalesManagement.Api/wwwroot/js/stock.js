// Supplier and receipt management, plus stock information for both roles.
let user,
  suppliers = [],
  products = [];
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
  if (!response.ok)
    throw new Error(result?.message || result?.title || "The request failed.");
  return result;
}
function cell(row, value) {
  const td = document.createElement("td");
  td.textContent = value ?? "";
  row.appendChild(td);
}
function button(row, label, action) {
  const td = document.createElement("td");
  const b = document.createElement("button");
  b.className = "btn btn-sm btn-outline-primary";
  b.textContent = label;
  b.type = "button";
  b.addEventListener("click", action);
  td.appendChild(b);
  row.appendChild(td);
  return td;
}
function selectOptions(select, rows, id, name) {
  select.replaceChildren();
  const first = document.createElement("option");
  first.value = "";
  first.textContent = "Select";
  select.appendChild(first);
  for (const row of rows) {
    const option = document.createElement("option");
    option.value = row[id];
    option.textContent = row[name];
    select.appendChild(option);
  }
}
async function loadBatches() {
  const rows = await api("batches");
  const body = document.getElementById("batches");
  body.replaceChildren();
  for (const batch of rows) {
    const row = document.createElement("tr");
    cell(row, batch.productName);
    cell(row, batch.supplierName);
    cell(row, batch.quantityReceived);
    cell(row, batch.quantityRemaining);
    cell(row, batch.expiryDate || "No expiry");
    cell(
      row,
      batch.isCancelled ? "Cancelled" : batch.isExpired ? "Expired" : batch.isNearExpiry ? "Near expiry" : "OK",
    );
    const actions = document.createElement("td");
    if (batch.isCancelled) {
      const info = document.createElement("small");
      const when = batch.cancelledAt ? String(batch.cancelledAt).replace("T", " ").slice(0, 16) : "";
      info.textContent = "Cancelled by " + (batch.cancelledByName || "administrator") + (when ? " on " + when : "") + ": " + (batch.cancellationReason || "No reason provided");
      actions.appendChild(info);
    } else if (user.role === "Administrator") {
      const cancel = document.createElement("button");
      cancel.type = "button";
      cancel.className = "btn btn-sm btn-outline-danger";
      cancel.textContent = "Cancel batch";
      cancel.addEventListener("click", async function () {
        const reason = window.prompt("Why are you cancelling batch #" + batch.stockBatchId + "? (Required, up to 250 characters)");
        if (reason === null) return;
        if (!reason.trim() || reason.trim().length > 250) { notify("Enter a reason between 1 and 250 characters.", true); return; }
        if (!window.confirm("Cancel this batch? Only untouched batches can be cancelled.")) return;
        cancel.disabled = true;
        try {
          await api("batches/" + batch.stockBatchId + "/cancel", "POST", { reason: reason.trim() });
          await loadBatches();
          notify("Batch cancelled and its stock removed.", false);
        } catch (error) { cancel.disabled = false; notify(error.message, true); }
      });
      actions.appendChild(cancel);
    }
    row.appendChild(actions);
    body.appendChild(row);
  }
}
function renderSuppliers() {
  const body = document.getElementById("suppliers");
  body.replaceChildren();
  const search = document.getElementById("supplier-search").value.toLowerCase();
  for (const s of suppliers) {
    if (!s.supplierName.toLowerCase().includes(search)) continue;
    const row = document.createElement("tr");
    cell(row, s.supplierName);
    cell(row, s.phone);
    cell(row, s.email);
    cell(row, s.isActive ? "Active" : "Inactive");
    const actions = button(row, "Edit", function () {
      const f = document.getElementById("supplier-form");
      f.elements.id.value = s.supplierId;
      f.elements.supplierName.value = s.supplierName;
      f.elements.phone.value = s.phone || "";
      f.elements.email.value = s.email || "";
      f.elements.address.value = s.address || "";
      f.elements.isActive.checked = s.isActive;
    });
    const deleteButton = document.createElement("button");
    deleteButton.type = "button";
    deleteButton.className = "btn btn-sm btn-outline-danger ms-2";
    deleteButton.textContent = "Delete";
    deleteButton.addEventListener("click", async function () {
      if (!window.confirm("Permanently delete supplier '" + s.supplierName + "'? Suppliers linked to records cannot be deleted.")) return;
      deleteButton.disabled = true;
      try {
        await api("suppliers/" + s.supplierId, "DELETE");
        const form = document.getElementById("supplier-form");
        if (form.elements.id.value === String(s.supplierId)) {
          form.reset();
          form.elements.id.value = "";
          form.elements.isActive.checked = true;
        }
        await loadSuppliers();
        notify("Supplier deleted.", false);
      } catch (error) {
        deleteButton.disabled = false;
        notify(error.message, true);
      }
    });
    actions.appendChild(deleteButton);
    body.appendChild(row);
  }
}
async function loadSuppliers() {
  suppliers = await api("suppliers");
  renderSuppliers();
  selectOptions(
    document.getElementById("receipt-supplier"),
    suppliers.filter((s) => s.isActive),
    "supplierId",
    "supplierName",
  );
}
function addLine() {
  const row = document.createElement("tr");
  const product = document.createElement("select");
  product.className = "form-select product";
  product.required = true;
  selectOptions(product, products, "productId", "productName");
  const p = document.createElement("td");
  p.appendChild(product);
  row.appendChild(p);
  for (const [cls, type, min, step] of [
    ["quantity", "number", "1", "1"],
    ["cost", "number", "0", "0.01"],
    ["expiry", "date", "", ""],
  ]) {
    const td = document.createElement("td");
    const input = document.createElement("input");
    input.className = "form-control " + cls;
    input.type = type;
    if (min) input.min = min;
    if (step) input.step = step;
    if (cls !== "expiry") input.required = true;
    td.appendChild(input);
    row.appendChild(td);
  }
  button(row, "Remove", function () {
    row.remove();
  });
  document.getElementById("receipt-lines").appendChild(row);
}
async function loadReceipts() {
  const rows = await api("receipts");
  const body = document.getElementById("receipts");
  body.replaceChildren();
  for (const r of rows) {
    const row = document.createElement("tr");
    cell(row, String(r.receivedAt).replace("T", " ").slice(0, 16));
    cell(row, r.supplierName + (r.isCancelled ? " (Cancelled)" : ""));
    cell(row, r.receivedByName);
    const actions = button(row, "Details", async function () {
      try {
        const data = await api("receipts/" + r.stockReceiptId);
        const box = document.getElementById("receipt-detail");
        box.replaceChildren();
        const heading = document.createElement("h3");
        heading.className = "h6";
        heading.textContent =
          "Receipt #" + data.stockReceiptId + " by " + data.receivedByName;
        box.appendChild(heading);
        const list = document.createElement("ul");
        for (const line of data.lines) {
          const li = document.createElement("li");
          li.textContent =
            line.productName +
            ": " +
            line.quantityReceived +
            " received, " +
            line.quantityRemaining +
            " remaining; expiry " +
            (line.expiryDate || "none");
          list.appendChild(li);
        }
        box.appendChild(list);
      } catch (e) {
        notify(e.message, true);
      }
    });
    if (r.isCancelled) {
      const info = document.createElement("small");
      info.className = "d-block text-secondary mt-1";
      const when = r.cancelledAt ? String(r.cancelledAt).replace("T", " ").slice(0, 16) : "";
      info.textContent = "Cancelled by " + (r.cancelledByName || "administrator") + (when ? " on " + when : "") + ": " + (r.cancellationReason || "No reason provided");
      actions.appendChild(info);
    } else {
      const cancel = document.createElement("button");
      cancel.type = "button";
      cancel.className = "btn btn-sm btn-outline-danger ms-2";
      cancel.textContent = "Cancel receipt";
      cancel.addEventListener("click", async function () {
        const reason = window.prompt("Why are you cancelling receipt #" + r.stockReceiptId + "? (Required, up to 250 characters)");
        if (reason === null) return;
        if (!reason.trim() || reason.trim().length > 250) { notify("Enter a reason between 1 and 250 characters.", true); return; }
        if (!window.confirm("Cancel receipt #" + r.stockReceiptId + "? Its received stock will be removed. Receipts with stock used by sales cannot be cancelled.")) return;
        cancel.disabled = true;
        try {
          await api("receipts/" + r.stockReceiptId + "/cancel", "POST", { reason: reason.trim() });
          await loadReceipts();
          await loadBatches();
          document.getElementById("receipt-detail").replaceChildren();
          notify("Receipt cancelled and its stock removed.", false);
        } catch (error) { cancel.disabled = false; notify(error.message, true); }
      });
      actions.appendChild(cancel);
    }
    body.appendChild(row);
  }
}
document
  .getElementById("supplier-search")
  .addEventListener("input", renderSuppliers);
document
  .getElementById("supplier-reset")
  .addEventListener("click", function () {
    const f = document.getElementById("supplier-form");
    f.reset();
    f.elements.id.value = "";
    f.elements.isActive.checked = true;
  });
document
  .getElementById("supplier-form")
  .addEventListener("submit", async function (e) {
    e.preventDefault();
    const f = e.currentTarget,
      id = f.elements.id.value;
    const data = {
      supplierName: f.elements.supplierName.value,
      phone: f.elements.phone.value || null,
      email: f.elements.email.value || null,
      address: f.elements.address.value || null,
      isActive: f.elements.isActive.checked,
    };
    try {
      await api("suppliers" + (id ? "/" + id : ""), id ? "PUT" : "POST", data);
      f.reset();
      f.elements.id.value = "";
      f.elements.isActive.checked = true;
      await loadSuppliers();
      notify("Supplier saved.", false);
    } catch (error) {
      notify(error.message, true);
    }
  });
document.getElementById("add-line").addEventListener("click", addLine);
document
  .getElementById("receipt-form")
  .addEventListener("submit", async function (e) {
    e.preventDefault();
    const items = [];
    for (const row of document.querySelectorAll("#receipt-lines tr")) {
      items.push({
        productId: Number(row.querySelector(".product").value),
        quantity: Number(row.querySelector(".quantity").value),
        unitCost:
          row.querySelector(".cost").value === ""
            ? null
            : Number(row.querySelector(".cost").value),
        expiryDate: row.querySelector(".expiry").value || null,
      });
    }
    try {
      await api("receipts", "POST", {
        supplierId: Number(document.getElementById("receipt-supplier").value),
        notes: document.getElementById("receipt-notes").value || null,
        items: items,
      });
      document.getElementById("receipt-lines").replaceChildren();
      addLine();
      await loadReceipts();
      await loadBatches();
      notify("Stock receipt saved.", false);
    } catch (error) {
      notify(error.message, true);
    }
  });
async function start() {
  try {
    user = await api("auth/me");
    await loadBatches();
    if (user.role === "Administrator") {
      document.getElementById("admin-area").hidden = false;
      await loadSuppliers();
      products = await api("receipts/products");
      addLine();
      await loadReceipts();
    }
    // Follow a direct navigation link after the role-specific section is visible.
    if (location.hash) {
      const section = document.getElementById(location.hash.slice(1));
      if (section && section.offsetParent !== null) section.scrollIntoView();
    }
  } catch (error) {
    notify(error.message, true);
  }
}
start();
