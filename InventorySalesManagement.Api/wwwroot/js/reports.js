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
async function sales() {
  const from = document.getElementById("from").value,
    to = document.getElementById("to").value;
  const q = new URLSearchParams();
  if (from) q.set("from", from);
  if (to) q.set("to", to);
  const data = await get("overview/sales-report?" + q);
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
}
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
