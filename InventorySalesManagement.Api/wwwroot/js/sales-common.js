// Small helpers shared by the sales pages. The browser only calls the Web API.

// Go back to the sign-in page when there is no valid login.
function goToSignIn() {
  window.location.href = '/';
}

// Returns the signed-in user, or sends the visitor to the sign-in page.
async function requireLogin() {
  try {
    const response = await fetch('/api/auth/me');
    if (response.ok) return await response.json();
  } catch (error) {
    // The application is not reachable; fall through to the sign-in page.
  }
  goToSignIn();
  return null;
}

// 1500 -> "1,500.00"
function money(value) {
  return Number(value).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

// 2026-12-04T11:36:12 -> readable local date and time
function formatDateTime(value) {
  const date = new Date(value);
  return isNaN(date) ? String(value) : date.toLocaleString();
}

// Shows a green or red message in a Bootstrap alert box.
function showMessage(box, text, isError) {
  box.textContent = text;
  box.className = isError ? 'alert alert-danger' : 'alert alert-success';
  box.hidden = false;
}

function hideMessage(box) {
  box.hidden = true;
}

// Builds a table cell. textContent is used so a product name can never inject HTML.
function makeCell(text, className) {
  const cell = document.createElement('td');
  cell.textContent = text;
  if (className) cell.className = className;
  return cell;
}

// The API answers errors as { "message": "..." }; use it when present.
async function readMessage(response, fallback) {
  try {
    const body = await response.json();
    if (body && body.message) return body.message;
  } catch (error) {
    // The body was not JSON.
  }
  return fallback;
}
