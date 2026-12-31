(() => {
    const dock = document.querySelector("[data-chat-dock]");
    if (!dock) return;

    const sessionList = dock.querySelector("[data-session-list]");
    const historyStatus = dock.querySelector("[data-history-status]");
    const chatArea = dock.querySelector("[data-chat-area]");
    const chatForm = dock.querySelector("[data-chat-form]");
    const promptInput = dock.querySelector("[data-chat-prompt]");
    const chatStatus = dock.querySelector("[data-chat-status]");
    const newChatButton = dock.querySelector("[data-new-chat]");
    const tokenUsage = dock.querySelector("[data-token-usage]");
    const activeSessionStorageKey = "pcparts-chat-active-session";
    let activeSessionId = null;
    let isSending = false;

    async function requestJson(url, options) {
        const response = await fetch(url, options);
        if (!response.ok) throw new Error("The chat request could not be completed.");
        return response.json();
    }

    function setHistoryStatus(message) {
        historyStatus.textContent = message;
    }

    function setChatStatus(message) {
        chatStatus.textContent = message;
    }

    function scrollTranscriptToBottom() {
        chatArea.scrollTop = chatArea.scrollHeight;
    }

    function escapeHtml(value) {
        return String(value)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#039;");
    }

    function formatInline(value) {
        let formatted = escapeHtml(value);
        formatted = formatted.replace(/\*\*([^*]+)\*\*/g, "<strong>$1</strong>");
        formatted = formatted.replace(/`([^`]+)`/g, "<code>$1</code>");
        return formatted;
    }

    function renderAssistantContent(bubble, content) {
        const lines = String(content).replace(/\r\n/g, "\n").split("\n");
        const html = [];
        let bulletItems = [];

        function flushBullets() {
            if (bulletItems.length > 0) {
                html.push(`<ul class="chat-bubble-list">${bulletItems.map(item => `<li>${formatInline(item)}</li>`).join("")}</ul>`);
                bulletItems = [];
            }
        }

        for (const line of lines) {
            const trimmed = line.trim();
            if (!trimmed) {
                flushBullets();
                continue;
            }
            if (/^[-*]\s+/.test(trimmed)) {
                bulletItems.push(trimmed.replace(/^[-*]\s+/, ""));
                continue;
            }
            if (/^Source:\s*/.test(trimmed)) {
                flushBullets();
                html.push(`<div class="chat-source-footer">${formatInline(trimmed)}</div>`);
                continue;
            }
            flushBullets();
            html.push(`<p class="chat-bubble-line">${formatInline(trimmed)}</p>`);
        }
        flushBullets();
        bubble.innerHTML = html.join("");
        scrollTranscriptToBottom();
    }

    function makeTurn(role, content) {
        const wrapper = document.createElement("div");
        wrapper.className = `chat-message ${role === "user" ? "user" : "assistant"}`;
        if (role !== "user") {
            const avatar = document.createElement("span");
            avatar.className = "agent-avatar";
            avatar.setAttribute("aria-hidden", "true");
            avatar.textContent = "AI";
            wrapper.append(avatar);
        }

        const bubble = document.createElement(role === "user" ? "p" : "div");
        bubble.className = "chat-bubble";
        if (role === "user") {
            bubble.textContent = content;
        } else {
            bubble.classList.add("assistant-bubble");
            renderAssistantContent(bubble, content);
        }
        wrapper.append(bubble);
        chatArea.append(wrapper);
        scrollTranscriptToBottom();
        return bubble;
    }

    function showWelcome() {
        const welcome = document.createElement("div");
        welcome.className = "welcome-bubble";
        const avatar = document.createElement("span");
        avatar.className = "agent-avatar";
        avatar.setAttribute("aria-hidden", "true");
        avatar.textContent = "AI";
        const message = document.createElement("p");
        message.textContent = "Welcome! I can help with order statuses, cancellations, order drafts, and company policies.";
        welcome.append(avatar, message);
        chatArea.append(welcome);
    }

    function renderSessions(sessions) {
        sessionList.replaceChildren();
        for (const session of sessions) {
            const button = document.createElement("button");
            button.type = "button";
            button.className = `history-item${session.id === activeSessionId ? " active" : ""}`;
            button.dataset.sessionId = session.id;
            button.setAttribute("aria-current", session.id === activeSessionId ? "true" : "false");

            const dot = document.createElement("span");
            dot.className = "history-dot";
            dot.setAttribute("aria-hidden", "true");
            const details = document.createElement("span");
            const title = document.createElement("strong");
            title.textContent = session.title;
            const updated = document.createElement("small");
            updated.textContent = new Date(session.updatedAtUtc).toLocaleString();
            details.append(title, updated);
            button.append(dot, details);
            button.addEventListener("click", () => activateSession(session.id));
            sessionList.append(button);
        }
    }

    async function loadSessions(preferredId) {
        let sessions = await requestJson("/chat/sessions");
        if (sessions.length === 0) {
            const created = await requestJson("/chat/sessions", { method: "POST" });
            sessions = [created];
        }

        const storedId = Number(window.localStorage.getItem(activeSessionStorageKey));
        const requestedId = preferredId ?? (sessions.some(session => session.id === storedId) ? storedId : sessions[0].id);
        activeSessionId = sessions.some(session => session.id === requestedId) ? requestedId : sessions[0].id;
        window.localStorage.setItem(activeSessionStorageKey, String(activeSessionId));
        renderSessions(sessions);
        await loadTranscript(activeSessionId);
    }

    async function loadTranscript(sessionId) {
        const turns = await requestJson(`/chat/sessions/${sessionId}/turns`);
        chatArea.replaceChildren();
        if (turns.length === 0) showWelcome();
        else for (const turn of turns) makeTurn(turn.role, turn.content);
        scrollTranscriptToBottom();

        const usage = await requestJson(`/chat/sessions/${sessionId}/usage`);
        tokenUsage.textContent = `Tokens: ${usage.usedTokens} / ${usage.maxTokens}`;
        const draftResponse = await fetch(`/chat/sessions/${sessionId}/draft`);
        if (draftResponse.status === 204) {
            renderPendingDraft(null);
            return;
        }
        if (!draftResponse.ok) throw new Error("The pending order draft could not be loaded.");
        renderPendingDraft(await draftResponse.json());
    }

    async function activateSession(sessionId) {
        if (isSending || sessionId === activeSessionId) return;
        activeSessionId = sessionId;
        window.localStorage.setItem(activeSessionStorageKey, String(activeSessionId));
        setHistoryStatus("");
        try {
            const sessions = await requestJson("/chat/sessions");
            renderSessions(sessions);
            await loadTranscript(sessionId);
        } catch {
            setHistoryStatus("Couldn't load this chat. Please try again.");
        }
    }

    async function createSession() {
        if (isSending) return;
        newChatButton.disabled = true;
        try {
            const session = await requestJson("/chat/sessions", { method: "POST" });
            activeSessionId = session.id;
            window.localStorage.setItem(activeSessionStorageKey, String(activeSessionId));
            const sessions = await requestJson("/chat/sessions");
            renderSessions(sessions);
            await loadTranscript(activeSessionId);
            promptInput.focus();
            setChatStatus("Support agent ready. Order creation requires explicit confirmation.");
        } catch {
            setHistoryStatus("Couldn't start a new chat. Please try again.");
        } finally {
            newChatButton.disabled = false;
        }
    }

    function formatAmount(amount) {
        return Number(amount).toFixed(2);
    }

    function renderPendingDraft(draft) {
        chatArea.querySelector("[data-pending-draft]")?.remove();
        if (!draft || draft.created || draft.canceled) return;

        const card = document.createElement("section");
        card.className = "order-draft-card";
        card.dataset.pendingDraft = "true";
        const heading = document.createElement("h3");
        heading.textContent = "Order draft review — not yet placed";
        card.append(heading);

        const customer = document.createElement("p");
        customer.textContent = draft.customerName
            ? `Customer: ${draft.customerName}${draft.customerEmail ? ` · ${draft.customerEmail}` : ""}`
            : "Customer details are incomplete.";
        card.append(customer);

        const lines = document.createElement("ul");
        lines.className = "order-draft-items";
        for (const item of draft.items ?? []) {
            const line = document.createElement("li");
            const label = document.createElement("span");
            label.textContent = `${item.quantity} × ${item.name} (${item.sku})`;
            const amount = document.createElement("strong");
            amount.textContent = formatAmount(item.lineTotal);
            line.append(label, amount);
            lines.append(line);
        }
        card.append(lines);

        const totals = document.createElement("div");
        totals.className = "order-draft-totals";
        for (const [label, value, isNet] of [
            ["Subtotal", draft.totalAmount, false],
            ["Discount", draft.discountAmount, false],
            ["VAT", draft.vatAmount, false],
            ["Server-computed total", draft.netAmount, true]
        ]) {
            const row = document.createElement("div");
            if (isNet) row.className = "net";
            row.textContent = `${label}: ${formatAmount(value)}`;
            totals.append(row);
        }
        card.append(totals);

        for (const field of draft.missingFields ?? []) {
            const missing = document.createElement("p");
            missing.className = "order-draft-errors";
            missing.textContent = `Needed: ${field}`;
            card.append(missing);
        }
        for (const error of draft.validationErrors ?? []) {
            const validationError = document.createElement("p");
            validationError.className = "order-draft-errors";
            validationError.textContent = error;
            card.append(validationError);
        }

        const actions = document.createElement("div");
        actions.className = "order-draft-actions";
        if (draft.readyForConfirmation) {
            const confirm = document.createElement("button");
            confirm.type = "button";
            confirm.className = "order-draft-confirm";
            confirm.dataset.draftAction = "confirm";
            confirm.textContent = "Confirm Order";
            confirm.addEventListener("click", () => performDraftAction("confirm", confirm));
            actions.append(confirm);
        }
        const cancel = document.createElement("button");
        cancel.type = "button";
        cancel.className = "order-draft-cancel";
        cancel.dataset.draftAction = "cancel";
        cancel.textContent = "Cancel Draft";
        cancel.addEventListener("click", () => performDraftAction("cancel", cancel));
        actions.append(cancel);
        card.append(actions);
        chatArea.append(card);
        scrollTranscriptToBottom();
    }

    async function performDraftAction(action, button) {
        if (activeSessionId === null || isSending) return;
        const sessionId = activeSessionId;
        isSending = true;
        button.disabled = true;
        promptInput.disabled = true;
        newChatButton.disabled = true;
        setChatStatus(action === "confirm" ? "Confirming the order..." : "Canceling the draft...");
        try {
            const isConfirm = action === "confirm";
            const endpoint = isConfirm
                ? `/chat/sessions/${sessionId}/draft/confirm`
                : `/chat/sessions/${sessionId}/draft/cancel`;
            const result = await requestJson(endpoint, {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(isConfirm ? { confirm: true } : { cancel: true })
            });
            await loadSessions(sessionId);
            setChatStatus(result.created
                ? `Order ${result.orderNo} created with the displayed server-computed total.`
                : result.canceled
                    ? "Draft canceled. No order was created."
                    : result.message);
        } catch {
            setChatStatus("The order action could not be completed. Reload the chat to see its current draft state.");
        } finally {
            isSending = false;
            promptInput.disabled = false;
            newChatButton.disabled = false;
            promptInput.focus();
        }
    }

    function consumeEvent(block, onDelta, onDraft, onUsage) {
        let eventName = "message";
        const data = [];
        for (const line of block.split("\n")) {
            if (line.startsWith("event:")) eventName = line.slice(6).trim();
            else if (line.startsWith("data:")) data.push(line.slice(5).trim());
        }

        if (data.length === 0) return;
        const payload = JSON.parse(data.join("\n"));
        if (eventName === "message" && typeof payload.delta === "string") onDelta(payload.delta);
        else if (eventName === "draft") onDraft(payload);
        else if (eventName === "usage") onUsage(payload);
        else if (eventName === "error") throw new Error(payload.message || "The support agent failed.");
    }

    async function streamResponse(response, onDelta, onDraft, onUsage) {
        if (!response.body) throw new Error("Streaming is not supported by this browser.");
        const reader = response.body.getReader();
        const decoder = new TextDecoder();
        let buffer = "";
        while (true) {
            const { value, done } = await reader.read();
            buffer += decoder.decode(value, { stream: !done }).replace(/\r\n/g, "\n");
            let separator;
            while ((separator = buffer.indexOf("\n\n")) >= 0) {
                consumeEvent(buffer.slice(0, separator), onDelta, onDraft, onUsage);
                buffer = buffer.slice(separator + 2);
            }
            if (done) break;
        }
    }

    chatForm.addEventListener("submit", async event => {
        event.preventDefault();
        const content = promptInput.value.trim();
        if (!content || activeSessionId === null || isSending) return;

        isSending = true;
        promptInput.disabled = true;
        chatForm.querySelector("button[type='submit']").disabled = true;
        newChatButton.disabled = true;
        if (chatArea.querySelector("[data-welcome]")) chatArea.replaceChildren();
        makeTurn("user", content);
        promptInput.value = "";
        setChatStatus("Sending...");

        try {
            const response = await fetch("/chat/stream", {
                method: "POST",
                headers: { "Content-Type": "application/json", "Accept": "text/event-stream" },
                body: JSON.stringify({ sessionId: activeSessionId, content })
            });
            if (!response.ok) throw new Error("The message could not be sent.");

            let assistantBubble = null;
            let assistantText = "";
            await streamResponse(response, delta => {
                if (!assistantBubble) assistantBubble = makeTurn("assistant", "");
                assistantText += delta;
                renderAssistantContent(assistantBubble, assistantText);
            }, renderPendingDraft, usage => {
                tokenUsage.textContent = `Tokens: ${usage.usedTokens} / ${usage.maxTokens}`;
            });
            const currentSessionId = activeSessionId;
            await loadSessions(currentSessionId);
            setChatStatus("Support agent response received.");
        } catch {
            setChatStatus("The support agent could not finish this reply. Your prompt is saved; reload the chat to continue.");
            const currentSessionId = activeSessionId;
            if (currentSessionId !== null) {
                await loadSessions(currentSessionId).catch(() => setHistoryStatus("Couldn't refresh this chat history."));
            }
        } finally {
            isSending = false;
            promptInput.disabled = false;
            chatForm.querySelector("button[type='submit']").disabled = false;
            newChatButton.disabled = false;
            promptInput.focus();
        }
    });

    newChatButton.addEventListener("click", createSession);
    dock.querySelectorAll("[data-prompt]").forEach(button => {
        button.addEventListener("click", () => {
            promptInput.value = button.dataset.prompt;
            promptInput.focus();
        });
    });

    loadSessions().catch(() => {
        setHistoryStatus("Couldn't load chat history. Check the database connection and reload.");
        setChatStatus("Chat history is unavailable right now.");
    });
})();
