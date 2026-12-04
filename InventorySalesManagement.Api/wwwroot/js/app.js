// The browser calls the Web API; it never connects to SQL Server directly.
const loginSection = document.getElementById('login-section');
const workspace = document.getElementById('workspace');
const account = document.getElementById('account');
const messageBox = document.getElementById('message');

function showMessage(message, isError) {
  messageBox.textContent = message;
  messageBox.className = isError ? 'alert alert-danger' : 'alert alert-success';
  messageBox.hidden = false;
}

function showLogin() {
  loginSection.hidden = false;
  workspace.hidden = true;
  account.hidden = true;
}

function showWorkspace(user) {
  loginSection.hidden = true;
  workspace.hidden = false;
  account.hidden = false;
  document.getElementById('user-name').textContent = user.fullName + ' (' + user.role + ')';
}

document.getElementById('login-form').addEventListener('submit', async function (event) {
  event.preventDefault();
  messageBox.hidden = true;
  const user = {
    userName: document.getElementById('username').value,
    password: document.getElementById('password').value
  };

  try {
    const response = await fetch('/api/auth/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(user)
    });
    if (!response.ok) {
      showMessage('Could not sign in. Check your username and password.', true);
      return;
    }
    const signedInUser = await response.json();
    document.getElementById('password').value = '';
    showWorkspace(signedInUser);
  } catch (error) {
    showMessage('Could not connect to the application. Check that it is running.', true);
  }
});

document.getElementById('logout').addEventListener('click', async function () {
  try {
    const response = await fetch('/api/auth/logout', { method: 'POST' });
    if (!response.ok && response.status !== 401) {
      showMessage('Could not sign out. Please try again.', true);
      return;
    }
    showLogin();
    showMessage('Signed out.', false);
  } catch (error) {
    showMessage('Could not connect to the application. Please try again.', true);
  }
});

document.getElementById('check-database').addEventListener('click', async function () {
  try {
    const response = await fetch('/api/example/database');
    if (response.status === 401) {
      showLogin();
      showMessage('Your session has ended. Please sign in again.', true);
      return;
    }
    if (!response.ok) throw new Error('Request failed');
    const result = await response.json();
    showMessage('Connected to database: ' + result.database, false);
  } catch (error) {
    showMessage('Database check failed. Check your connection settings.', true);
  }
});

// Restore the interface when an existing session is still valid.
async function startApplication() {
  try {
    const response = await fetch('/api/auth/me');
    if (response.ok) {
      const user = await response.json();
      showWorkspace(user);
    } else {
      showLogin();
    }
  } catch (error) {
    showLogin();
    showMessage('Could not connect to the application.', true);
  }
}
startApplication();
