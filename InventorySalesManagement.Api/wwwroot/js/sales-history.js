// Sales history screen: lists past sales, newest first, with an optional date filter.

const messageBox = document.getElementById('message');
const salesBody = document.getElementById('sales-body');
const listTotal = document.getElementById('list-total');
const fromInput = document.getElementById('from');
const toInput = document.getElementById('to');

async function loadSales() {
  hideMessage(messageBox);

  // Only send the dates the user filled in.
  const parameters = new URLSearchParams();
  if (fromInput.value) parameters.set('from', fromInput.value);
  if (toInput.value) parameters.set('to', toInput.value);
  const query = parameters.toString() ? '?' + parameters.toString() : '';

  let sales;
  try {
    const response = await fetch('/api/sales' + query);
    if (response.status === 401) { goToSignIn(); return; }
    if (!response.ok) {
      showMessage(messageBox, await readMessage(response, 'Could not load the sales.'), true);
      return;
    }
    sales = await response.json();
  } catch (error) {
    showMessage(messageBox, 'Could not connect to the application. Please try again.', true);
    return;
  }

  salesBody.innerHTML = '';
  let total = 0;

  if (sales.length === 0) {
    const row = document.createElement('tr');
    const cell = makeCell('No sales found.', 'text-secondary');
    cell.colSpan = 6;
    row.appendChild(cell);
    salesBody.appendChild(row);
  }

  sales.forEach(function (sale) {
    total += sale.totalAmount;
    const row = document.createElement('tr');
    row.appendChild(makeCell('#' + sale.saleId));
    row.appendChild(makeCell(formatDateTime(sale.saleDate)));
    row.appendChild(makeCell(sale.soldBy));
    row.appendChild(makeCell(sale.itemCount, 'text-end'));
    row.appendChild(makeCell(money(sale.totalAmount), 'text-end'));

    const linkCell = document.createElement('td');
    linkCell.className = 'text-end';
    const link = document.createElement('a');
    link.className = 'btn btn-outline-primary btn-sm';
    link.href = '/sale-details.html?id=' + sale.saleId;
    link.textContent = 'Details';
    linkCell.appendChild(link);
    row.appendChild(linkCell);

    salesBody.appendChild(row);
  });

  listTotal.textContent = money(total);
}

document.getElementById('filter-form').addEventListener('submit', function (event) {
  event.preventDefault();
  loadSales();
});

document.getElementById('clear-filter').addEventListener('click', function () {
  fromInput.value = '';
  toInput.value = '';
  loadSales();
});

async function start() {
  const user = await requireLogin();
  if (!user) return;
  await loadSales();
}
start();
