async function get(path) {
  const response = await fetch("/api/" + path);
  if (response.status === 401) {
    location.href = "/";
    throw new Error("Please sign in.");
  }
  if (!response.ok)
    throw new Error(
      "Could not load the report. Check the dates and try again.",
    );
  return response.json();
}
function table(id, headers, rows) {
  const box = document.getElementById(id);
  box.replaceChildren();
  const wrap = document.createElement("div");
  wrap.className = "table-responsive";
  const table = document.createElement("table");
  table.className = "table table-sm";
  const head = document.createElement("thead"),
    tr = document.createElement("tr");
  for (const h of headers) {
    const th = document.createElement("th");
    th.textContent = h;
    tr.appendChild(th);
  }
  head.appendChild(tr);
  table.appendChild(head);
  const body = document.createElement("tbody");
  for (const row of rows) {
    const tr = document.createElement("tr");
    for (const value of row) {
      const td = document.createElement("td");
      td.textContent = value ?? "";
      tr.appendChild(td);
    }
    body.appendChild(tr);
  }
  table.appendChild(body);
  wrap.appendChild(table);
  box.appendChild(wrap);
  if (rows.length === 0) {
    const p = document.createElement("p");
    p.textContent = "No records found.";
    box.appendChild(p);
  }
}
function error(e) {
  const box = document.getElementById("message");
  box.textContent = e.message;
  box.hidden = false;
}
const exportButton = document.getElementById("export-pdf");
let reportReady = false;
let reportRequest = 0;

// Use local calendar dates so the chosen day does not shift with UTC time.
function dateText(date) {
  return date.getFullYear() + "-" + String(date.getMonth() + 1).padStart(2, "0") + "-" + String(date.getDate()).padStart(2, "0");
}
function setPeriod(period) {
  const end = new Date();
  const start = new Date(end.getFullYear(), end.getMonth(), end.getDate());
  if (period === "weekly") start.setDate(start.getDate() - 6);
  if (period === "monthly") start.setDate(1);
  document.getElementById("from").value = dateText(start);
  document.getElementById("to").value = dateText(end);
}
function invalidateReport() {
  reportReady = false;
  exportButton.disabled = true;
  reportRequest++;
}
async function sales() {
  const from = document.getElementById("from").value,
    to = document.getElementById("to").value;
  invalidateReport();
  const requestId = reportRequest;
  if (!from || !to || from > to) throw new Error("Choose a valid start and end date.");
  const q = new URLSearchParams();
  if (from) q.set("from", from);
  if (to) q.set("to", to);
  const data = await get("overview/sales-report?" + q);
  // Ignore a late response if another period was chosen while it was loading.
  if (requestId !== reportRequest) return;
  table(
    "days",
    ["Date", "Sales", "Total"],
    data.days.map((x) => [
      String(x.SaleDay).slice(0, 10),
      x.SalesCount,
      x.TotalAmount,
    ]),
  );
  table(
    "sold",
    ["Product", "Quantity", "Revenue"],
    data.products.map((x) => [x.ProductName, x.QuantitySold, x.Revenue]),
  );
  let total = 0;
  let count = 0;
  for (const row of data.days) {
    total += Number(row.TotalAmount);
    count += Number(row.SalesCount);
  }
  document.getElementById("report-period").textContent = "Period: " + from + " to " + to;
  document.getElementById("report-total").textContent = "Sales: " + count + " transaction(s) · Total: " + total.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  reportReady = true;
  exportButton.disabled = false;
}
for (const button of document.querySelectorAll("[data-period]")) {
  button.addEventListener("click", async function () {
    setPeriod(button.dataset.period);
    try { await sales(); document.getElementById("message").hidden = true; }
    catch (ex) { error(ex); }
  });
}
document.getElementById("from").addEventListener("input", invalidateReport);
document.getElementById("to").addEventListener("input", invalidateReport);
exportButton.addEventListener("click", function () {
  if (reportReady) window.print();
});
document.getElementById("dates").addEventListener("submit", async function (e) {
  e.preventDefault();
  try {
    await sales();
    document.getElementById("message").hidden = true;
  } catch (ex) {
    error(ex);
  }
});
async function start() {
  try {
    setPeriod("daily");
    const data = await get("overview/dashboard");
    const rows = [];
    for (const x of data.low)
      rows.push(["Low stock", x.ProductName, x.Available, ""]);
    for (const x of data.near)
      rows.push([
        "Near expiry",
        x.ProductName,
        x.QuantityRemaining,
        String(x.ExpiryDate).slice(0, 10),
      ]);
    for (const x of data.expired)
      rows.push([
        "Expired",
        x.ProductName,
        x.QuantityRemaining,
        String(x.ExpiryDate).slice(0, 10),
      ]);
    table("alerts", ["Alert", "Product", "Quantity", "Expiry"], rows);
    const inventory = await get("overview/inventory-report");
    table(
      "inventory",
      ["Product", "Category", "Available", "Expired", "Status"],
      inventory.map((x) => [
        x.ProductName,
        x.CategoryName,
        x.Available,
        x.ExpiredQuantity,
        x.StockStatus,
      ]),
    );
    await sales();
  } catch (ex) {
    error(ex);
  }
}
start();
