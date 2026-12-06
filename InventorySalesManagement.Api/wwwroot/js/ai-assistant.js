const ASSISTANT_NAME = 'Inventory & Sales Assistant';

const roleBadge = document.getElementById('role-badge');
const homeLink = document.getElementById('home-link');
const statusBanner = document.getElementById('status-banner');
const roleDescription = document.getElementById('role-description');
const exampleQueriesContainer = document.getElementById('example-queries');
const restrictionsList = document.getElementById('restrictions-list');
const chatMessages = document.getElementById('chat-messages');
const chatForm = document.getElementById('chat-form');
const questionInput = document.getElementById('question-input');
const sendButton = document.getElementById('send-button');
const clearChatButton = document.getElementById('clear-chat');
const auditPanel = document.getElementById('audit-panel');
const alertsOnlyCheckbox = document.getElementById('alerts-only');
const refreshAuditButton = document.getElementById('refresh-audit');
const auditList = document.getElementById('audit-list');

const historyEntries = [];
let currentAccessLevel = 'Guest';
let isSending = false;

function showBanner(text, isError) {
  statusBanner.textContent = text;
  statusBanner.className = isError ? 'alert alert-danger' : 'alert alert-info';
  statusBanner.hidden = false;
}

function hideBanner() {
  statusBanner.hidden = true;
}

function appendMessage(role, text, options = {}) {
  const wrapper = document.createElement('div');
  wrapper.className = role === 'user' ? 'chat-row chat-row-user' : 'chat-row chat-row-assistant';

  const bubble = document.createElement('div');
  bubble.className = 'chat-bubble';
  if (role === 'user') {
    bubble.classList.add('chat-bubble-user');
  } else if (options.securityAlert) {
    bubble.classList.add('chat-bubble-alert');
  } else if (options.blocked) {
    bubble.classList.add('chat-bubble-blocked');
  } else {
    bubble.classList.add('chat-bubble-assistant');
  }

  const meta = document.createElement('div');
  meta.className = 'chat-meta';
  if (role === 'user') {
    meta.textContent = 'You';
  } else if (options.securityAlert || options.blocked) {
    meta.textContent = `${ASSISTANT_NAME} · Notice`;
  } else {
    meta.textContent = ASSISTANT_NAME;
  }

  const body = document.createElement('div');
  body.className = 'chat-text';
  body.textContent = text;

  bubble.appendChild(meta);
  bubble.appendChild(body);
  wrapper.appendChild(bubble);
  chatMessages.appendChild(wrapper);
  chatMessages.scrollTop = chatMessages.scrollHeight;
  return wrapper;
}

function showTypingIndicator() {
  const wrapper = document.createElement('div');
  wrapper.className = 'chat-row chat-row-assistant';

  const bubble = document.createElement('div');
  bubble.className = 'chat-bubble chat-bubble-assistant chat-bubble-typing';

  const meta = document.createElement('div');
  meta.className = 'chat-meta';
  meta.textContent = ASSISTANT_NAME;

  const content = document.createElement('div');
  content.className = 'typing-indicator';

  const label = document.createElement('span');
  label.className = 'typing-label';
  label.textContent = 'Working on your request';

  const dots = document.createElement('span');
  dots.className = 'typing-dots';
  dots.setAttribute('aria-hidden', 'true');
  for (let i = 0; i < 3; i++) {
    const dot = document.createElement('span');
    dot.className = 'typing-dot';
    dots.appendChild(dot);
  }

  content.appendChild(label);
  content.appendChild(dots);
  bubble.appendChild(meta);
  bubble.appendChild(content);
  wrapper.appendChild(bubble);
  chatMessages.appendChild(wrapper);
  chatMessages.scrollTop = chatMessages.scrollHeight;

  const slowTimer = setTimeout(() => {
    label.textContent = 'Still checking, almost there';
  }, 4000);

  return {
    remove() {
      clearTimeout(slowTimer);
      wrapper.remove();
    }
  };
}

function setSendingState(sending) {
  isSending = sending;
  questionInput.disabled = sending;
  sendButton.disabled = sending;
  exampleQueriesContainer.querySelectorAll('button').forEach(btn => {
    btn.disabled = sending;
  });

  if (sending) {
    sendButton.textContent = '';
    const spinner = document.createElement('span');
    spinner.className = 'spinner-border spinner-border-sm me-2';
    spinner.setAttribute('role', 'status');
    spinner.setAttribute('aria-hidden', 'true');
    sendButton.appendChild(spinner);
    sendButton.appendChild(document.createTextNode('Working...'));
  } else {
    sendButton.textContent = 'Send';
  }
}

function formatConversationHistory() {
  return historyEntries
    .slice(-6)
    .map(entry => `${entry.role}: ${entry.content}`)
    .join('\n');
}

function getWelcomeGreeting() {
  if (currentAccessLevel === 'Admin') {
    return 'Hi! Ask me about inventory, sales, suppliers, or system health.';
  }
  if (currentAccessLevel === 'Staff') {
    return 'Hi! Ask me about stock levels, suppliers, or your recent sales.';
  }
  return 'Hi! Ask me about our products and categories.';
}

