(function () {
  if (document.getElementById('assistant-fab')) return;

  const ASSISTANT_NAME = 'Inventory & Sales Assistant';
  const historyEntries = [];
  let isOpen = false;
  let isSending = false;
  let lastLoadedRole = null;
  let isAuthenticated = false;
  let assistantEnabled = true;

  // Floating bottom-right launcher button (hidden until user is signed in)
  const fab = document.createElement('button');
  fab.id = 'assistant-fab';
  fab.type = 'button';
  fab.className = 'assistant-fab';
  fab.hidden = true;
  fab.setAttribute('aria-label', 'Open Inventory & Sales Assistant');
  fab.setAttribute('aria-expanded', 'false');
  fab.innerHTML =
    '<span class="assistant-fab-dot" aria-hidden="true"></span>' +
    '<svg class="assistant-fab-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
    '<path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"></path>' +
    '<circle cx="9" cy="10" r="1"></circle><circle cx="12" cy="10" r="1"></circle><circle cx="15" cy="10" r="1"></circle>' +
    '</svg>' +
    '<span>Assistant</span>';

  // Floating popup chat panel
  const panel = document.createElement('section');
  panel.id = 'assistant-panel';
  panel.className = 'assistant-panel card shadow-lg';
  panel.hidden = true;
  panel.setAttribute('aria-label', ASSISTANT_NAME);

  const header = document.createElement('div');
  header.className = 'assistant-panel-header';

  const headerLeft = document.createElement('div');
  headerLeft.className = 'd-flex align-items-center gap-2';
  const dot = document.createElement('span');
  dot.className = 'status-dot';
  const titleWrap = document.createElement('div');
  const titleEl = document.createElement('div');
  titleEl.className = 'fw-semibold lh-sm';
  titleEl.textContent = ASSISTANT_NAME;
  const subEl = document.createElement('div');
  subEl.className = 'assistant-panel-sub';
  subEl.textContent = 'Ready to help';
  titleWrap.appendChild(titleEl);
  titleWrap.appendChild(subEl);
  headerLeft.appendChild(dot);
  headerLeft.appendChild(titleWrap);

  const headerActions = document.createElement('div');
  headerActions.className = 'd-flex align-items-center gap-1';

  const expandLink = document.createElement('a');
  expandLink.href = '/ai-assistant.html';
  expandLink.className = 'btn btn-sm btn-outline-light py-0 px-2';
  expandLink.title = 'Open full page';
  expandLink.textContent = 'Full view';

  const closeBtn = document.createElement('button');
  closeBtn.type = 'button';
  closeBtn.className = 'btn btn-sm btn-outline-light py-0 px-2';
  closeBtn.setAttribute('aria-label', 'Close assistant');
  closeBtn.textContent = '×';

  headerActions.appendChild(expandLink);
  headerActions.appendChild(closeBtn);
  header.appendChild(headerLeft);
  header.appendChild(headerActions);

  const warningBar = document.createElement('div');
  warningBar.className = 'alert alert-warning py-1 px-2 mb-0 small rounded-0';
  warningBar.hidden = true;

  const privacyBar = document.createElement('div');
  privacyBar.className = 'alert alert-info py-1 px-2 mb-0 small rounded-0';
  privacyBar.textContent = 'Questions and relevant business data are sent to Google Gemini. Do not enter sensitive information.';
  privacyBar.hidden = true;

  const messagesBox = document.createElement('div');
  messagesBox.className = 'assistant-panel-messages';
  messagesBox.setAttribute('aria-live', 'polite');

  const quickBar = document.createElement('div');
  quickBar.className = 'assistant-panel-quick';

  const form = document.createElement('form');
  form.className = 'assistant-panel-form';
  const input = document.createElement('input');
  input.type = 'text';
  input.className = 'form-control form-control-sm';
  input.maxLength = 2000;
  input.placeholder = 'Ask a question...';
  input.autocomplete = 'off';
  input.required = true;

  const sendBtn = document.createElement('button');
  sendBtn.type = 'submit';
  sendBtn.className = 'btn btn-primary btn-sm px-3';
  sendBtn.textContent = 'Send';

  form.appendChild(input);
  form.appendChild(sendBtn);

  panel.appendChild(header);
  panel.appendChild(warningBar);
  panel.appendChild(privacyBar);
  panel.appendChild(messagesBox);
  panel.appendChild(quickBar);
  panel.appendChild(form);

  document.body.appendChild(panel);
  document.body.appendChild(fab);

  function appendMessage(role, text, options = {}) {
    const row = document.createElement('div');
    row.className = role === 'user' ? 'chat-row chat-row-user' : 'chat-row chat-row-assistant';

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

    const body = document.createElement('div');
    body.className = 'chat-text';
    body.textContent = text;
    bubble.appendChild(body);
    row.appendChild(bubble);
    messagesBox.appendChild(row);
    messagesBox.scrollTop = messagesBox.scrollHeight;
  }

  function showTyping() {
    const row = document.createElement('div');
    row.className = 'chat-row chat-row-assistant';

    const bubble = document.createElement('div');
    bubble.className = 'chat-bubble chat-bubble-assistant chat-bubble-typing';

    const wrap = document.createElement('div');
    wrap.className = 'typing-indicator';

    const label = document.createElement('span');
    label.textContent = 'Working on your request';

    const dots = document.createElement('span');
    dots.className = 'typing-dots';
    dots.setAttribute('aria-hidden', 'true');
    for (let i = 0; i < 3; i++) {
      const d = document.createElement('span');
      d.className = 'typing-dot';
      dots.appendChild(d);
    }

    wrap.appendChild(label);
    wrap.appendChild(dots);
    bubble.appendChild(wrap);
    row.appendChild(bubble);
    messagesBox.appendChild(row);
    messagesBox.scrollTop = messagesBox.scrollHeight;

    const timer = setTimeout(() => {
      label.textContent = 'Still checking, almost there';
    }, 4000);

    return {
      remove() {
        clearTimeout(timer);
        row.remove();
      }
    };
  }

  function setSending(sending) {
    isSending = sending;
    input.disabled = sending || !assistantEnabled;
    sendBtn.disabled = sending || !assistantEnabled;
    quickBar.querySelectorAll('button').forEach(b => (b.disabled = sending || !assistantEnabled));
    sendBtn.textContent = sending ? '...' : 'Send';
  }

  function getGreeting(level) {
    if (level === 'Admin') return 'Hi! Ask me about inventory, sales, suppliers, or system health.';
    return 'Hi! Ask me about stock levels, active suppliers, or your recent sales.';
  }

  function applyAuthState(user) {
    isAuthenticated = Boolean(user);
    fab.hidden = !isAuthenticated;
    if (!isAuthenticated) {
      isOpen = false;
      panel.hidden = true;
      fab.setAttribute('aria-expanded', 'false');
      lastLoadedRole = null;
      historyEntries.length = 0;
      messagesBox.innerHTML = '';
      warningBar.hidden = true;
      privacyBar.hidden = true;
    } else if (isOpen) {
      refreshCapabilities();
    }
  }

  window.syncAssistantWidget = applyAuthState;

  async function refreshCapabilities() {
    if (!isAuthenticated) return;
    try {
      const res = await fetch('/api/aiassistant/capabilities');
      if (res.status === 401) {
        applyAuthState(null);
        return;
      }
      if (!res.ok) return;
      const data = await res.json();
      const level = data.accessLevel || 'Staff';
      assistantEnabled = data.enabled !== false;
      privacyBar.hidden = !assistantEnabled || data.provider !== 'Gemini';

      subEl.textContent = !assistantEnabled
        ? 'Currently disabled'
        : `${data.role || level} mode`;

      if (!data.auditTableReady && data.auditStatusMessage) {
        warningBar.textContent = data.auditStatusMessage;
        warningBar.hidden = false;
      } else {
        warningBar.hidden = true;
      }

      if (lastLoadedRole !== level) {
        lastLoadedRole = level;
        historyEntries.length = 0;
        messagesBox.innerHTML = '';
        appendMessage(
          'assistant',
          assistantEnabled ? getGreeting(level) : 'The AI assistant is currently disabled by administrator configuration.',
          { blocked: !assistantEnabled }
        );
      }

      quickBar.innerHTML = '';
      if (assistantEnabled) {
        (data.exampleQueries || []).slice(0, 3).forEach(q => {
          const chip = document.createElement('button');
          chip.type = 'button';
          chip.className = 'btn btn-outline-secondary btn-sm assistant-quick-chip';
          chip.textContent = q;
          chip.addEventListener('click', () => {
            if (!isSending) sendQuestion(q);
          });
          quickBar.appendChild(chip);
        });
      }

      setSending(false);
    } catch {
      subEl.textContent = 'Offline';
    }
  }

  async function sendQuestion(text) {
    const question = text.trim();
    if (!question || isSending || !assistantEnabled) return;

    appendMessage('user', question);
    input.value = '';
    setSending(true);
    const typing = showTyping();

    const conv = historyEntries.slice(-6).map(e => `${e.role}: ${e.content}`).join('\n');

    try {
      const res = await fetch('/api/aiassistant/query', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ question, conversationHistory: conv })
      });

      if (res.status === 401) {
        typing.remove();
        applyAuthState(null);
        return;
      }

      const data = await res.json().catch(() => ({}));
      typing.remove();

      if (data.auditWarning) {
        warningBar.textContent = data.auditWarning;
        warningBar.hidden = false;
      }

      if (res.status === 503) {
        assistantEnabled = false;
        appendMessage('assistant', data.answer || 'The AI assistant is currently disabled.', { blocked: true });
      } else if (res.status === 429) {
        appendMessage('assistant', data.answer || 'Please wait a moment before sending another question.', {
          blocked: true,
          securityAlert: true
        });
      } else if (!res.ok) {
        appendMessage('assistant', data.detail || 'Sorry, something went wrong. Please try again.', { blocked: true });
      } else {
        appendMessage('assistant', data.answer || 'No response received.', {
          blocked: Boolean(data.blocked),
          securityAlert: Boolean(data.securityAlert)
        });
        if (!data.blocked) {
          historyEntries.push({ role: 'User', content: question });
          historyEntries.push({ role: 'Assistant', content: data.answer || '' });
        }
      }
    } catch {
      typing.remove();
      appendMessage('assistant', 'Could not reach the assistant right now.', { blocked: true });
    } finally {
      setSending(false);
      if (assistantEnabled) input.focus();
    }
  }

  function togglePanel(forceOpen) {
    if (!isAuthenticated) return;
    isOpen = typeof forceOpen === 'boolean' ? forceOpen : !isOpen;
    panel.hidden = !isOpen;
    fab.setAttribute('aria-expanded', String(isOpen));
    if (isOpen) {
      refreshCapabilities();
      setTimeout(() => { if (assistantEnabled) input.focus(); }, 50);
    }
  }

  fab.addEventListener('click', () => togglePanel());
  closeBtn.addEventListener('click', () => togglePanel(false));
  form.addEventListener('submit', e => {
    e.preventDefault();
    sendQuestion(input.value);
  });

  // Initial auth check reuses the shared /api/auth/me promise when navigation.js is loaded.
  const userPromise = typeof window.getCurrentUserOnce === 'function'
    ? window.getCurrentUserOnce()
    : fetch('/api/auth/me').then(r => (r.ok ? r.json() : null)).catch(() => null);
  userPromise
    .then(user => applyAuthState(user))
    .catch(() => applyAuthState(null));
})();
