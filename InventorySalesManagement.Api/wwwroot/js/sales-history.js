// Sales history screen: lists past sales, newest first, with an optional date filter.

const messageBox = document.getElementById('message');
const salesBody = document.getElementById('sales-body');
const listTotal = document.getElementById('list-total');
const fromInput = document.getElementById('from');
const toInput = document.getElementById('to');
let currentUser;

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
    if (!sale.isCancelled) total += sale.totalAmount;
    const row = document.createElement('tr');
    row.appendChild(makeCell('#' + sale.saleId + (sale.isCancelled ? ' (Cancelled)' : '')));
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
    if (sale.isCancelled) {
      const info = document.createElement('small');
      info.className = 'd-block text-secondary mt-1';
      info.textContent = 'Cancelled by ' + (sale.cancelledByName || 'administrator') + ' on ' + formatDateTime(sale.cancelledAt) + ': ' + (sale.cancellationReason || 'No reason provided');
      linkCell.appendChild(info);
    } else if (currentUser.role === 'Administrator') {
      const cancel = document.createElement('button');
      cancel.type = 'button';
      cancel.className = 'btn btn-outline-danger btn-sm ms-2';
      cancel.textContent = 'Cancel sale';
      cancel.addEventListener('click', async function () {
        const reason = window.prompt('Why are you cancelling sale #' + sale.saleId + '? (Required, up to 250 characters)');
        if (reason === null) return;
        if (!reason.trim() || reason.trim().length > 250) { showMessage(messageBox, 'Enter a reason between 1 and 250 characters.', true); return; }
        if (!window.confirm('Cancel sale #' + sale.saleId + '? Allocated stock will be restored and the sale excluded from reports.')) return;
        cancel.disabled = true;
        try {
          const response = await fetch('/api/sales/' + sale.saleId + '/cancel', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ reason: reason.trim() }) });
          if (response.status === 401) { goToSignIn(); return; }
          if (!response.ok) { showMessage(messageBox, await readMessage(response, 'Could not cancel the sale.'), true); cancel.disabled = false; return; }
          await loadSales();
          showMessage(messageBox, 'Sale cancelled and stock restored.', false);
        } catch (error) { cancel.disabled = false; showMessage(messageBox, 'Could not connect to the application.', true); }
      });
      linkCell.appendChild(cancel);
    }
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
  currentUser = await requireLogin();
  if (!currentUser) return;
  await loadSales();
}
start();