async function loadCapabilities() {
  try {
    const response = await fetch('/api/aiassistant/capabilities');
    if (!response.ok) throw new Error('Failed to load capabilities');
    const data = await response.json();

    currentAccessLevel = data.accessLevel || 'Guest';
    roleBadge.textContent = currentAccessLevel === 'Guest'
      ? 'Guest Visitor'
      : (data.role || currentAccessLevel);
    roleBadge.className = currentAccessLevel === 'Admin'
      ? 'badge bg-danger'
      : currentAccessLevel === 'Staff'
        ? 'badge bg-primary'
        : 'badge bg-secondary';

    homeLink.textContent = data.isAuthenticated ? 'Back to Home' : 'Sign in';
    roleDescription.textContent = data.description || '';

    exampleQueriesContainer.innerHTML = '';
    (data.exampleQueries || []).forEach(q => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'btn btn-outline-secondary btn-sm text-start';
      btn.textContent = q;
      btn.addEventListener('click', () => {
        if (isSending) return;
        questionInput.value = q;
        submitQuestion(q);
      });
      exampleQueriesContainer.appendChild(btn);
    });

    restrictionsList.innerHTML = '';
    (data.restrictions || []).forEach(r => {
      const li = document.createElement('li');
      li.textContent = r;
      restrictionsList.appendChild(li);
    });

    if (currentAccessLevel === 'Admin') {
      auditPanel.hidden = false;
      loadAuditLogs();
    } else {
      auditPanel.hidden = true;
    }

    appendMessage('assistant', getWelcomeGreeting(data));
  } catch (err) {
    showBanner('Unable to reach the Inventory & Sales Assistant right now. Please make sure the server is running.', true);
  }
}

async function loadAuditLogs() {
  if (currentAccessLevel !== 'Admin') return;
  try {
    const alertsOnly = alertsOnlyCheckbox.checked ? 'true' : 'false';
    const response = await fetch(`/api/aiassistant/audit?days=30&alertsOnly=${alertsOnly}`);
    if (!response.ok) {
      auditList.textContent = 'Unable to load audit logs.';
      return;
    }

    const logs = await response.json();
    auditList.innerHTML = '';

    if (!logs.length) {
      const empty = document.createElement('p');
      empty.className = 'text-secondary mb-0';
      empty.textContent = alertsOnlyCheckbox.checked ? 'No security alerts in the last 30 days.' : 'No audit entries recorded yet.';
      auditList.appendChild(empty);
      return;
    }

    logs.slice(0, 20).forEach(entry => {
      const item = document.createElement('div');
      item.className = entry.securityAlert ? 'border rounded p-2 mb-2 border-danger bg-danger-subtle' : 'border rounded p-2 mb-2 bg-light';

      const header = document.createElement('div');
      header.className = 'd-flex justify-content-between fw-semibold';
      const who = document.createElement('span');
      who.textContent = `${entry.userId} (${entry.accessLevel})`;
      const tag = document.createElement('span');
      tag.textContent = entry.securityAlert ? 'ALERT' : (entry.isValid ? 'OK' : 'DENIED');
      header.appendChild(who);
      header.appendChild(tag);

      const queryEl = document.createElement('div');
      queryEl.className = 'text-break mt-1';
      queryEl.textContent = entry.query;

      item.appendChild(header);
      item.appendChild(queryEl);

      if (entry.rejectionReason) {
        const reasonEl = document.createElement('div');
        reasonEl.className = 'text-danger';
        reasonEl.textContent = `Reason: ${entry.rejectionReason}`;
        item.appendChild(reasonEl);
      }

      auditList.appendChild(item);
    });
  } catch (err) {
    auditList.textContent = 'Could not load audit logs.';
  }
}

async function submitQuestion(questionText) {
  const question = questionText.trim();
  if (!question || isSending) return;

  hideBanner();
  appendMessage('user', question);
  questionInput.value = '';
  setSendingState(true);

  const typingIndicator = showTypingIndicator();

  try {
    const response = await fetch('/api/aiassistant/query', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        question,
        conversationHistory: formatConversationHistory()
      })
    });

    const data = await response.json();
    typingIndicator.remove();

    if (response.status === 429) {
      appendMessage('assistant', data.answer || 'You are sending messages a bit too quickly. Please wait a moment and try again.', {
        blocked: true,
        securityAlert: true
      });
    } else if (!response.ok) {
      showBanner(data.detail || data.title || 'Sorry, something went wrong with your request.', true);
    } else {
      appendMessage('assistant', data.answer || 'I could not generate a response right now. Please try again.', {
        blocked: Boolean(data.blocked),
        securityAlert: Boolean(data.securityAlert)
      });

      if (!data.blocked) {
        historyEntries.push({ role: 'User', content: question });
        historyEntries.push({ role: 'Assistant', content: data.answer || '' });
      }
    }

    if (currentAccessLevel === 'Admin') {
      loadAuditLogs();
    }
  } catch (err) {
    typingIndicator.remove();
    showBanner('Connection lost while waiting for a reply. Please try again.', true);
  } finally {
    setSendingState(false);
    questionInput.focus();
  }
}

chatForm.addEventListener('submit', event => {
  event.preventDefault();
  submitQuestion(questionInput.value);
});

clearChatButton.addEventListener('click', () => {
  if (isSending) return;
  historyEntries.length = 0;
  chatMessages.innerHTML = '';
  appendMessage('assistant', `Fresh chat started! How can I help you today?`);
});

refreshAuditButton.addEventListener('click', loadAuditLogs);
alertsOnlyCheckbox.addEventListener('change', loadAuditLogs);

loadCapabilities();
