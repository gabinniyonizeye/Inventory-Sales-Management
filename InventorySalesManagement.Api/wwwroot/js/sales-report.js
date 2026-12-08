// Dedicated Sales Analytics & Printable Report Page
let lastData = null;
let reportReady = false;
let reportRequest = 0;

const exportPdfBtn = document.getElementById("export-pdf");

function fmtMoney(v) {
  return Number(v || 0).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function showError(err) {
  const box = document.getElementById("message");
  box.textContent = err.message || String(err);
  box.hidden = false;
}

function clearError() {
  document.getElementById("message").hidden = true;
}

async function get(path) {
  const response = await fetch("/api/" + path);
  if (response.status === 401) {
    location.href = "/";
    throw new Error("Please sign in.");
  }
  if (!response.ok) throw new Error("Could not load sales report. Check dates and try again.");
  return response.json();
}

function dateText(d) {
  return d.getFullYear() + "-" + String(d.getMonth() + 1).padStart(2, "0") + "-" + String(d.getDate()).padStart(2, "0");
}

function setPeriod(period) {
  const end = new Date();
  const start = new Date(end.getFullYear(), end.getMonth(), end.getDate());
  if (period === "weekly") start.setDate(start.getDate() - 6);
  if (period === "monthly") start.setDate(1);
  if (period === "30d") start.setDate(start.getDate() - 29);
  document.getElementById("from").value = dateText(start);
  document.getElementById("to").value = dateText(end);
  document.querySelectorAll("[data-period]").forEach((b) => b.classList.toggle("active", b.dataset.period === period));
}

function renderChart(days) {
  const host = document.getElementById("sr-chart");
  if (!days || days.length === 0) {
    host.innerHTML = `<p class="text-secondary small text-center py-4 mb-0">No sales chart data for the selected dates.</p>`;
    return;
  }
  const ordered = [...days].sort((a, b) => String(a.SaleDay).localeCompare(String(b.SaleDay)));
  const maxVal = Math.max(...ordered.map((d) => Number(d.TotalAmount || 0)), 1);
  const w = 780;
  const h = 210;
  const padL = 56;
  const padR = 16;
  const padT = 18;
  const padB = 34;
  const chartW = w - padL - padR;
  const chartH = h - padT - padB;
  const slot = chartW / ordered.length;
  const barW = Math.min(44, Math.max(10, slot * 0.56));

  let grid = "";
  for (let i = 0; i <= 3; i++) {
    const y = padT + (chartH / 3) * i;
    const val = maxVal * (1 - i / 3);
    grid += `<line class="svg-chart-grid" x1="${padL}" y1="${y}" x2="${w - padR}" y2="${y}" />`;
    grid += `<text class="svg-chart-label" x="${padL - 8}" y="${y + 4}" text-anchor="end">${val >= 1000 ? (val / 1000).toFixed(1) + "k" : Math.round(val)}</text>`;
  }

  let bars = "";
  ordered.forEach((d, idx) => {
    const val = Number(d.TotalAmount || 0);
    const bh = Math.max(2, (val / maxVal) * chartH);
    const x = padL + idx * slot + (slot - barW) / 2;
    const y = padT + chartH - bh;
    const label = String(d.SaleDay).slice(5, 10);
    bars += `<rect class="svg-chart-bar" x="${x}" y="${y}" width="${barW}" height="${bh}" rx="5" fill="url(#srBarGrad)"><title>${String(d.SaleDay).slice(0, 10)}: ${fmtMoney(val)} (${d.SalesCount} orders)</title></rect>`;
    if (ordered.length <= 14 || idx % Math.ceil(ordered.length / 10) === 0) {
      bars += `<text class="svg-chart-label" x="${x + barW / 2}" y="${h - 10}" text-anchor="middle">${label}</text>`;
    }
  });

  host.innerHTML = `
    <svg class="svg-chart" viewBox="0 0 ${w} ${h}" preserveAspectRatio="xMidYMid meet">
      <defs>
        <linearGradient id="srBarGrad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#2563eb" />
          <stop offset="100%" stop-color="#0ea5e9" />
        </linearGradient>
      </defs>
      ${grid}
      ${bars}
    </svg>`;
}

async function loadSalesReport() {
  const from = document.getElementById("from").value;
  const to = document.getElementById("to").value;
  reportReady = false;
  exportPdfBtn.disabled = true;
  const reqId = ++reportRequest;
  if (!from || !to || from > to) throw new Error("Choose a valid start and end date.");

  const data = await get(`overview/sales-report?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`);
  if (reqId !== reportRequest) return;
  lastData = { from, to, ...data };

  const days = data.days || [];
  const prods = data.products || [];
  const totalRev = days.reduce((s, d) => s + Number(d.TotalAmount || 0), 0);
  const totalTx = days.reduce((s, d) => s + Number(d.SalesCount || 0), 0);
  const aov = totalTx > 0 ? totalRev / totalTx : 0;

  document.getElementById("kpi-sr-revenue").textContent = fmtMoney(totalRev);
  document.getElementById("kpi-sr-tx").textContent = totalTx.toLocaleString();
  document.getElementById("kpi-sr-aov").textContent = fmtMoney(aov);
  document.getElementById("kpi-sr-top").textContent = prods.length > 0 ? prods[0].ProductName : "—";
  document.getElementById("report-period").textContent = `Showing sales performance from ${from} to ${to}`;
  document.getElementById("report-total").textContent = `${totalTx} order(s) · ${fmtMoney(totalRev)}`;

  renderChart(days);

  const daysBody = document.getElementById("sr-days-tbody");
  daysBody.replaceChildren();
  document.getElementById("sr-days-empty").hidden = days.length > 0;
  for (const d of days) {
    const tr = document.createElement("tr");
    tr.innerHTML = `<td class="tabular-nums fw-semibold">${String(d.SaleDay).slice(0, 10)}</td><td class="text-end tabular-nums">${d.SalesCount}</td><td class="text-end tabular-nums fw-semibold">${fmtMoney(d.TotalAmount)}</td>`;
    daysBody.appendChild(tr);
  }

  const prodsBody = document.getElementById("sr-products-tbody");
  prodsBody.replaceChildren();
  document.getElementById("sr-products-empty").hidden = prods.length > 0;
  for (const p of prods) {
    const share = totalRev > 0 ? Math.round((Number(p.Revenue || 0) / totalRev) * 100) : 0;
    const tr = document.createElement("tr");
    const nameTd = document.createElement("td");
    nameTd.className = "fw-semibold";
    nameTd.textContent = p.ProductName;
    const qtyTd = document.createElement("td");
    qtyTd.className = "text-end tabular-nums";
    qtyTd.textContent = Number(p.QuantitySold).toLocaleString();
    const revTd = document.createElement("td");
    revTd.className = "text-end tabular-nums fw-semibold";
    revTd.textContent = fmtMoney(p.Revenue);
    const shareTd = document.createElement("td");
    shareTd.innerHTML = `<div class="d-flex align-items-center gap-2"><div class="rank-bar-track flex-grow-1 mt-0"><div class="rank-bar-fill" style="width:${share}%"></div></div><small class="tabular-nums text-secondary">${share}%</small></div>`;
    tr.append(nameTd, qtyTd, revTd, shareTd);
    prodsBody.appendChild(tr);
  }

  reportReady = true;
  exportPdfBtn.disabled = false;
  clearError();
}

function exportCsv() {
  if (!lastData) return;
  const lines = [`Sales Report (${lastData.from} to ${lastData.to})`, "", "Date,Orders,Revenue"];
  for (const d of lastData.days || []) lines.push([String(d.SaleDay).slice(0, 10), d.SalesCount, d.TotalAmount].join(","));
  lines.push("", "Product,QuantitySold,Revenue");
  for (const p of lastData.products || []) lines.push([`"${String(p.ProductName).replace(/"/g, '""')}"`, p.QuantitySold, p.Revenue].join(","));
  const blob = new Blob([lines.join("\n")], { type: "text/csv;charset=utf-8;" });
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = `sales-report-${lastData.from}-to-${lastData.to}.csv`;
  a.click();
  URL.revokeObjectURL(a.href);
}

document.querySelectorAll("[data-period]").forEach((btn) => {
  btn.addEventListener("click", () => {
    setPeriod(btn.dataset.period);
    loadSalesReport().catch(showError);
  });
});

document.getElementById("dates").addEventListener("submit", (e) => {
  e.preventDefault();
  document.querySelectorAll("[data-period]").forEach((b) => b.classList.remove("active"));
  loadSalesReport().catch(showError);
});

exportPdfBtn.addEventListener("click", () => {
  if (reportReady) window.print();
});

document.getElementById("export-sales-csv").addEventListener("click", exportCsv);

setPeriod("weekly");
loadSalesReport().catch(showError);
