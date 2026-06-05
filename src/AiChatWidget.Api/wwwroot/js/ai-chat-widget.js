/**
 * ai-chat-widget.js — Universal AI chat widget powered by Ollama
 * ─────────────────────────────────────────────────────────────
 * Drop one <script> tag on any page. Zero dependencies. Pure vanilla JS.
 *
 * Features:
 *   - Full session conversation memory
 *   - Lead capture form (triggered by intent detection on the server)
 *   - RAG source citations (shown when backend has RAG enabled)
 *   - Download conversation as .txt or .json
 *   - Configurable via data attributes
 *
 * USAGE:
 *   <script
 *     src="https://your-api.com/ai-chat-widget.js"
 *     data-api="https://your-api.com"
 *     data-title="Sales Assistant"
 *     data-color="#1a56db"
 *     data-welcome="Hi! How can I help you today?"
 *     data-quick='["Pricing","Book a demo","How it works"]'
 *     defer>
 *   </script>
 */
(function () {
    "use strict";

    // ── Config ───────────────────────────────────────────────────────────────
    const scriptTag = document.currentScript || document.querySelector("script[data-api]");
    const cfg = {
        api: (scriptTag?.dataset.api || "http://localhost:5000").replace(/\/$/, ""),
        title: scriptTag?.dataset.title || "AI Assistant",
        subtitle: scriptTag?.dataset.subtitle || "Typically replies instantly",
        color: scriptTag?.dataset.color || "#1a56db",
        logo: scriptTag?.dataset.logo || null,
        welcome: scriptTag?.dataset.welcome || "👋 Hi there! How can I help you today?",
        quick: JSON.parse(scriptTag?.dataset.quick || '["Tell me more","Pricing","Book a demo","Support"]'),
    };

    // ── State ────────────────────────────────────────────────────────────────
    let messages = [];   // { role, content }
    let sessionId = null;
    let leadCaptured = false;
    let isOpen = false;
    let isBusy = false;
    let startedAt = new Date();

    // ── CSS ──────────────────────────────────────────────────────────────────
    const injectStyles = () => {
        const s = document.createElement("style");
        s.textContent = `
      #acw-root *, #acw-root *::before, #acw-root *::after {
        box-sizing: border-box;
        font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
        margin: 0; padding: 0;
      }
      #acw-fab {
        position: fixed; bottom: 24px; right: 24px; z-index: 9998;
        width: 58px; height: 58px; border-radius: 50%;
        background: ${cfg.color}; border: none; cursor: pointer;
        box-shadow: 0 4px 20px rgba(0,0,0,.22);
        display: flex; align-items: center; justify-content: center;
        transition: transform .2s, box-shadow .2s;
      }
      #acw-fab:hover { transform: scale(1.08); box-shadow: 0 6px 28px rgba(0,0,0,.3); }
      #acw-fab svg   { width: 26px; height: 26px; fill: #fff; }
      #acw-badge {
        position: absolute; top: -3px; right: -3px; background: #ef4444;
        color: #fff; font-size: 11px; font-weight: 700; border-radius: 50%;
        width: 18px; height: 18px; display: none;
        align-items: center; justify-content: center; line-height: 1;
      }
      #acw-window {
        position: fixed; bottom: 92px; right: 24px; z-index: 9999;
        width: 380px; height: 580px; border-radius: 16px;
        background: #fff; box-shadow: 0 10px 40px rgba(0,0,0,.16);
        display: flex; flex-direction: column; overflow: hidden;
        transform: scale(.88) translateY(16px); opacity: 0;
        transform-origin: bottom right;
        transition: transform .25s cubic-bezier(.34,1.56,.64,1), opacity .2s;
        pointer-events: none;
      }
      #acw-window.acw-open { transform: scale(1) translateY(0); opacity: 1; pointer-events: all; }
      /* Header */
      #acw-header {
        background: ${cfg.color}; padding: 12px 14px;
        display: flex; align-items: center; gap: 10px; flex-shrink: 0;
      }
      #acw-avatar {
        width: 36px; height: 36px; border-radius: 50%;
        background: rgba(255,255,255,.2);
        display: flex; align-items: center; justify-content: center;
        overflow: hidden; flex-shrink: 0;
      }
      #acw-avatar img { width: 100%; height: 100%; object-fit: cover; }
      #acw-avatar svg { width: 20px; height: 20px; fill: #fff; }
      #acw-header-text { flex: 1; }
      #acw-header-text strong { color: #fff; font-size: 14px; display: block; }
      #acw-header-text span   { color: rgba(255,255,255,.8); font-size: 12px; }
      .acw-hbtn {
        background: none; border: none; cursor: pointer; padding: 5px;
        border-radius: 6px; color: rgba(255,255,255,.75);
        display: flex; align-items: center; transition: color .15s, background .15s;
      }
      .acw-hbtn:hover { color: #fff; background: rgba(255,255,255,.15); }
      .acw-hbtn svg   { width: 16px; height: 16px; fill: currentColor; }
      /* Messages */
      #acw-messages {
        flex: 1; overflow-y: auto; padding: 14px;
        display: flex; flex-direction: column; gap: 10px; scroll-behavior: smooth;
      }
      #acw-messages::-webkit-scrollbar       { width: 4px; }
      #acw-messages::-webkit-scrollbar-thumb { background: #d1d5db; border-radius: 2px; }
      .acw-msg { display: flex; gap: 8px; animation: acw-in .2s ease; }
      .acw-msg.acw-user { flex-direction: row-reverse; }
      @keyframes acw-in { from{opacity:0;transform:translateY(6px)} to{opacity:1;transform:none} }
      .acw-av {
        width: 28px; height: 28px; border-radius: 50%; flex-shrink: 0;
        display: flex; align-items: center; justify-content: center;
        font-size: 10px; font-weight: 700; margin-top: 2px;
      }
      .acw-msg.acw-bot  .acw-av { background: ${cfg.color}18; color: ${cfg.color}; }
      .acw-msg.acw-user .acw-av { background: #f3f4f6; color: #374151; }
      .acw-bubble {
        max-width: 80%; padding: 9px 13px; border-radius: 14px;
        font-size: 14px; line-height: 1.55; word-break: break-word;
      }
      .acw-msg.acw-bot  .acw-bubble { background: #f3f4f6; color: #1f2937; border-bottom-left-radius: 4px; }
      .acw-msg.acw-user .acw-bubble { background: ${cfg.color}; color: #fff; border-bottom-right-radius: 4px; }
      /* Sources (RAG citations) */
      .acw-sources {
        margin-top: 6px; display: flex; flex-wrap: wrap; gap: 4px;
      }
      .acw-source-tag {
        font-size: 11px; background: ${cfg.color}12; color: ${cfg.color};
        border: 1px solid ${cfg.color}30; border-radius: 10px;
        padding: 2px 8px; cursor: default;
      }
      .acw-source-tag[title] { cursor: help; }
      /* Typing */
      .acw-dots { display: flex; gap: 4px; padding: 3px 0; }
      .acw-dots span {
        width: 7px; height: 7px; border-radius: 50%; background: #9ca3af;
        animation: acw-bounce 1.2s infinite;
      }
      .acw-dots span:nth-child(2) { animation-delay: .2s; }
      .acw-dots span:nth-child(3) { animation-delay: .4s; }
      @keyframes acw-bounce { 0%,60%,100%{transform:translateY(0)} 30%{transform:translateY(-5px)} }
      /* Quick replies */
      #acw-quick { padding: 0 12px 8px; display: flex; gap: 6px; flex-wrap: wrap; flex-shrink: 0; }
      .acw-qbtn {
        background: #f9fafb; border: 1.5px solid #e5e7eb; color: #374151;
        font-size: 12px; padding: 5px 11px; border-radius: 20px; cursor: pointer;
        transition: all .15s; white-space: nowrap;
      }
      .acw-qbtn:hover { background: ${cfg.color}12; border-color: ${cfg.color}80; color: ${cfg.color}; }
      /* Footer / input */
      #acw-footer { padding: 10px 12px; border-top: 1px solid #f3f4f6; flex-shrink: 0; }
      #acw-form   { display: flex; gap: 8px; align-items: flex-end; }
      #acw-input {
        flex: 1; border: 1.5px solid #e5e7eb; border-radius: 10px;
        padding: 8px 12px; font-size: 14px; outline: none; resize: none;
        max-height: 96px; line-height: 1.4; transition: border-color .15s;
        font-family: inherit; color: #1f2937; background: #fff;
      }
      #acw-input:focus       { border-color: ${cfg.color}; }
      #acw-input::placeholder { color: #9ca3af; }
      #acw-send {
        width: 36px; height: 36px; border-radius: 10px; border: none;
        background: ${cfg.color}; cursor: pointer; flex-shrink: 0;
        display: flex; align-items: center; justify-content: center;
        transition: filter .15s, transform .1s;
      }
      #acw-send:hover   { filter: brightness(1.1); }
      #acw-send:active  { transform: scale(.92); }
      #acw-send:disabled { background: #d1d5db; cursor: default; }
      #acw-send svg { width: 17px; height: 17px; fill: #fff; }
      /* Lead form */
      #acw-lead-form {
        margin: 8px 14px 4px; padding: 14px; background: #f9fafb;
        border-radius: 12px; border: 1.5px solid #e5e7eb; animation: acw-in .2s ease;
      }
      #acw-lead-form p { font-size: 13px; color: #374151; margin-bottom: 10px; line-height: 1.4; }
      #acw-lead-form input {
        width: 100%; padding: 8px 10px; border: 1.5px solid #e5e7eb;
        border-radius: 8px; font-size: 13px; margin-bottom: 7px;
        outline: none; transition: border-color .15s; font-family: inherit; background: #fff;
      }
      #acw-lead-form input:focus { border-color: ${cfg.color}; }
      #acw-lead-submit {
        width: 100%; padding: 9px; background: ${cfg.color}; color: #fff;
        border: none; border-radius: 8px; font-size: 13px; font-weight: 600;
        cursor: pointer; transition: filter .15s;
      }
      #acw-lead-submit:hover { filter: brightness(1.1); }
      #acw-lead-form textarea {
        width: 100%; padding: 8px 10px; border: 1.5px solid #e5e7eb;
        border-radius: 8px; font-size: 13px; margin-bottom: 7px;
        outline: none; transition: border-color .15s; font-family: inherit;
        background: #fff; resize: none; line-height: 1.4;
      }
      #acw-lead-form textarea:focus { border-color: ${cfg.color}; }
      #acw-lead-skip {
        background: none; border: none; font-size: 12px; color: #9ca3af;
        cursor: pointer; width: 100%; margin-top: 5px; padding: 3px;
      }
      #acw-lead-skip:hover { color: #6b7280; }
      /* Download menu */
      #acw-dl-menu {
        position: absolute; bottom: 100%; right: 0; margin-bottom: 6px;
        background: #fff; border-radius: 10px; box-shadow: 0 4px 20px rgba(0,0,0,.14);
        border: 1px solid #e5e7eb; overflow: hidden; min-width: 150px;
        animation: acw-in .15s ease;
      }
      .acw-dl-opt {
        display: flex; align-items: center; gap: 8px; width: 100%;
        padding: 10px 14px; background: none; border: none; cursor: pointer;
        font-size: 13px; color: #374151; text-align: left; transition: background .1s;
      }
      .acw-dl-opt:hover { background: #f3f4f6; }
      .acw-dl-opt svg   { width: 14px; height: 14px; fill: #6b7280; flex-shrink: 0; }
      /* Branding */
      #acw-powered { text-align: center; padding: 5px 0 8px; font-size: 11px; color: #d1d5db; flex-shrink: 0; }
      @media (max-width: 420px) {
        #acw-window { width: calc(100vw - 12px); right: 6px; bottom: 76px; height: 520px; }
        #acw-fab    { right: 10px; bottom: 10px; }
      }
    `;
        document.head.appendChild(s);
    };

    // ── Build DOM ────────────────────────────────────────────────────────────
    const buildWidget = () => {
        injectStyles();

        const root = document.createElement("div");
        root.id = "acw-root";

        // FAB
        const fab = document.createElement("button");
        fab.id = "acw-fab";
        fab.setAttribute("aria-label", "Open chat");
        fab.innerHTML = `
      <svg id="acw-ico-chat"  viewBox="0 0 24 24"><path d="M20 2H4c-1.1 0-2 .9-2 2v18l4-4h14c1.1 0 2-.9 2-2V4c0-1.1-.9-2-2-2z"/></svg>
      <svg id="acw-ico-close" style="display:none" viewBox="0 0 24 24"><path d="M19 6.41L17.59 5 12 10.59 6.41 5 5 6.41 10.59 12 5 17.59 6.41 19 12 13.41 17.59 19 19 17.59 13.41 12z"/></svg>
      <div id="acw-badge"></div>
    `;
        fab.onclick = toggleWidget;

        // Window
        const win = document.createElement("div");
        win.id = "acw-window";
        win.setAttribute("role", "dialog");
        win.setAttribute("aria-label", cfg.title);

        const logoHTML = cfg.logo
            ? `<img src="${cfg.logo}" alt="Logo" />`
            : `<svg viewBox="0 0 24 24"><path d="M12 2C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm-2 15l-5-5 1.41-1.41L10 14.17l7.59-7.59L19 8l-9 9z"/></svg>`;

        win.innerHTML = `
      <div id="acw-header">
        <div id="acw-avatar">${logoHTML}</div>
        <div id="acw-header-text">
          <strong>${cfg.title}</strong>
          <span>${cfg.subtitle}</span>
        </div>
        <div style="position:relative">
          <button class="acw-hbtn" id="acw-dl-btn" aria-label="Download conversation" title="Download conversation">
            <svg viewBox="0 0 24 24"><path d="M19 9h-4V3H9v6H5l7 7 7-7zm-8 2V5h2v6h1.17L12 13.17 9.83 11H11zm-6 7h14v2H5v-2z"/></svg>
          </button>
        </div>
        <button class="acw-hbtn" id="acw-close-btn" aria-label="Close chat">
          <svg viewBox="0 0 24 24"><path d="M19 6.41L17.59 5 12 10.59 6.41 5 5 6.41 10.59 12 5 17.59 6.41 19 12 13.41 17.59 19 19 17.59 13.41 12z"/></svg>
        </button>
      </div>
      <div id="acw-messages" role="log" aria-live="polite"></div>
      <div id="acw-quick"></div>
      <div id="acw-footer">
        <div id="acw-form">
          <textarea id="acw-input" rows="1" placeholder="Type a message…" aria-label="Message"></textarea>
          <button id="acw-send" aria-label="Send">
            <svg viewBox="0 0 24 24"><path d="M2.01 21L23 12 2.01 3 2 10l15 2-15 2z"/></svg>
          </button>
        </div>
      </div>
      <div id="acw-powered">Powered by local AI · Your data stays private</div>
    `;

        root.appendChild(fab);
        root.appendChild(win);
        document.body.appendChild(root);

        // Wire up events
        win.querySelector("#acw-close-btn").onclick = toggleWidget;
        win.querySelector("#acw-dl-btn").onclick = toggleDownloadMenu;

        const input = win.querySelector("#acw-input");
        const sendBtn = win.querySelector("#acw-send");
        input.addEventListener("keydown", e => {
            if (e.key === "Enter" && !e.shiftKey) { e.preventDefault(); sendMessage(); }
        });
        input.addEventListener("input", () => {
            input.style.height = "auto";
            input.style.height = Math.min(input.scrollHeight, 96) + "px";
        });
        sendBtn.onclick = sendMessage;

        // Close download menu when clicking outside
        document.addEventListener("click", e => {
            if (!e.target.closest("#acw-dl-btn") && !e.target.closest("#acw-dl-menu")) {
                document.getElementById("acw-dl-menu")?.remove();
            }
        });

        renderQuickReplies();
        setTimeout(() => addBotMessage(cfg.welcome), 450);
        setTimeout(() => {
            const badge = document.getElementById("acw-badge");
            badge.textContent = "1";
            badge.style.display = "flex";
        }, 3500);
    };

    // ── Toggle open/close ─────────────────────────────────────────────────────
    const toggleWidget = () => {
        isOpen = !isOpen;
        document.getElementById("acw-window").classList.toggle("acw-open", isOpen);
        document.getElementById("acw-ico-chat").style.display = isOpen ? "none" : "block";
        document.getElementById("acw-ico-close").style.display = isOpen ? "block" : "none";
        if (isOpen) {
            document.getElementById("acw-badge").style.display = "none";
            setTimeout(() => document.getElementById("acw-input")?.focus(), 280);
        }
    };

    // ── Download conversation ─────────────────────────────────────────────────
    const toggleDownloadMenu = (e) => {
        e.stopPropagation();
        const existing = document.getElementById("acw-dl-menu");
        if (existing) { existing.remove(); return; }

        if (messages.length === 0) {
            alert("No conversation to download yet.");
            return;
        }

        const btnParent = document.getElementById("acw-dl-btn").parentElement;
        const menu = document.createElement("div");
        menu.id = "acw-dl-menu";
        menu.innerHTML = `
      <button class="acw-dl-opt" id="acw-dl-txt">
        <svg viewBox="0 0 24 24"><path d="M14 2H6c-1.1 0-2 .9-2 2v16c0 1.1.9 2 2 2h12c1.1 0 2-.9 2-2V8l-6-6zm-1 7V3.5L18.5 9H13zM8 13h8v1.5H8V13zm0 3h8v1.5H8V16zm0-6h3v1.5H8V10z"/></svg>
        Download as .txt
      </button>
      <button class="acw-dl-opt" id="acw-dl-json">
        <svg viewBox="0 0 24 24"><path d="M5 3h2v2H5v5a2 2 0 01-2 2 2 2 0 012 2v5h2v2H5c-1.1 0-2-.9-2-2v-4a2 2 0 00-2-2 2 2 0 002-2V5a2 2 0 012-2zm14 0c1.1 0 2 .9 2 2v4a2 2 0 002 2 2 2 0 00-2 2v4c0 1.1-.9 2-2 2h-2v-2h2v-5a2 2 0 012-2 2 2 0 01-2-2V5h-2V3h2z"/></svg>
        Download as .json
      </button>
    `;

        menu.querySelector("#acw-dl-txt").onclick = () => { downloadTxt(); menu.remove(); };
        menu.querySelector("#acw-dl-json").onclick = () => { downloadJson(); menu.remove(); };
        btnParent.appendChild(menu);
    };

    const downloadTxt = () => {
        const ts = new Date().toLocaleString();
        const lines = [
            `${cfg.title} — Conversation Export`,
            `Date: ${ts}`,
            "─".repeat(50),
            ""
        ];
        messages.forEach(m => {
            const label = m.role === "user" ? "You" : cfg.title;
            lines.push(`[${label}]`);
            lines.push(m.content);
            lines.push("");
        });
        triggerDownload(lines.join("\n"), `chat-${dateStamp()}.txt`, "text/plain");
    };

    const downloadJson = () => {
        const data = {
            title: cfg.title,
            exportedAt: new Date().toISOString(),
            sessionId,
            messages: messages.map(m => ({ role: m.role, content: m.content }))
        };
        triggerDownload(JSON.stringify(data, null, 2), `chat-${dateStamp()}.json`, "application/json");
    };

    const triggerDownload = (content, filename, mime) => {
        const blob = new Blob([content], { type: mime });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = filename;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    };

    const dateStamp = () => new Date().toISOString().slice(0, 10);

    // ── Render helpers ────────────────────────────────────────────────────────
    const addMessage = (role, html, sources) => {
        const area = document.getElementById("acw-messages");
        const isUser = role === "user";
        const wrap = document.createElement("div");
        wrap.className = `acw-msg acw-${role}`;

        let sourcesHTML = "";
        if (sources && sources.length > 0) {
            const tags = sources.map(s =>
                `<span class="acw-source-tag" title="${escapeAttr(s.content?.slice(0, 120) + '…')}">`
                + `📄 ${escapeHtml(s.title)} (${Math.round(s.score * 100)}%)</span>`
            ).join("");
            sourcesHTML = `<div class="acw-sources">${tags}</div>`;
        }

        wrap.innerHTML = `
      <div class="acw-av">${isUser ? "You" : "AI"}</div>
      <div>
        <div class="acw-bubble">${html}</div>
        ${sourcesHTML}
      </div>
    `;
        area.appendChild(wrap);
        area.scrollTop = area.scrollHeight;
    };

    const addBotMessage = (text, sources) => addMessage("bot", formatText(text), sources);
    const addUserMessage = text => addMessage("user", escapeHtml(text));

    const escapeHtml = t => t.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
    const escapeAttr = t => t.replace(/"/g, "&quot;").replace(/'/g, "&#39;");
    const formatText = t =>
        escapeHtml(t)
            .replace(/\*\*(.*?)\*\*/g, "<strong>$1</strong>")
            .replace(/\*(.*?)\*/g, "<em>$1</em>")
            .replace(/\n/g, "<br>");

    const showTyping = () => {
        const area = document.getElementById("acw-messages");
        const el = document.createElement("div");
        el.id = "acw-typing";
        el.className = "acw-msg acw-bot";
        el.innerHTML = `<div class="acw-av">AI</div><div><div class="acw-bubble"><div class="acw-dots"><span></span><span></span><span></span></div></div></div>`;
        area.appendChild(el);
        area.scrollTop = area.scrollHeight;
    };

    const hideTyping = () => document.getElementById("acw-typing")?.remove();

    const renderQuickReplies = () => {
        const c = document.getElementById("acw-quick");
        if (!c || !cfg.quick?.length) return;
        c.innerHTML = "";
        cfg.quick.forEach(label => {
            const btn = document.createElement("button");
            btn.className = "acw-qbtn";
            btn.textContent = label;
            btn.onclick = () => { c.innerHTML = ""; sendText(label); };
            c.appendChild(btn);
        });
    };

    // ── Send ──────────────────────────────────────────────────────────────────
    const sendMessage = () => {
        const input = document.getElementById("acw-input");
        const text = input.value.trim();
        if (!text || isBusy) return;
        input.value = "";
        input.style.height = "auto";
        document.getElementById("acw-quick").innerHTML = "";
        sendText(text);
    };

    const sendText = async (text) => {
        addUserMessage(text);
        messages.push({ role: "user", content: text });

        isBusy = true;
        document.getElementById("acw-send").disabled = true;
        showTyping();

        try {
            const res = await fetch(`${cfg.api}/api/chat`, {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ messages, sessionId, leadCaptured })
            });
            const data = await res.json();
            hideTyping();

            if (data.sessionId) sessionId = data.sessionId;

            const reply = data.reply || "Sorry, something went wrong. Please try again.";
            const sources = data.sources || [];

            messages.push({ role: "assistant", content: reply });
            addBotMessage(reply, sources);

            if (data.requestLeadCapture && !leadCaptured) {
                setTimeout(showLeadForm, 500);
            }
        } catch {
            hideTyping();
            addBotMessage("I'm having trouble connecting right now. Please try again shortly.");
            messages.pop();
        } finally {
            isBusy = false;
            document.getElementById("acw-send").disabled = false;
        }
    };

    // ── Lead capture form ─────────────────────────────────────────────────────
    const showLeadForm = () => {
        const area = document.getElementById("acw-messages");
        const form = document.createElement("div");
        form.id = "acw-lead-form";
        form.innerHTML = `
      <p>To send personalised information or arrange a call, I just need a few details:</p>
      <input id="acw-l-name"    type="text"  placeholder="Your name"        autocomplete="name" />
      <input id="acw-l-email"   type="email" placeholder="Work email *"     autocomplete="email" />
      <input id="acw-l-company" type="text"  placeholder="Company"          autocomplete="organization" />
      <input id="acw-l-phone"   type="tel"   placeholder="Phone number"     autocomplete="tel" />
      <textarea id="acw-l-notes" placeholder="Anything else we should know? (optional)" rows="2"></textarea>
      <button id="acw-lead-submit">Send me the info →</button>
      <button id="acw-lead-skip">Skip for now</button>
    `;
        form.querySelector("#acw-lead-submit").onclick = submitLead;
        form.querySelector("#acw-lead-skip").onclick = () => { form.remove(); leadCaptured = true; };
        area.appendChild(form);
        area.scrollTop = area.scrollHeight;
    };

    const submitLead = async () => {
        const name = document.getElementById("acw-l-name")?.value.trim();
        const email = document.getElementById("acw-l-email")?.value.trim();
        const company = document.getElementById("acw-l-company")?.value.trim();
        const phone = document.getElementById("acw-l-phone")?.value.trim();
        const message = document.getElementById("acw-l-notes")?.value.trim();
        if (!email) { document.getElementById("acw-l-email").style.borderColor = "#ef4444"; return; }

        leadCaptured = true;
        document.getElementById("acw-lead-form")?.remove();

        try {
            await fetch(`${cfg.api}/api/lead`, {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ name, email, company, phone, message, sessionId })
            });
        } catch { /* silent */ }

        addBotMessage(
            `Thanks **${name || "there"}**! We'll be in touch at ${email}.\n\nIs there anything else I can help with?`
        );
    };

    // ── Boot ──────────────────────────────────────────────────────────────────
    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", buildWidget);
    } else {
        buildWidget();
    }

})();