// Load a quick summary after login. The API enforces role permissions.
async function loadOverview(user) {
  const warning = document.getElementById("dashboard-message");
  document.getElementById("dashboard-title").textContent =
    user.role === "Administrator" ? "Business overview" : "Sales overview";
  try {
    const response = await fetch("/api/overview/dashboard");
    if (!response.ok) throw new Error("Unable to load dashboard.");
    const data = await response.json();
    const today = data.today[0] || {};
    document.getElementById("today-sales").textContent = Number(
      today.TotalAmount || 0,
    ).toLocaleString(undefined, {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    });
    document.getElementById("today-count").textContent = today.SalesCount || 0;
    document.getElementById("low-count").textContent = data.low.length;
    document.getElementById("expiry-count").textContent =
      data.near.length + data.expired.length;
    document.getElementById("alert-badge").textContent =
      data.low.length + data.near.length + data.expired.length;
    const reportResponse = await fetch("/api/overview/sales-report");
    if (!reportResponse.ok) throw new Error("Unable to load sales activity.");
    const report = await reportResponse.json();
    const chart = document.getElementById("sales-chart");
    chart.replaceChildren();
    const days = report.days.slice(0, 7).reverse();
    if (days.length === 0) chart.textContent = "No sales recorded yet.";
    const max = Math.max(1, ...days.map((day) => Number(day.TotalAmount)));
    for (const day of days) {
      const row = document.createElement("div");
      row.className = "mb-2";
      const label = document.createElement("div");
      label.textContent =
        String(day.SaleDay).slice(0, 10) +
        ": " +
        Number(day.TotalAmount).toFixed(2);
      const bar = document.createElement("div");
      bar.className = "bg-primary rounded";
      bar.style.height = "12px";
      bar.style.width =
        Math.max(2, (Number(day.TotalAmount) / max) * 100) + "%";
      row.appendChild(label);
      row.appendChild(bar);
      chart.appendChild(row);
    }
    warning.hidden = true;
    const financial = document.getElementById("financial");
    financial.hidden = user.role !== "Administrator";
    if (user.role === "Administrator") {
      const result = await fetch("/api/overview/financial");
      if (!result.ok) throw new Error("Unable to load the financial estimate.");
      const rows = await result.json();
      const item = rows[0];
      if (item.MissingCostItems > 0)
        document.getElementById("financial-details").textContent =
          "Estimate unavailable: some sale costs are missing.";
      else {
        const estimate =
          Number(item.SalesValue) -
          Number(item.SoldStockCost) -
          Number(item.EstimatedExpiryCost);
        document.getElementById("financial-details").textContent =
          "Revenue: " +
          item.SalesValue +
          " | Cost of sold stock: " +
          item.SoldStockCost +
          " | Expired stock cost: " +
          item.EstimatedExpiryCost +
          " | Estimated result: " +
          estimate.toFixed(2);
      }
    }
  } catch (error) {
    warning.textContent = error.message;
    warning.hidden = false;
  }
}
