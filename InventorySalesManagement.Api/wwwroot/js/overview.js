// Executive Business Intelligence Dashboard — SVG charts, live trackers, financial gauges, and CSV export.
let lastOverviewUser = null;
let selectedWindowDays = 7;
let lastExportSnapshot = null;

function tr(key, fallback) {
  return typeof window.t === "function" ? window.t(key, fallback) : fallback;
}

function dashboardMoney(value) {
  return Number(value || 0).toLocaleString(undefined, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  });
}

function dashboardCompact(value) {
  const n = Number(value || 0);
  if (Math.abs(n) >= 1_000_000) return (n / 1_000_000).toFixed(1) + "M";
  if (Math.abs(n) >= 1_000) return (n / 1_000).toFixed(1) + "k";
  return n.toFixed(0);
}

function dashboardDate(offset) {
  const day = new Date();
  day.setDate(day.getDate() + offset);
  return (
    day.getFullYear() +
    "-" +
    String(day.getMonth() + 1).padStart(2, "0") +
    "-" +
    String(day.getDate()).padStart(2, "0")
  );
}

async function dashboardRequest(path) {
  const response = await fetch("/api/" + path);
  if (!response.ok)
    throw new Error("Unable to load the dashboard. Please try again.");
  return response.json();
}

function applyOverviewHeaders(isAdmin) {
  document.getElementById("dashboard-title").textContent = isAdmin
    ? tr("businessOverview", "Business overview")
    : tr("salesWorkspace", "Sales workspace");
  document.getElementById("dashboard-subtitle").textContent = isAdmin
    ? tr("businessSubtitle", "See sales and stock that need your attention.")
    : tr("salesSubtitle", "Record a sale and check your stock.");
}

