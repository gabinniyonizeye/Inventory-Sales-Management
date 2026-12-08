const form = document.getElementById("user-form");
const message = document.getElementById("message");
let currentUser;
function notice(text, error) {
  message.textContent = text;
  message.className = error ? "alert alert-danger" : "alert alert-success";
  message.hidden = false;
}
async function api(path, options) {
  const response = await fetch("/api/" + path, options);
  if (response.status === 401) {
    location.href = "/";
    throw new Error("Please sign in.");
  }
  if (response.status === 403)
    throw new Error("Only administrators can manage users.");
  const text = await response.text();
  let result = null;
  try {
    result = text ? JSON.parse(text) : null;
  } catch (_) {
    result = text;
  }
  if (!response.ok)
    throw new Error(result?.message || result?.title || "Unable to save.");
  return result;
}
// Prepare the form for a new account after adding or editing a user.
function reset() {
  HTMLFormElement.prototype.reset.call(form);
  form.elements.id.value = "";
  form.elements.isActive.checked = true;
  form.elements.userName.required = true;
  form.elements.password.required = true;
  document.getElementById("username-field").hidden = false;
  document.getElementById("password-field").hidden = false;
  document.getElementById("active-field").hidden = true;
  document.getElementById("form-title").textContent = "Add user";
}
async function load() {
  const users = await api("users");
  const body = document.getElementById("users");
  body.replaceChildren();
  for (const user of users) {
    const row = document.createElement("tr");
    for (const value of [
      user.fullName,
      user.userName,
      user.role,
      user.isActive ? "Active" : "Inactive",
      user.totpEnabled ? "Enrolled" : "Pending",
    ]) {
      const td = document.createElement("td");
      td.textContent = value;
      row.appendChild(td);
    }
    const td = document.createElement("td");
    const button = document.createElement("button");
    button.className = "btn btn-sm btn-outline-primary";
    button.textContent = "Edit";
    button.addEventListener("click", function () {
      form.elements.id.value = user.userId;
      form.elements.fullName.value = user.fullName;
      form.elements.role.value = user.role;
      form.elements.isActive.checked = user.isActive;
      document.getElementById("active-field").hidden = false;
      form.elements.userName.required = false;
      form.elements.password.required = false;
      document.getElementById("username-field").hidden = true;
      document.getElementById("password-field").hidden = true;
      document.getElementById("form-title").textContent = "Edit user";
    });
    td.appendChild(button);
    if (user.totpEnabled) {
      const resetMfaButton = document.createElement("button");
      resetMfaButton.type = "button";
      resetMfaButton.className = "btn btn-sm btn-outline-warning ms-2";
      resetMfaButton.textContent = "Reset MFA";
      resetMfaButton.addEventListener("click", async function () {
        if (!window.confirm("Reset authenticator MFA for '" + user.userName + "'? They will need to enroll an authenticator app on next sign-in.")) return;
        resetMfaButton.disabled = true;
        try {
          await api("users/" + user.userId + "/reset-mfa", { method: "POST" });
          await load();
          notice("Authenticator MFA reset.", false);
        } catch (error) {
          resetMfaButton.disabled = false;
          notice(error.message, true);
        }
      });
      td.appendChild(resetMfaButton);
    }
    if (String(user.userId) !== String(currentUser.userId)) {
      const deleteButton = document.createElement("button");
      deleteButton.type = "button";
      deleteButton.className = "btn btn-sm btn-outline-danger ms-2";
      deleteButton.textContent = "Delete";
      deleteButton.addEventListener("click", async function () {
        if (!window.confirm("Permanently delete user '" + user.userName + "'? Users linked to records cannot be deleted.")) return;
        deleteButton.disabled = true;
        try {
          await api("users/" + user.userId, { method: "DELETE" });
          if (form.elements.id.value === String(user.userId)) reset();
          await load();
          notice("User deleted.", false);
        } catch (error) {
          deleteButton.disabled = false;
          notice(error.message, true);
        }
      });
      td.appendChild(deleteButton);
    }
    row.appendChild(td);
    body.appendChild(row);
  }
}
form.addEventListener("submit", async function (e) {
  e.preventDefault();
  const id = form.elements.id.value;
  const data = {
    fullName: form.elements.fullName.value,
    role: form.elements.role.value,
  };
  if (id) data.isActive = form.elements.isActive.checked;
  else {
    data.userName = form.elements.userName.value;
    data.password = form.elements.password.value;
  }
  try {
    await api("users" + (id ? "/" + id : ""), {
      method: id ? "PUT" : "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(data),
    });
    reset();
    await load();
    notice("User saved.", false);
  } catch (error) {
    notice(error.message, true);
  }
});
document.getElementById("reset-user-form").addEventListener("click", reset);
async function start() {
  currentUser = await api("auth/me");
  await load();
}
start().catch((error) => {
  form.hidden = true;
  notice(error.message, true);
});
