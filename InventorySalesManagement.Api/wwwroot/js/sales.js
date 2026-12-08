// New sale screen: choose products and quantities, see totals, then save the sale.
// Prices and stock shown here only help the user. The server checks everything again.

const messageBox = document.getElementById('message');
const confirmation = document.getElementById('confirmation');
const productSelect = document.getElementById('product');
const productInfo = document.getElementById('product-info');
const quantityInput = document.getElementById('quantity');
const cartBody = document.getElementById('cart-body');
const grandTotal = document.getElementById('grand-total');
const confirmButton = document.getElementById('confirm');

let products = [];   // products that can be sold: { productId, productName, unit, sellingPrice, availableQuantity }
let cart = [];       // lines of the current sale: { productId, quantity }

function findProduct(productId) {
  return products.find(function (p) { return p.productId === productId; });
}

// Fill the product list from the API (scoped to active branch if selected in header).
async function loadProducts() {
  const branchId = typeof window.getSelectedBranchId === 'function' ? window.getSelectedBranchId() : null;
  const url = branchId ? '/api/sales/products?branchId=' + encodeURIComponent(branchId) : '/api/sales/products';
  const response = await fetch(url);
  if (response.status === 401) { goToSignIn(); return; }
  if (!response.ok) {
    showMessage(messageBox, 'Could not load the products. Please try again.', true);
    return;
  }
  products = await response.json();

  productSelect.innerHTML = '';
  const placeholder = document.createElement('option');
  placeholder.value = '';
  placeholder.textContent = products.length === 0 ? 'No product is available for sale' : 'Choose a product';
  productSelect.appendChild(placeholder);
  products.forEach(function (p) {
    const option = document.createElement('option');
    option.value = p.productId;
    option.textContent = p.productName + ' (' + p.unit + ')';
    productSelect.appendChild(option);
  });
  showProductInfo();

  // Remove cart lines whose product is no longer for sale (for example after the stock ran out).
  cart = cart.filter(function (line) { return findProduct(line.productId); });
  renderCart();
}

function showProductInfo() {
  const product = findProduct(Number(productSelect.value));
  if (!product) {
    productInfo.textContent = 'Choose a product to see its price and available stock.';
    return;
  }
  productInfo.textContent = 'Price: ' + money(product.sellingPrice) + ' per ' + product.unit +
    '  |  Available: ' + product.availableQuantity;
}

// Draw the lines of the sale and the total.
function renderCart() {
  cartBody.innerHTML = '';
  let total = 0;

  if (cart.length === 0) {
    const row = document.createElement('tr');
    const cell = makeCell('No product added yet.', 'text-secondary');
    cell.colSpan = 5;
    row.appendChild(cell);
    cartBody.appendChild(row);
  }

  cart.forEach(function (line) {
    const product = findProduct(line.productId);
    const lineTotal = product.sellingPrice * line.quantity;
    total += lineTotal;

    const row = document.createElement('tr');
    row.appendChild(makeCell(product.productName + ' (' + product.unit + ')'));
    row.appendChild(makeCell(money(product.sellingPrice), 'text-end'));

    const quantityCell = document.createElement('td');
    const input = document.createElement('input');
    input.type = 'number';
    input.min = '1';
    input.step = '1';
    input.className = 'form-control form-control-sm';
    input.value = line.quantity;
    input.addEventListener('change', function () { changeQuantity(line.productId, input.value); });
    quantityCell.appendChild(input);
    row.appendChild(quantityCell);

    row.appendChild(makeCell(money(lineTotal), 'text-end'));

    const removeCell = document.createElement('td');
    removeCell.className = 'text-end';
    const remove = document.createElement('button');
    remove.type = 'button';
    remove.className = 'btn btn-outline-danger btn-sm';
    remove.textContent = 'Remove';
    remove.addEventListener('click', function () { removeLine(line.productId); });
    removeCell.appendChild(remove);
    row.appendChild(removeCell);

    cartBody.appendChild(row);
  });

  grandTotal.textContent = money(total);
  confirmButton.disabled = cart.length === 0;
}