function renderSvgRevenueChart(days) {
  const container = document.getElementById("sales-chart");
  container.replaceChildren();

  const total = days.reduce((acc, d) => acc + d.amount, 0);
  const avg = days.length ? total / days.length : 0;
  const max = Math.max(0, ...days.map((d) => d.amount));
  const peak = days.reduce((best, d) => (d.amount > best.amount ? d : best), { date: "—", amount: 0 });

  document.getElementById("chart-daily-avg").textContent = dashboardMoney(avg);
  document.getElementById("chart-peak-day").textContent =
    peak.amount > 0 ? `${peak.date.slice(5)} (${dashboardCompact(peak.amount)})` : "—";

  if (max === 0) {
    const empty = document.createElement("p");
    empty.className = "text-secondary small my-4 text-center";
    empty.textContent = tr("noSalesInPeriod", "No sales recorded in this period.");
    container.appendChild(empty);
    return;
  }

  const ns = "http://www.w3.org/2000/svg";
  const width = 680;
  const height = 225;
  const padL = 52;
  const padR = 16;
  const padT = 18;
  const padB = 30;
  const plotW = width - padL - padR;
  const plotH = height - padT - padB;

  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", `0 0 ${width} ${height}`);
  svg.setAttribute("class", "svg-chart");

  // Gradient definitions
  const defs = document.createElementNS(ns, "defs");
  defs.innerHTML = `
    <linearGradient id="revBarGrad" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#2563eb" stop-opacity="0.95"/>
      <stop offset="100%" stop-color="#38bdf8" stop-opacity="0.65"/>
    </linearGradient>
    <linearGradient id="revAreaGrad" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#2563eb" stop-opacity="0.22"/>
      <stop offset="100%" stop-color="#2563eb" stop-opacity="0.0"/>
    </linearGradient>`;
  svg.appendChild(defs);

  // Horizontal gridlines (4 ticks)
  for (let i = 0; i <= 3; i++) {
    const ratio = i / 3;
    const y = padT + plotH * (1 - ratio);
    const line = document.createElementNS(ns, "line");
    line.setAttribute("x1", String(padL));
    line.setAttribute("x2", String(width - padR));
    line.setAttribute("y1", y.toFixed(1));
    line.setAttribute("y2", y.toFixed(1));
    line.setAttribute("class", "svg-chart-grid");
    svg.appendChild(line);

    const lbl = document.createElementNS(ns, "text");
    lbl.setAttribute("x", String(padL - 8));
    lbl.setAttribute("y", (y + 4).toFixed(1));
    lbl.setAttribute("text-anchor", "end");
    lbl.setAttribute("class", "svg-chart-label");
    lbl.textContent = dashboardCompact(max * ratio);
    svg.appendChild(lbl);
  }

  const slotW = plotW / days.length;
  const barW = Math.min(34, Math.max(8, slotW * 0.56));
  const points = [];

  days.forEach((d, idx) => {
    const cx = padL + idx * slotW + slotW / 2;
    const h = (d.amount / max) * plotH;
    const y = padT + plotH - h;
    points.push({ x: cx, y });

    // Bar
    const rect = document.createElementNS(ns, "rect");
    rect.setAttribute("x", (cx - barW / 2).toFixed(1));
    rect.setAttribute("y", y.toFixed(1));
    rect.setAttribute("width", barW.toFixed(1));
    rect.setAttribute("height", Math.max(2, h).toFixed(1));
    rect.setAttribute("rx", "4");
    rect.setAttribute("fill", d.date === peak.date ? "#10b981" : "url(#revBarGrad)");
    rect.setAttribute("class", "svg-chart-bar");

    const title = document.createElementNS(ns, "title");
    title.textContent = `${d.date}: ${dashboardMoney(d.amount)}`;
    rect.appendChild(title);
    svg.appendChild(rect);

    // X-axis labels (thin out for 30D so labels never overlap)
    const showLabel =
      days.length <= 10 ||
      idx === 0 ||
      idx === days.length - 1 ||
      idx % Math.ceil(days.length / 7) === 0;
    if (showLabel) {
      const xl = document.createElementNS(ns, "text");
      xl.setAttribute("x", cx.toFixed(1));
      xl.setAttribute("y", String(height - 8));
      xl.setAttribute("text-anchor", "middle");
      xl.setAttribute("class", "svg-chart-label");
      xl.textContent =
        days.length <= 7
          ? new Date(d.date + "T12:00:00").toLocaleDateString(undefined, { weekday: "short" })
          : d.date.slice(5);
      svg.appendChild(xl);
    }
  });

  // Smooth trend polyline + area overlay
  if (points.length > 1) {
    const linePath = points.map((p, i) => `${i === 0 ? "M" : "L"}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(" ");
    const areaPath = `${linePath} L${points[points.length - 1].x.toFixed(1)},${(padT + plotH).toFixed(1)} L${points[0].x.toFixed(1)},${(padT + plotH).toFixed(1)} Z`;

    const area = document.createElementNS(ns, "path");
    area.setAttribute("d", areaPath);
    area.setAttribute("fill", "url(#revAreaGrad)");
    area.setAttribute("pointer-events", "none");
    svg.insertBefore(area, svg.children[defs ? 1 : 0]);

    const poly = document.createElementNS(ns, "path");
    poly.setAttribute("d", linePath);
    poly.setAttribute("fill", "none");
    poly.setAttribute("stroke", "#2563eb");
    poly.setAttribute("stroke-width", "2");
    poly.setAttribute("stroke-linecap", "round");
    poly.setAttribute("pointer-events", "none");
    svg.appendChild(poly);
  }

  container.appendChild(svg);
}

function renderInventoryDonut(inventory) {
  const total = inventory.length;
  const okCount = inventory.filter((i) => i.StockStatus === "OK").length;
  const lowCount = inventory.filter((i) => i.StockStatus === "Low stock").length;
  const outCount = inventory.filter((i) => i.StockStatus === "Out of stock").length;
  const healthPct = total > 0 ? Math.round((okCount / total) * 100) : 100;

  document.getElementById("stock-health-score").textContent = healthPct + "%";
  const bar = document.getElementById("stock-health-bar");
  bar.style.width = healthPct + "%";
  bar.style.background =
    healthPct >= 75
      ? "linear-gradient(90deg, #10b981, #34d399)"
      : healthPct >= 45
        ? "linear-gradient(90deg, #f59e0b, #fbbf24)"
        : "linear-gradient(90deg, #ef4444, #f87171)";

  document.getElementById("inventory-count").textContent = `${total} SKUs`;

  const wrap = document.getElementById("inventory-donut");
  wrap.replaceChildren();

  const radius = 50;
  const circumference = 2 * Math.PI * radius;
  const segOk = total ? (okCount / total) * circumference : circumference;
  const segLow = total ? (lowCount / total) * circumference : 0;
  const segOut = total ? (outCount / total) * circumference : 0;

  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", "0 0 136 136");
  svg.setAttribute("class", "donut-svg");

  svg.innerHTML = `
    <circle cx="68" cy="68" r="${radius}" fill="none" stroke="var(--chart-grid)" stroke-width="14"/>
    <circle cx="68" cy="68" r="${radius}" fill="none" stroke="#10b981" stroke-width="14"
      stroke-dasharray="${segOk.toFixed(2)} ${circumference.toFixed(2)}"
      transform="rotate(-90 68 68)"/>
    <circle cx="68" cy="68" r="${radius}" fill="none" stroke="#f59e0b" stroke-width="14"
      stroke-dasharray="${segLow.toFixed(2)} ${circumference.toFixed(2)}"
      stroke-dashoffset="${(-segOk).toFixed(2)}"
      transform="rotate(-90 68 68)"/>
    <circle cx="68" cy="68" r="${radius}" fill="none" stroke="#ef4444" stroke-width="14"
      stroke-dasharray="${segOut.toFixed(2)} ${circumference.toFixed(2)}"
      stroke-dashoffset="${(-(segOk + segLow)).toFixed(2)}"
      transform="rotate(-90 68 68)"/>
    <text x="68" y="66" text-anchor="middle" font-size="22" font-weight="800" fill="var(--text-main)">${healthPct}%</text>
    <text x="68" y="83" text-anchor="middle" font-size="10" font-weight="700" fill="var(--text-muted)">${tr("healthyLabel", "HEALTHY")}</text>`;

  const legend = document.createElement("div");
  legend.className = "donut-legend";
  const rows = [
    { color: "#10b981", label: tr("healthyStock", "Healthy"), count: okCount },
    { color: "#f59e0b", label: tr("lowStockLabel", "Low stock"), count: lowCount },
    { color: "#ef4444", label: tr("outOfStockLabel", "Out of stock"), count: outCount },
  ];
  for (const r of rows) {
    const div = document.createElement("div");
    div.className = "legend-row";
    const left = document.createElement("span");
    const dot = document.createElement("span");
    dot.className = "legend-dot";
    dot.style.background = r.color;
    left.append(dot, document.createTextNode(r.label));
    const right = document.createElement("strong");
    right.className = "tabular-nums";
    right.textContent = r.count;
    div.append(left, right);
    legend.appendChild(div);
  }
  wrap.append(svg, legend);

  // Category volume progress bars
  const catMap = new Map();
  for (const item of inventory) {
    const cat = item.CategoryName || "Other";
    catMap.set(cat, (catMap.get(cat) || 0) + Number(item.Available || 0));
  }
  const topCats = [...catMap.entries()].sort((a, b) => b[1] - a[1]).slice(0, 4);
  const maxUnits = topCats.length ? Math.max(1, topCats[0][1]) : 1;

  const catBox = document.getElementById("category-bars");
  catBox.replaceChildren();
  for (const [catName, qty] of topCats) {
    const row = document.createElement("div");
    row.className = "mb-2";
    const top = document.createElement("div");
    top.className = "d-flex justify-content-between small";
    const nSpan = document.createElement("span");
    nSpan.textContent = catName;
    const qSpan = document.createElement("strong");
    qSpan.className = "tabular-nums";
    qSpan.textContent = qty.toLocaleString();
    top.append(nSpan, qSpan);

    const track = document.createElement("div");
    track.className = "rank-bar-track";
    const fill = document.createElement("div");
    fill.className = "rank-bar-fill";
    fill.style.width = Math.max(4, Math.round((qty / maxUnits) * 100)) + "%";
    track.appendChild(fill);
    row.append(top, track);
    catBox.appendChild(row);
  }
}

function renderTopProducts(products) {
  const box = document.getElementById("top-products-list");
  box.replaceChildren();

  const top = (products || []).slice(0, 5);
  if (top.length === 0) {
    const p = document.createElement("p");
    p.className = "text-secondary small mb-0";
    p.textContent = tr("noSalesInPeriod", "No sales recorded in this period.");
    box.appendChild(p);
    return;
  }

  const maxRev = Math.max(1, ...top.map((p) => Number(p.Revenue || 0)));
  top.forEach((prod, i) => {
    const rev = Number(prod.Revenue || 0);
    const pct = Math.max(5, Math.round((rev / maxRev) * 100));

    const item = document.createElement("div");
    item.className = "rank-item";

    const head = document.createElement("div");
    head.className = "d-flex justify-content-between align-items-center gap-2";

    const left = document.createElement("div");
    left.className = "d-flex align-items-center gap-2 min-w-0";
    const badge = document.createElement("span");
    badge.className = "rank-badge";
    badge.textContent = "#" + (i + 1);
    const name = document.createElement("span");
    name.className = "fw-semibold small text-truncate";
    name.textContent = prod.ProductName;
    left.append(badge, name);

    const right = document.createElement("div");
    right.className = "text-end text-nowrap";
    const revEl = document.createElement("strong");
    revEl.className = "small tabular-nums d-block";
    revEl.textContent = dashboardMoney(rev);
    const qtyEl = document.createElement("small");
    qtyEl.className = "text-secondary";
    qtyEl.textContent = `${Number(prod.QuantitySold || 0).toLocaleString()} ${tr("unitsSold", "sold")}`;
    right.append(revEl, qtyEl);

    head.append(left, right);

    const track = document.createElement("div");
    track.className = "rank-bar-track";
    const fill = document.createElement("div");
    fill.className = "rank-bar-fill";
    fill.style.width = pct + "%";
    if (i === 0) fill.style.background = "linear-gradient(90deg, #10b981, #34d399)";
    track.appendChild(fill);

    item.append(head, track);
    box.appendChild(item);
  });
}

function renderBranchNetwork(branches, transfers) {
  const bBox = document.getElementById("branch-tracker-list");
  bBox.replaceChildren();

  const active = (branches || []).filter((b) => b.isActive).slice(0, 4);
  const totalUnits = Math.max(1, active.reduce((s, b) => s + Number(b.availableUnits || 0), 0));

  for (const b of active) {
    const units = Number(b.availableUnits || 0);
    const share = Math.round((units / totalUnits) * 100);

    const row = document.createElement("div");
    row.className = "rank-item";

    const top = document.createElement("div");
    top.className = "d-flex justify-content-between align-items-center gap-2";

    const left = document.createElement("div");
    left.className = "d-flex align-items-center gap-2";
    const code = document.createElement("code");
    code.className = "fw-bold";
    code.textContent = b.branchCode;
    const title = document.createElement("span");
    title.className = "small fw-semibold";
    title.textContent = `${b.branchName} (${b.city})`;
    const typePill = document.createElement("span");
    typePill.className = "branch-badge " + (b.isWarehouse ? "branch-badge-wh" : "branch-badge-store");
    typePill.textContent = b.isWarehouse ? tr("typeWarehouse", "Warehouse") : tr("typeStore", "Store");
    left.append(code, title, typePill);

    const right = document.createElement("strong");
    right.className = "small tabular-nums";
    right.textContent = `${units.toLocaleString()} (${share}%)`;
    top.append(left, right);

    const track = document.createElement("div");
    track.className = "rank-bar-track";
    const fill = document.createElement("div");
    fill.className = "rank-bar-fill";
    fill.style.width = Math.max(units > 0 ? 4 : 0, share) + "%";
    track.appendChild(fill);

    row.append(top, track);
    bBox.appendChild(row);
  }

  const tBox = document.getElementById("recent-transfers-list");
  tBox.replaceChildren();
  const recent = (transfers || []).slice(0, 3);
  if (recent.length === 0) {
    const p = document.createElement("p");
    p.className = "text-secondary small mb-0";
    p.textContent = tr("noTransfersYet", "No stock transfers recorded yet.");
    tBox.appendChild(p);
    return;
  }

  for (const item of recent) {
    const line = document.createElement("div");
    line.className = "d-flex justify-content-between align-items-center small py-1 border-bottom";
    const left = document.createElement("span");
    left.textContent = `${item.fromBranchCode} → ${item.toBranchCode} · ${item.productName}`;
    const right = document.createElement("strong");
    right.className = "tabular-nums text-primary";
    right.textContent = `+${item.quantity}`;
    line.append(left, right);
    tBox.appendChild(line);
  }
}

function renderAlertsFeed(summary) {
  const list = document.getElementById("attention-list");
  list.replaceChildren();
  const entries = [];

  for (const item of summary.expired) {
    entries.push({
      chipClass: "alert-chip-expired",
      chipText: tr("chipExpired", "Expired"),
      text: `${item.ProductName} (${item.QuantityRemaining} remaining)`,
      href: "/stock.html?v=3#batches-section",
    });
  }
  for (const item of summary.near) {
    entries.push({
      chipClass: "alert-chip-near",
      chipText: `${item.DaysLeft}d`,
      text: `${item.ProductName} — expires in ${item.DaysLeft} day(s)`,
      href: "/stock.html?v=3#batches-section",
    });
  }
  for (const item of summary.low) {
    entries.push({
      chipClass: "alert-chip-low",
      chipText: tr("chipLowStock", "Low stock"),
      text: `${item.ProductName} — ${item.Available} available`,
      href: "/stock.html?v=3#receive-section",
    });
  }

  for (const e of entries.slice(0, 8)) {
    const li = document.createElement("li");
    li.className = "alert-feed-item";

    const left = document.createElement("div");
    left.className = "d-flex align-items-center gap-2";
    const chip = document.createElement("span");
    chip.className = "alert-chip " + e.chipClass;
    chip.textContent = e.chipText;
    const text = document.createElement("span");
    text.textContent = e.text;
    left.append(chip, text);

    const link = document.createElement("a");
    link.href = e.href;
    link.className = "small text-decoration-none fw-semibold text-nowrap";
    link.textContent = tr("inspectAction", "Inspect →");

    li.append(left, link);
    list.appendChild(li);
  }

  document.getElementById("no-alerts").hidden = entries.length !== 0;
}

function exportExecutiveCsv() {
  if (!lastExportSnapshot) return;
  const s = lastExportSnapshot;
  const lines = [
    ["Metric", "Value"],
    ["Generated At", new Date().toISOString()],
    ["Window Days", String(selectedWindowDays)],
    ["Today Sales", String(s.todayAmount)],
    ["Today Transactions", String(s.todayCount)],
    ["Period Revenue", String(s.periodRevenue)],
    ["Active Products", String(s.activeProducts)],
    ["Low Stock Alerts", String(s.lowCount)],
    ["Near Expiry Alerts", String(s.nearCount)],
    ["Expired Alerts", String(s.expiredCount)],
  ];
  if (s.financial) {
    lines.push(["MTD Sales Revenue", String(s.financial.SalesValue)]);
    lines.push(["MTD Sold Stock Cost", String(s.financial.SoldStockCost)]);
    lines.push(["MTD Estimated Expiry Loss", String(s.financial.EstimatedExpiryCost)]);
  }
  const csv = lines.map((r) => r.map((v) => `"${String(v).replaceAll('"', '""')}"`).join(",")).join("\r\n");
  const blob = new Blob([csv], { type: "text/csv;charset=utf-8" });
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = `executive-summary-${dashboardDate(0)}.csv`;
  a.click();
  URL.revokeObjectURL(url);
}

async function loadOverview(user) {
  lastOverviewUser = user;
  const warning = document.getElementById("dashboard-message");
  const isAdmin = user.role === "Administrator";
  applyOverviewHeaders(isAdmin);

  document.getElementById("financial").hidden = !isAdmin;
  for (const link of document.querySelectorAll(".admin-quick"))
    link.hidden = !isAdmin;

  try {
    const query = new URLSearchParams({
      from: dashboardDate(-(selectedWindowDays * 2 - 1)),
      to: dashboardDate(0),
    });

    const requests = [
      dashboardRequest("overview/dashboard"),
      dashboardRequest("overview/sales-report?" + query),
      dashboardRequest("overview/inventory-report"),
      dashboardRequest("branches").catch(() => []),
      dashboardRequest("transfers").catch(() => []),
    ];
    if (isAdmin) requests.push(dashboardRequest("overview/financial"));

    const results = await Promise.all(requests);
    const summary = results[0];
    const report = results[1];
    const inventory = results[2];
    const branches = results[3];
    const transfers = results[4];
    const financialRows = isAdmin ? results[5] : null;

    const totalAlerts = summary.low.length + summary.near.length + summary.expired.length;
    if (typeof window.setNavigationAlertCount === "function") {
      window.setNavigationAlertCount(totalAlerts);
    }

    const today = summary.today[0] || {};
    const todayAmount = Number(today.TotalAmount || 0);
    const todayCount = Number(today.SalesCount || 0);
    document.getElementById("today-sales").textContent = dashboardMoney(todayAmount);
    document.getElementById("today-count").textContent = `${todayCount} ${tr("transactionsLabel", "transaction(s)")}`;
    document.getElementById("today-avg").textContent =
      todayCount > 0 ? `${tr("avgTicket", "Avg")}: ${dashboardCompact(todayAmount / todayCount)}` : "";

    document.getElementById("low-count").textContent = summary.low.length;
    document.getElementById("expiry-count").textContent = summary.near.length + summary.expired.length;
    document.getElementById("expiry-breakdown").textContent =
      `${summary.near.length} ${tr("nearShort", "near expiry")} · ${summary.expired.length} ${tr("expiredShort", "expired")}`;

    // Period calculation + comparison vs previous equivalent window
    const totals = {};
    for (const day of report.days) {
      totals[String(day.SaleDay).slice(0, 10)] = Number(day.TotalAmount);
    }
    let currentPeriod = 0;
    let previousPeriod = 0;
    const days = [];
    for (let offset = -(selectedWindowDays * 2 - 1); offset <= 0; offset++) {
      const date = dashboardDate(offset);
      const amount = totals[date] || 0;
      if (offset <= -selectedWindowDays) previousPeriod += amount;
      else {
        currentPeriod += amount;
        days.push({ date, amount });
      }
    }

    document.getElementById("period-sales-label").textContent =
      selectedWindowDays === 7 ? tr("last7Days", "Last 7 days") : `${tr("lastLabel", "Last")} ${selectedWindowDays}D`;
    document.getElementById("week-sales").textContent = dashboardMoney(currentPeriod);

    const trendEl = document.getElementById("week-trend");
    if (previousPeriod > 0) {
      const pct = ((currentPeriod - previousPeriod) / previousPeriod) * 100;
      trendEl.textContent = `${pct >= 0 ? "▲ +" : "▼ "}${pct.toFixed(1)}% vs prev ${selectedWindowDays}d`;
      trendEl.className = "trend-pill " + (pct >= 0 ? "trend-up" : "trend-down");
    } else {
      trendEl.textContent = tr("noPreviousPeriod", "Baseline period");
      trendEl.className = "trend-pill trend-neutral";
    }

    renderSvgRevenueChart(days);
    renderInventoryDonut(inventory);
    renderTopProducts(report.products);
    renderBranchNetwork(branches, transfers);
    renderAlertsFeed(summary);

    let finSnapshot = null;
    if (isAdmin) {
      const rows = financialRows;
      if (!rows || !rows.length)
        throw new Error("Financial information is unavailable.");
      const item = rows[0];
      finSnapshot = item;
      const missing = Number(item.MissingCostItems) > 0;
      const salesVal = Number(item.SalesValue || 0);
      const soldCost = Number(item.SoldStockCost || 0);
      const expiredCost = Number(item.EstimatedExpiryCost || 0);
      const netEst = salesVal - soldCost - expiredCost;

      document.getElementById("financial-period").textContent =
        "Month to date · " +
        String(item.PeriodStart).slice(0, 10) +
        " to " +
        String(item.AsOfDate).slice(0, 10);
      document.getElementById("financial-revenue").textContent = dashboardMoney(salesVal);
      document.getElementById("financial-cost").textContent = missing ? "Incomplete" : dashboardMoney(soldCost);
      document.getElementById("financial-expired").textContent = dashboardMoney(expiredCost);

      const resultEl = document.getElementById("financial-result");
      resultEl.textContent = missing ? "Unavailable" : dashboardMoney(netEst);
      resultEl.className = missing ? "" : netEst < 0 ? "financial-negative" : "financial-positive";
      document.getElementById("financial-status").textContent = missing
        ? ""
        : netEst < 0
          ? tr("estLoss", "Estimated loss")
          : netEst > 0
            ? tr("estGain", "Estimated gain")
            : tr("breakEven", "Break-even estimate");
      document.getElementById("financial-missing").hidden = !missing;

      // Gross margin badge & segmented stacked bar
      const marginPill = document.getElementById("financial-margin-pill");
      const stackedBar = document.getElementById("financial-stacked-bar");
      const legendEl = document.getElementById("financial-breakdown-legend");
      stackedBar.replaceChildren();

      if (!missing && salesVal > 0) {
        const marginPct = ((salesVal - soldCost) / salesVal) * 100;
        marginPill.textContent = `${tr("grossMargin", "Gross margin")}: ${marginPct.toFixed(1)}%`;
        marginPill.className = "trend-pill " + (marginPct >= 0 ? "trend-up" : "trend-down");
        marginPill.hidden = false;

        const denom = Math.max(salesVal, soldCost + expiredCost);
        const costPct = Math.max(0, (soldCost / denom) * 100);
        const expPct = Math.max(0, (expiredCost / denom) * 100);
        const netPct = Math.max(0, (Math.abs(netEst) / denom) * 100);

        const segs = [
          { cls: "stacked-seg-cost", w: costPct },
          { cls: "stacked-seg-expiry", w: expPct },
          { cls: netEst >= 0 ? "stacked-seg-profit" : "stacked-seg-loss", w: netPct },
        ];
        for (const s of segs) {
          if (s.w <= 0) continue;
          const d = document.createElement("div");
          d.className = s.cls;
          d.style.width = s.w.toFixed(1) + "%";
          stackedBar.appendChild(d);
        }
        legendEl.textContent = `COGS ${costPct.toFixed(0)}% · Expiry ${expPct.toFixed(1)}% · Net ${(netEst / salesVal * 100).toFixed(1)}%`;
      } else {
        marginPill.hidden = true;
        legendEl.textContent = "";
      }
    }

    lastExportSnapshot = {
      todayAmount,
      todayCount,
      periodRevenue: currentPeriod,
      activeProducts: inventory.length,
      lowCount: summary.low.length,
      nearCount: summary.near.length,
      expiredCount: summary.expired.length,
      financial: finSnapshot,
    };

    document.getElementById("last-updated").textContent =
      `${tr("updatedAt", "Updated")} ${new Date().toLocaleTimeString()}`;
    warning.hidden = true;
  } catch (error) {
    warning.textContent = error.message;
    warning.hidden = false;
  }
}

document.querySelectorAll(".period-btn").forEach((btn) => {
  btn.addEventListener("click", function () {
    document.querySelectorAll(".period-btn").forEach((b) => b.classList.remove("active"));
    btn.classList.add("active");
    selectedWindowDays = Number(btn.getAttribute("data-days")) || 7;
    if (lastOverviewUser) loadOverview(lastOverviewUser);
  });
});

const exportBtn = document.getElementById("export-exec-csv");
if (exportBtn) exportBtn.addEventListener("click", exportExecutiveCsv);

window.addEventListener("ism:lang-changed", function () {
  if (lastOverviewUser) loadOverview(lastOverviewUser);
});
