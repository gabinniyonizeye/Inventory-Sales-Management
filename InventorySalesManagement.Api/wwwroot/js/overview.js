// The dashboard displays summaries from the API; the database remains the source of truth.
function dashboardMoney(value) {
  return Number(value || 0).toLocaleString(undefined, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  });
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
  const response = await fetch("/api/overview/" + path);
  if (!response.ok)
    throw new Error("Unable to load the dashboard. Please try again.");
  return response.json();
}
let lastOverviewUser = null;
function applyOverviewHeaders(isAdmin) {
  const tr = typeof window.t === "function" ? window.t : (_, fb) => fb;
  document.getElementById("dashboard-title").textContent = isAdmin
    ? tr("businessOverview", "Business overview")
    : tr("salesWorkspace", "Sales workspace");
  document.getElementById("dashboard-subtitle").textContent = isAdmin
    ? tr("businessSubtitle", "See sales and stock that need your attention.")
    : tr("salesSubtitle", "Record a sale and check your stock.");
}
window.addEventListener("ism:lang-changed", function () {
  if (lastOverviewUser) applyOverviewHeaders(lastOverviewUser.role === "Administrator");
});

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
      from: dashboardDate(-13),
      to: dashboardDate(0),
    });
    const requests = [
      dashboardRequest("dashboard"),
      dashboardRequest("sales-report?" + query),
      dashboardRequest("inventory-report"),
    ];
    if (isAdmin) requests.push(dashboardRequest("financial"));

    const results = await Promise.all(requests);
    const summary = results[0];
    const report = results[1];
    const inventory = results[2];
    const financialRows = isAdmin ? results[3] : null;

    if (typeof window.setNavigationAlertCount === "function") {
      window.setNavigationAlertCount(
        summary.low.length + summary.near.length + summary.expired.length,
      );
    }
    const today = summary.today[0] || {};
    document.getElementById("today-sales").textContent = dashboardMoney(
      today.TotalAmount,
    );
    document.getElementById("today-count").textContent =
      (today.SalesCount || 0) + " transaction(s)";
    document.getElementById("low-count").textContent = summary.low.length;
    document.getElementById("expiry-count").textContent =
      summary.near.length + summary.expired.length;
    document.getElementById("inventory-count").textContent =
      inventory.length + " active product(s)";

    // Include days with zero sales so the chart and weekly comparison are accurate.
    const totals = {};
    for (const day of report.days)
      totals[String(day.SaleDay).slice(0, 10)] = Number(day.TotalAmount);
    let currentWeek = 0,
      previousWeek = 0;
    const days = [];
    for (let offset = -13; offset <= 0; offset++) {
      const date = dashboardDate(offset),
        amount = totals[date] || 0;
      if (offset < -6) previousWeek += amount;
      else {
        currentWeek += amount;
        days.push({ date, amount });
      }
    }
    document.getElementById("week-sales").textContent =
      dashboardMoney(currentWeek);
    document.getElementById("week-trend").textContent =
      previousWeek > 0
        ? (((currentWeek - previousWeek) / previousWeek) * 100).toFixed(1) +
          "% vs previous 7 days"
        : "No previous sales to compare";
    const chart = document.getElementById("sales-chart");
    chart.replaceChildren();
    const max = Math.max(0, ...days.map((day) => day.amount));
    if (max === 0)
      chart.textContent = "No sales recorded in the last seven days.";
    else {
      const columns = document.createElement("div");
      columns.className = "chart";
      for (const day of days) {
        const col = document.createElement("div");
        col.className = "chart-col";
        col.title = day.date + ": " + dashboardMoney(day.amount);
        const value = document.createElement("small");
        value.className = "chart-label";
        value.textContent = dashboardMoney(day.amount);
        const bar = document.createElement("div");
        bar.className = "chart-bar";
        bar.style.height = Math.max(1, (day.amount / max) * 100) + "%";
        const label = document.createElement("span");
        label.className = "chart-label";
        label.textContent = new Date(day.date + "T12:00:00").toLocaleDateString(
          undefined,
          { weekday: "short" },
        );
        col.append(value, bar, label);
        columns.appendChild(col);
      }
      chart.appendChild(columns);
    }
    const attention = [];
    for (const item of summary.low)
      attention.push(
        item.ProductName + " — " + item.Available + " available (low stock)",
      );
    for (const item of summary.near)
      attention.push(
        item.ProductName + " — expires in " + item.DaysLeft + " day(s)",
      );
    for (const item of summary.expired)
      attention.push(item.ProductName + " — expired");
    const list = document.getElementById("attention-list");
    list.replaceChildren();
    for (const text of attention.slice(0, 8)) {
      const li = document.createElement("li");
      li.className = "list-group-item px-0";
      li.textContent = text;
      list.appendChild(li);
    }
    document.getElementById("no-alerts").hidden = attention.length !== 0;

    if (isAdmin) {
      const rows = financialRows;
      if (!rows || !rows.length)
        throw new Error("Financial information is unavailable.");
      const item = rows[0],
        missing = Number(item.MissingCostItems) > 0;
      document.getElementById("financial-period").textContent =
        "Month to date · " +
        String(item.PeriodStart).slice(0, 10) +
        " to " +
        String(item.AsOfDate).slice(0, 10);
      document.getElementById("financial-revenue").textContent = dashboardMoney(
        item.SalesValue,
      );
      document.getElementById("financial-cost").textContent = missing
        ? "Incomplete"
        : dashboardMoney(item.SoldStockCost);
      document.getElementById("financial-expired").textContent = dashboardMoney(
        item.EstimatedExpiryCost,
      );
      const result =
        Number(item.SalesValue) -
        Number(item.SoldStockCost) -
        Number(item.EstimatedExpiryCost);
      const resultElement = document.getElementById("financial-result");
      resultElement.textContent = missing
        ? "Unavailable"
        : dashboardMoney(result);
      resultElement.className = missing
        ? ""
        : result < 0
          ? "financial-negative"
          : "financial-positive";
      document.getElementById("financial-status").textContent = missing
        ? ""
        : result < 0
          ? "Estimated loss"
          : result > 0
            ? "Estimated gain"
            : "Break-even estimate";
      document.getElementById("financial-missing").hidden = !missing;
    }
    warning.hidden = true;
  } catch (error) {
    warning.textContent = error.message;
    warning.hidden = false;
  }
}
