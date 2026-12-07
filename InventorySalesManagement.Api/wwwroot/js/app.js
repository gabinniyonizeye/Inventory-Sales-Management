// The browser calls the Web API; it never connects to SQL Server directly.
const loginSection = document.getElementById("login-section");
const workspace = document.getElementById("workspace");
const messageBox = document.getElementById("message");
const loginForm = document.getElementById("login-form");
const mfaForm = document.getElementById("mfa-form");
const mfaEnrollBox = document.getElementById("mfa-enroll-box");
const mfaVerifyPrompt = document.getElementById("mfa-verify-prompt");
const mfaQr = document.getElementById("mfa-qr");
const mfaManualKey = document.getElementById("mfa-manual-key");
const mfaUsername = document.getElementById("mfa-username");
const mfaCodeInput = document.getElementById("mfa-code");
const mfaCancelBtn = document.getElementById("mfa-cancel");

let overviewTimer;
let pendingMfa = null; // { challengeToken, mfaEnrolled, userName }

function showMessage(message, isError) {
  messageBox.textContent = message;
  messageBox.className = isError ? "alert alert-danger" : "alert alert-success";
  messageBox.hidden = false;
}

function resetMfaStep() {
  pendingMfa = null;
  loginForm.hidden = false;
  mfaForm.hidden = true;
  mfaEnrollBox.hidden = true;
  mfaVerifyPrompt.hidden = true;
  mfaQr.removeAttribute("src");
  mfaManualKey.textContent = "";
  mfaCodeInput.value = "";
}

function showMfaStep(challenge) {
  pendingMfa = challenge;
  loginForm.hidden = true;
  mfaForm.hidden = false;
  mfaCodeInput.value = "";

  if (challenge.mfaEnrolled) {
    mfaEnrollBox.hidden = true;
    mfaVerifyPrompt.hidden = false;
    mfaUsername.textContent = challenge.userName || "";
  } else {
    mfaEnrollBox.hidden = false;
    mfaVerifyPrompt.hidden = true;
    mfaQr.src = challenge.qrCodeDataUri || "";
    mfaManualKey.textContent = challenge.manualEntryKey || "";
  }
  mfaCodeInput.focus();
}

function showLogin() {
  clearInterval(overviewTimer);
  resetMfaStep();
  loginSection.hidden = false;
  workspace.hidden = true;
  updateNavigation(null);
}

function showWorkspace(user) {
  resetMfaStep();
  window.__currentUserPromise = Promise.resolve(user);
  loginSection.hidden = true;
  workspace.hidden = false;
  updateNavigation(user, { skipAlertFetch: true });
  if (typeof loadOverview === "function") loadOverview(user);
  clearInterval(overviewTimer);
  overviewTimer = setInterval(function () {
    if (typeof loadOverview === "function") loadOverview(user);
  }, 30000);
}

async function readApiError(response, fallback) {
  try {
    const body = await response.json();
    if (body && body.message) return body.message;
  } catch (_) {}
  return fallback;
}

loginForm.addEventListener("submit", async function (event) {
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
        await readApiError(response, "Could not sign in. Check your username and password."),
        true,
      );
      return;
    }

    const result = await response.json();
    document.getElementById("password").value = "";
    if (result.mfaRequired) {
      showMfaStep(result);
      return;
    }

    showWorkspace(result);
  } catch (_) {
    showMessage(
      "Could not connect to the application. Check that it is running.",
      true,
    );
  }
});

mfaForm.addEventListener("submit", async function (event) {
  event.preventDefault();
  messageBox.hidden = true;
  if (!pendingMfa || !pendingMfa.challengeToken) {
    showLogin();
    showMessage("Your sign-in session expired. Please enter your credentials again.", true);
    return;
  }

  const endpoint = pendingMfa.mfaEnrolled
    ? "/api/auth/mfa/verify"
    : "/api/auth/mfa/enroll-verify";

  try {
    const response = await fetch(endpoint, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        challengeToken: pendingMfa.challengeToken,
        code: mfaCodeInput.value.trim(),
      }),
    });

    if (!response.ok) {
      showMessage(
        await readApiError(response, "Invalid authenticator code. Please try again."),
        true,
      );
      mfaCodeInput.select();
      return;
    }

    const signedInUser = await response.json();
    showWorkspace(signedInUser);
  } catch (_) {
    showMessage(
      "Could not connect to the application. Check that it is running.",
      true,
    );
  }
});

mfaCancelBtn.addEventListener("click", function () {
  messageBox.hidden = true;
  resetMfaStep();
});

// Restore the interface when an existing session is still valid using the shared auth promise.
async function startApplication() {
  try {
    const user = typeof window.getCurrentUserOnce === "function"
      ? await window.getCurrentUserOnce()
      : null;
    if (user) {
      showWorkspace(user);
    } else {
      showLogin();
    }
  } catch (_) {
    showLogin();
    showMessage("Could not connect to the application.", true);
  }
}
startApplication();
