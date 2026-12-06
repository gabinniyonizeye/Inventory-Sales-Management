// The browser calls the Web API; it never connects to SQL Server directly.
const loginSection = document.getElementById("login-section");
const workspace = document.getElementById("workspace");
const messageBox = document.getElementById("message");
let overviewTimer;

function showMessage(message, isError) {
  messageBox.textContent = message;
  messageBox.className = isError ? "alert alert-danger" : "alert alert-success";
  messageBox.hidden = false;
}

function showLogin() {
  clearInterval(overviewTimer);
  loginSection.hidden = false;
  workspace.hidden = true;
  updateNavigation(null);
}

function showWorkspace(user) {
  loginSection.hidden = true;
  workspace.hidden = false;
  updateNavigation(user);
  if (typeof loadOverview === "function") loadOverview(user);
  clearInterval(overviewTimer);
  overviewTimer = setInterval(function () {
    if (typeof loadOverview === "function") loadOverview(user);
  }, 30000);
}

document
  .getElementById("login-form")
  .addEventListener("submit", async function (event) {
    event.preventDefault();
    messageBox.hidden = true;
    const user = {
      userName: document.getElementById("username").value,
      password: document.getElementById("password").value,
    };

    try {
      const response = await fetch("/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(user),
      });
      if (!response.ok) {
        showMessage(
          "Could not sign in. Check your username and password.",
          true,
        );
        return;
      }
      const signedInUser = await response.json();
      document.getElementById("password").value = "";
      showWorkspace(signedInUser);
    } catch (error) {
      showMessage(
        "Could not connect to the application. Check that it is running.",
        true,
      );
    }
  });

// Restore the interface when an existing session is still valid.
async function startApplication() {
  try {
    const response = await fetch("/api/auth/me");
    if (response.ok) {
      const user = await response.json();
      showWorkspace(user);
    } else {
      showLogin();
    }
  } catch (error) {
    showLogin();
    showMessage("Could not connect to the application.", true);
  }
}
startApplication();
