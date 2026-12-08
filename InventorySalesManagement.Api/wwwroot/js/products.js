// Product and category screens call the API; the server checks permissions.
let currentUser;
let productList = [];
let categoryList = [];
const message = document.getElementById('message');
const productForm = document.getElementById('product-form');
const categoryForm = document.getElementById('category-form');

function notice(text, error) {
  message.textContent = text;
  message.className = error ? 'alert alert-danger' : 'alert alert-success';
  message.hidden = false;
}

async function request(path, options) {
  const response = await fetch('/api/' + path, options);
  if (response.status === 401) { location.href = '/'; throw new Error('Please sign in.'); }
  const text = await response.text();
  if (!response.ok) {
    let error = text || 'The request failed.';
    try { const result = JSON.parse(text); error = result.message || result.title || error; } catch (_) { }
    throw new Error(error);
  }
  if (!text) return null;
  try { return JSON.parse(text); } catch (_) { return text; }
}

function cell(row, text) { const td = document.createElement('td'); td.textContent = text; row.appendChild(td); }
function editButton(row, action, deleteAction) {
  const td = document.createElement('td'); const button = document.createElement('button');
  button.type = 'button'; button.className = 'btn btn-sm btn-outline-primary'; button.textContent = 'Edit';
  button.addEventListener('click', action); td.appendChild(button);
  const deleteButton = document.createElement('button');
  deleteButton.type = 'button'; deleteButton.className = 'btn btn-sm btn-outline-danger ms-2'; deleteButton.textContent = 'Delete';
  deleteButton.addEventListener('click', deleteAction); td.appendChild(deleteButton); row.appendChild(td);
}
async function removeRecord(path, id, name) {
  let warning = 'Permanently delete "' + name + '"? This cannot be undone.';
  if (path === 'products') {
    warning = 'Permanently delete product "' + name + '"?\n\n' +
      'Its stock batches and sale lines will be deleted. Sales containing other products will have their totals recalculated, and historical reports will change. ' +
      'Sales and receipts left empty will also be deleted. This cannot be undone.';
  }
  if (!confirm(warning)) return;
  try { await request(path + '/' + id, { method: 'DELETE' }); if (path === 'products') resetProduct(); await load(); notice('Deleted successfully.', false); }
  catch (error) { notice(error.message, true); }
}
function resetProduct() { productForm.reset(); productForm.elements.id.value = ''; productForm.elements.isActive.checked = true; document.getElementById('product-title').textContent = 'Add product'; }
function resetCategory() { categoryForm.reset(); categoryForm.elements.id.value = ''; categoryForm.elements.isActive.checked = true; }

function renderProducts() {
  const body = document.getElementById('products'); body.replaceChildren();
  const search = document.getElementById('search').value.toLowerCase();
  for (const product of productList) {
    if (!product.productName.toLowerCase().includes(search)) continue;
    const row = document.createElement('tr');
    cell(row, product.productName); cell(row, product.categoryName); cell(row, Number(product.sellingPrice).toFixed(2));
    let stock = product.availableQuantity + ' ' + product.unit;
    if (product.availableQuantity <= product.reorderLevel) stock += ' (Low stock)';
    cell(row, stock); cell(row, product.isActive ? 'Active' : 'Inactive');
    if (currentUser.role === 'Administrator') editButton(row, function () {
      productForm.elements.id.value = product.productId; productForm.elements.productName.value = product.productName;
      productForm.elements.categoryId.value = product.categoryId; productForm.elements.sellingPrice.value = product.sellingPrice;
      productForm.elements.unit.value = product.unit; productForm.elements.reorderLevel.value = product.reorderLevel;
      productForm.elements.isActive.checked = product.isActive; document.getElementById('product-title').textContent = 'Edit product';
      productForm.scrollIntoView();
    }, function () { removeRecord('products', product.productId, product.productName); }); else cell(row, '');
    body.appendChild(row);
  }
}
function renderCategories() {
  const body = document.getElementById('categories'); body.replaceChildren();
  const select = productForm.elements.categoryId; select.replaceChildren();
  for (const category of categoryList) {
    const row = document.createElement('tr'); cell(row, category.categoryName); cell(row, category.description || ''); cell(row, category.isActive ? 'Active' : 'Inactive');
    if (currentUser.role === 'Administrator') editButton(row, function () {
      categoryForm.elements.id.value = category.categoryId; categoryForm.elements.categoryName.value = category.categoryName;
      categoryForm.elements.description.value = category.description || ''; categoryForm.elements.isActive.checked = category.isActive;
      categoryForm.scrollIntoView();
    }, function () { removeRecord('categories', category.categoryId, category.categoryName); }); else cell(row, '');
    body.appendChild(row);
    if (category.isActive) { const option = document.createElement('option'); option.value = category.categoryId; option.textContent = category.categoryName; select.appendChild(option); }
  }
}
async function load() {
  const branchId = typeof window.getSelectedBranchId === 'function' ? window.getSelectedBranchId() : null;
  const prodPath = branchId ? 'products?branchId=' + encodeURIComponent(branchId) : 'products';
  productList = await request(prodPath);
  categoryList = await request('categories');
  renderCategories();
  renderProducts();
}
window.addEventListener('ism:branch-changed', function () {
  if (currentUser) load().catch(function (err) { notice(err.message, true); });
});
async function save(path, id, data) {
  await request(path + (id ? '/' + id : ''), { method: id ? 'PUT' : 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(data) });
  await load(); notice('Saved successfully.', false);
}
productForm.addEventListener('submit', async function (event) {
  event.preventDefault(); const id = productForm.elements.id.value;
  const data = { productId: Number(id), productName: productForm.elements.productName.value, categoryId: Number(productForm.elements.categoryId.value), sellingPrice: Number(productForm.elements.sellingPrice.value), unit: productForm.elements.unit.value, reorderLevel: Number(productForm.elements.reorderLevel.value), isActive: productForm.elements.isActive.checked };
  try { await save('products', id, data); resetProduct(); } catch (error) { notice(error.message, true); }
});
categoryForm.addEventListener('submit', async function (event) {
  event.preventDefault(); const id = categoryForm.elements.id.value;
  const data = { categoryId: Number(id), categoryName: categoryForm.elements.categoryName.value, description: categoryForm.elements.description.value || null, isActive: categoryForm.elements.isActive.checked };
  try { await save('categories', id, data); resetCategory(); } catch (error) { notice(error.message, true); }
});
document.getElementById('search').addEventListener('input', renderProducts);
document.getElementById('product-reset').addEventListener('click', resetProduct);
document.getElementById('category-reset').addEventListener('click', resetCategory);
async function start() {
  try {
    currentUser = await request('auth/me');
    if (currentUser.role === 'Administrator') { document.getElementById('product-editor').hidden = false; categoryForm.hidden = false; }
    await load();
  } catch (error) { notice(error.message, true); }
}
start();
