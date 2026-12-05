// Sale details screen: one sale, its lines, and the stock batches deducted for each line.

const messageBox = document.getElementById('message');

async function loadSale() {
  const id = Number(new URLSearchParams(window.location.search).get('id'));
  if (!Number.isInteger(id) || id < 1) {
    showMessage(messageBox, 'No sale was chosen. Open a sale from the sales history.', true);
    return;
  }

  let sale;
  try {
    const response = await fetch('/api/sales/' + id);
    if (response.status === 401) { goToSignIn(); return; }
    if (response.status === 404) {
      showMessage(messageBox, 'Sale #' + id + ' was not found.', true);
      return;
    }
    if (!response.ok) {
      showMessage(messageBox, await readMessage(response, 'Could not load the sale.'), true);
      return;
    }
    sale = await response.json();
  } catch (error) {
    showMessage(messageBox, 'Could not connect to the application. Please try again.', true);
    return;
  }

  document.getElementById('title').textContent = 'Sale #' + sale.saleId;
  document.getElementById('sale-date').textContent = formatDateTime(sale.saleDate);
  document.getElementById('sale-by').textContent = sale.soldBy;
  document.getElementById('sale-total').textContent = money(sale.totalAmount);

  const body = document.getElementById('items-body');
  body.innerHTML = '';
  sale.items.forEach(function (item) {
    const row = document.createElement('tr');
    row.appendChild(makeCell(item.productName));
    row.appendChild(makeCell(item.quantity, 'text-end'));
    row.appendChild(makeCell(money(item.unitPrice), 'text-end'));
    row.appendChild(makeCell(money(item.lineTotal), 'text-end'));

    // One short line per batch, for example: Batch #3: 4 units (expires 2026-12-05)
    const batchCell = document.createElement('td');
    item.batches.forEach(function (batch) {
      const line = document.createElement('div');
      line.textContent = 'Batch #' + batch.stockBatchId + ': ' + batch.quantityUsed +
        (batch.quantityUsed === 1 ? ' unit' : ' units') +
        (batch.expiryDate ? ' (expires ' + batch.expiryDate + ')' : ' (no expiry date)');
      batchCell.appendChild(line);
    });
    row.appendChild(batchCell);

    body.appendChild(row);
  });

  document.getElementById('sale').hidden = false;
}

async function start() {
  const user = await requireLogin();
  if (!user) return;
  await loadSale();
}
start();