// Add the chosen product; adding the same product again increases its quantity.
function addToSale() {
  hideMessage(messageBox);
  const product = findProduct(Number(productSelect.value));
  if (!product) {
    showMessage(messageBox, 'Choose a product first.', true);
    return;
  }
  const quantity = Number(quantityInput.value);
  if (!Number.isInteger(quantity) || quantity < 1) {
    showMessage(messageBox, 'The quantity must be a whole number of at least 1.', true);
    return;
  }

  const existing = cart.find(function (line) { return line.productId === product.productId; });
  const newQuantity = (existing ? existing.quantity : 0) + quantity;
  if (newQuantity > product.availableQuantity) {
    showMessage(messageBox, 'Only ' + product.availableQuantity + ' ' + product.unit + ' of ' +
      product.productName + ' is available.', true);
    return;
  }

  if (existing) existing.quantity = newQuantity;
  else cart.push({ productId: product.productId, quantity: quantity });

  confirmation.hidden = true;
  quantityInput.value = 1;
  renderCart();
}

function changeQuantity(productId, value) {
  hideMessage(messageBox);
  const product = findProduct(productId);
  const line = cart.find(function (l) { return l.productId === productId; });
  const quantity = Number(value);

  if (!Number.isInteger(quantity) || quantity < 1) {
    showMessage(messageBox, 'The quantity must be a whole number of at least 1.', true);
  } else if (quantity > product.availableQuantity) {
    line.quantity = product.availableQuantity;
    showMessage(messageBox, 'Only ' + product.availableQuantity + ' ' + product.unit + ' of ' +
      product.productName + ' is available.', true);
  } else {
    line.quantity = quantity;
  }
  renderCart();
}

function removeLine(productId) {
  cart = cart.filter(function (line) { return line.productId !== productId; });
  renderCart();
}

function clearSale() {
  cart = [];
  hideMessage(messageBox);
  renderCart();
}

// Send the sale to the API. The database saves all lines and batch deductions together or nothing.
async function recordSale() {
  hideMessage(messageBox);
  if (cart.length === 0) {
    showMessage(messageBox, 'Add at least one product to the sale.', true);
    return;
  }
  if (!window.confirm('Record this sale? Total: ' + grandTotal.textContent)) return;

  confirmButton.disabled = true;   // prevents a double click from saving the sale twice
  try {
    const branchId = typeof window.getSelectedBranchId === 'function' ? window.getSelectedBranchId() : null;
    const payload = {
      items: cart.map(function (line) { return { productId: line.productId, quantity: line.quantity }; })
    };
    if (branchId) payload.branchId = branchId;

    const response = await fetch('/api/sales', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });

    if (response.status === 401) { goToSignIn(); return; }
    if (!response.ok) {
      showMessage(messageBox, await readMessage(response, 'The sale could not be saved.'), true);
      await loadProducts();   // stock may have changed; show the current numbers
      return;
    }

    const result = await response.json();
    document.getElementById('confirmation-id').textContent = '#' + result.saleId;
    document.getElementById('confirmation-total').textContent = grandTotal.textContent;
    document.getElementById('confirmation-link').href = '/sale-details.html?id=' + result.saleId;
    confirmation.hidden = false;

    cart = [];
    await loadProducts();     // the available stock went down
  } catch (error) {
    showMessage(messageBox, 'Could not connect to the application. Please try again.', true);
  } finally {
    confirmButton.disabled = cart.length === 0;
  }
}

productSelect.addEventListener('change', showProductInfo);
document.getElementById('add').addEventListener('click', addToSale);
document.getElementById('clear').addEventListener('click', clearSale);
confirmButton.addEventListener('click', recordSale);

window.addEventListener('ism:branch-changed', function () {
  cart = [];
  loadProducts();
});

async function start() {
  const user = await requireLogin();
  if (!user) return;
  await loadProducts();
}
start();
