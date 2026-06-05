# 🤖 AiChatWidget

> **A fully on-premises AI chat widget for any website — powered by [Ollama](https://ollama.com), built with .NET 8.**  
> One script tag. No SaaS fees. No cloud. Your data never leaves your server.

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square&logo=dotnet)
![Ollama](https://img.shields.io/badge/Ollama-llama3.1%20%2B%20nomic--embed-black?style=flat-square)
![SQL Server](https://img.shields.io/badge/SQL_Server-any_edition-CC2927?style=flat-square&logo=microsoftsqlserver)
![License](https://img.shields.io/badge/license-MIT-green?style=flat-square)

---

## Why I Built This

Most AI chat widgets phone home to OpenAI, Anthropic, or some SaaS platform. That means your customers' conversations leave your network, you pay per-token forever, and you're locked in.

This project proves you don't need any of that. A modest server, a free model, and this codebase is all you need to put a smart, context-aware AI assistant on your website — one that knows your business inside-out and captures leads directly into your own database.

**No API keys. No subscriptions. No data leaving your premises.**

---

## Two Modes, One Toggle

This project ships with two operating modes controlled by a **single config flag**:

| | Plain Mode | RAG Mode |
|---|---|---|
| **How it knows your business** | Static text in `appsettings.json` | Your actual documents, chunked & embedded |
| **Models needed** | `llama3.2:3b` only | `llama3.2:3b` + `nomic-embed-text` |
| **Best for** | Getting started quickly | Accurate answers from rich documentation |
| **Setup time** | 5 minutes | ~20 minutes (index your docs) |
| **Shows source citations** | No | Yes — each reply links to source chunks |

Switch between them with one line in `appsettings.json`:

```json
"Rag": { "Enabled": false }   // ← Plain mode
"Rag": { "Enabled": true  }   // ← RAG mode
```

Restart the app. That's it.

---

## What It Does

```
Website Visitor
      │
      ▼
ai-chat-widget.js        (vanilla JS, zero dependencies)
      │  POST /api/chat
      ▼
ASP.NET Core API         (your on-prem server, Nginx + SSL)
      │
      ├──[Plain mode]──► System prompt from appsettings.json
      │
      └──[RAG mode]────► nomic-embed-text embeds the question
                              │
                         KnowledgeChunks (SQL Server)
                              │  cosine similarity search
                         Top-3 relevant chunks
                              │
                         Injected into system prompt
                              │
                         llama3.2:3b generates grounded reply
                              │
      ┌──────────────────────┘
      │
      ▼
SQL Server
  ├── ChatLeads          (captured lead contact info)
  └── KnowledgeChunks    (embedded doc chunks, RAG mode only)
```

**Features at a glance:**
- 💬 **Conversation memory** — full session history sent each turn, bot remembers context
- 📋 **Lead capture** — detects buying intent, shows a contact form, saves to MSSQL
- 📄 **RAG with citations** — replies link to the source document chunks used
- ⬇️  **Download conversation** — export as `.txt` or `.json` from the widget header
- ⚙️  **Zero-code config** — persona, knowledge base, colours via `appsettings.json`
- 🌐 **Single script tag** — embed on any website, any stack, any CMS
- 🛡️  **Private by design** — Ollama never exposed; only the API is public-facing

---

## Table of Contents

1. [Prerequisites](#1-prerequisites)
2. [Project Structure](#2-project-structure)
3. [Installing Ollama & Models](#3-installing-ollama--models)
4. [Quick Start (Plain Mode)](#4-quick-start-plain-mode)
5. [Enabling RAG Mode](#5-enabling-rag-mode)
6. [Plain vs RAG — What's the Difference?](#6-plain-vs-rag--whats-the-difference)
7. [Customising Your Bot](#7-customising-your-bot)
8. [Embedding on Your Website](#8-embedding-on-your-website)
9. [Exposing with Nginx](#9-exposing-with-nginx)
10. [Deploying as a Windows Service](#10-deploying-as-a-windows-service)
11. [API Reference](#11-api-reference)
12. [How It Works — A Tutorial](#12-how-it-works--a-tutorial)
13. [Security Checklist](#13-security-checklist)

---

## 1. Prerequisites

| Requirement | Version | Notes |
|-------------|---------|-------|
| [.NET SDK](https://dotnet.microsoft.com/download) | 8.0+ | Build and run the API |
| [Ollama](https://ollama.com/download) | Latest | Local LLM inference engine |
| SQL Server | Any edition | Express works for dev; Standard+ for production |
| Nginx | Any | Production reverse proxy + SSL (Linux) |

---

## 2. Project Structure

```
AiChatWidget.sln
└── src/
    └── AiChatWidget.Api/
        ├── Controllers/
        │   ├── ChatController.cs     ← /api/chat, /api/lead, /api/leads
        │   └── RagController.cs      ← /api/rag/* (index, search, seed, status)
        ├── Data/
        │   └── SeedDataService.cs    ← 8 sample documents for the demo
        ├── Models/
        │   └── Models.cs             ← All request/response types
        ├── Services/
        │   ├── OllamaService.cs      ← LLM proxy, prompt builder, RAG injection
        │   ├── EmbeddingService.cs   ← nomic-embed-text via Ollama, cosine similarity
        │   ├── RagService.cs         ← chunk, embed, store, retrieve knowledge docs
        │   └── LeadService.cs        ← MSSQL lead persistence
        ├── wwwroot/
        │   ├── js/ai-chat-widget.js  ← Embeddable widget (vanilla JS, no deps)
        │   └── index.html            ← Widget page (same-origin, no CORS)
        │   └── novasuite.html        ← Demo page (same-origin, no CORS)
        ├── Program.cs                ← DI wiring, conditional RAG registration
        ├── appsettings.json          ← ALL configuration lives here
        └── appsettings.Development.json
```

---

## 3. Installing Ollama & Models

### Install Ollama

**Linux:**
```bash
curl -fsSL https://ollama.com/install.sh | sh
```

**macOS:**
```bash
brew install ollama
```

**Windows:**  
Download the installer from [ollama.com/download](https://ollama.com/download)

### Start Ollama

```bash
ollama serve
# Ollama is now listening on http://localhost:11434
```

On Linux you can run it as a systemd service instead:
```bash
sudo systemctl enable ollama
sudo systemctl start ollama
```

### Pull the required models

**Plain mode — one model:**
```bash
ollama pull llama3.2:3b
# ~2 GB download, uses ~5 GB VRAM at runtime
```

**RAG mode — two models:**
```bash
ollama pull llama3.2:3b        # The language model (chat)
ollama pull nomic-embed-text   # The embedding model (~270 MB, <1 GB VRAM)
```

Both models together use approximately **6 GB VRAM**, well within a 16 GB GPU.

**Verify both are available:**
```bash
ollama list
# Should show: llama3.2:3b and nomic-embed-text
```

---

## 4. Quick Start (Plain Mode)

No embedding model needed. The bot answers from static text in `appsettings.json`.

```bash
# 1. Clone the repo
git clone https://github.com/chkjamil/ai-chat-widget.git
cd ai-chat-widget

# 2. Edit the connection string in appsettings.json
#    src/AiChatWidget.Api/appsettings.json
#    "DefaultConnection": "Server=YOUR_SERVER;Database=AiChatWidget;..."

# 3. Confirm RAG is off (it is by default)
#    "Rag": { "Enabled": false }

# 4. Run
cd src/AiChatWidget.Api
dotnet run

# 5. Open the demo
# https://localhost:54036/index.html
```

The `ChatLeads` table is created in SQL Server automatically on first run.

> **Try asking the demo bot:** "What does NovaSuite do?", "How much does it cost?", "Can I book a demo?"

---

## 5. Enabling RAG Mode

RAG lets the bot search your actual documents at query time instead of relying on a short static summary. Answers are more accurate and each reply shows which document chunk it came from.

### Step 1 — Pull the embedding model (if not done already)

```bash
ollama pull nomic-embed-text
```

### Step 2 — Enable RAG in `appsettings.json`

```json
"Rag": {
  "Enabled":         true,
  "TopK":            3,
  "MinScore":        0.30,
  "ChunkSize":       400,
  "ChunkOverlap":    80,
  "AutoSeedOnEmpty": true
}
```

Setting `AutoSeedOnEmpty: true` automatically loads the 8 sample documents on first startup if the knowledge base is empty.

### Step 3 — Restart the app

```bash
dotnet run
# You should see: "AiChatWidget started — RAG mode (nomic-embed-text + llama3.2:3b)"
```

### Step 4 — Verify the knowledge base was seeded

```
GET https://localhost:54036/api/rag/status
```

Expected response:
```json
{
  "enabled": true,
  "documentsCount": 8,
  "totalChunks": 47,
  "embedModel": "nomic-embed-text"
}
```

### Step 5 — Test retrieval (optional but recommended)

```
POST https://localhost:54036/api/rag/search
Content-Type: application/json

{ "query": "how much does the professional plan cost?", "topK": 3 }
```

This lets you tune `MinScore` and `ChunkSize` before going live. Scores above `0.5` are excellent; `0.3–0.5` are relevant; below `0.3` are filtered out.

### Loading your own documents

Replace the sample data with your real content by calling the index endpoint:

```bash
curl -X POST https://localhost:54036/api/rag/index \
  -H "Content-Type: application/json" \
  -d '{
    "documentId": "my-pricing-page",
    "title": "Pricing & Plans",
    "content": "... your full document text here ..."
  }'
```

Or modify `SeedDataService.cs` to load from files, a database, or any other source.

---

## 6. Plain vs RAG — What's the Difference?

Understanding the difference helps you decide which mode is right for your situation.

### Plain Mode

The bot's knowledge comes entirely from the `KnowledgeBase` sections in `appsettings.json`:

```
System prompt
├── "You are Nova, assistant for NovaSuite..."
├── "## About: NovaSuite is an on-premises..."   ← static text, always included
├── "## Pricing: Perpetual licences from..."     ← static text, always included
└── "## Support: Email support@..."              ← static text, always included
```

The entire knowledge base is sent to the model on every message. This is simple and fast, but:
- Knowledge is limited to what fits in the context window
- All sections are included whether relevant or not
- Updating knowledge means editing a config file and restarting

### RAG Mode

The bot's knowledge is stored as embedded document chunks in SQL Server. On each message:

```
User: "What's the SLA for a critical issue on the Professional plan?"
            │
            ▼
nomic-embed-text embeds the question → [0.12, -0.87, 0.34, ...]
            │
            ▼
Compare against all stored chunk vectors (cosine similarity)
            │
            ▼
Top 3 matches retrieved:
  ├── support-policy / chunk 2   (score: 0.81) ← "P1: 4 business hours..."
  ├── pricing-plans  / chunk 1   (score: 0.63) ← "Professional plan: $22,000..."
  └── faq            / chunk 4   (score: 0.41) ← "Q: What payment methods..."
            │
            ▼
System prompt:
├── "You are Nova..."
└── "[Source 1: Support Policy (81%)] P1 (Critical): 4 business hours..."
    "[Source 2: Pricing & Plans (63%)] Professional plan includes phone support..."
            │
            ▼
llama3.2:3b answers with grounded, specific information
```

RAG is better when you have more content than fits in a system prompt, need accurate answers from detailed docs, or want to show users which source the answer came from.

### Decision guide

| Situation | Recommended mode |
|-----------|-----------------|
| Just getting started | Plain |
| < 5 paragraphs of business info | Plain |
| Detailed product documentation (10+ pages) | RAG |
| Need citations / source transparency | RAG |
| Multiple support articles or FAQs | RAG |
| Air-gap with no GPU for embeddings | Plain |

---

## 7. Customising Your Bot

All configuration lives in `appsettings.json`. No code changes required.

### Bot identity and tone

```json
"ChatWidget": {
  "BusinessName":  "Your Company Name",
  "BusinessType":  "describe what your company does",
  "AssistantName": "Choose a name for your bot",
  "PrimaryGoal":   "what you want the bot to help visitors with",
  "Tone":          "friendly, professional and concise",
  "MaxReplyWords": "120"
}
```

### Lead triggers

Words that cause the widget to show the contact form:

```json
"LeadTriggers": ["demo", "trial", "pricing", "buy", "schedule", "contact"]
```

### Knowledge base (Plain mode)

```json
"KnowledgeBase": {
  "Products":        "Describe your products here...",
  "Pricing":         "Your pricing information...",
  "Support":         "How customers get help...",
  "Implementation":  "Onboarding process...",
  "Security":        "Security and compliance details..."
}
```

Add or remove sections freely. Each section becomes a heading in the system prompt.

> **Tip:** Write knowledge base entries as you would an internal FAQ. The more specific the text, the more accurate the bot's answers.

### Ollama model settings

```json
"Ollama": {
  "BaseUrl":       "http://localhost:11434",
  "Model":         "llama3.2:3b",
  "EmbedModel":    "nomic-embed-text",
  "Temperature":   "0.4",
  "ContextWindow": "4096"
}
```

Lower `Temperature` (0.1–0.3) = more factual and consistent. Higher (0.6–0.8) = more creative and varied.

---

## 8. Embedding on Your Website

Paste this before `</body>` on any page:

```html
<script
  src="https://your-api.com/ai-chat-widget.js"
  data-api="https://your-api.com"
  data-title="Sales Assistant"
  data-subtitle="Ask us anything"
  data-color="#1a56db"
  data-logo="https://your-site.com/logo.png"
  data-welcome="Hi! How can I help you today?"
  data-quick='["Pricing","Book a demo","How it works","Support"]'
  defer>
</script>
```

### Attribute reference

| Attribute       | Required | Default                | Description                       |
|-----------------|----------|------------------------|-----------------------------------|
| `data-api`      | ✅        | —                      | Your backend base URL             |
| `data-title`    |          | `"AI Assistant"`       | Widget header title               |
| `data-subtitle` |          | `"Replies instantly"`  | Header subtext                    |
| `data-color`    |          | `"#1a56db"`            | Primary hex colour                |
| `data-logo`     |          | —                      | URL to your logo image            |
| `data-welcome`  |          | `"👋 Hi there!"`       | First bot message                 |
| `data-quick`    |          | `["Tell me more",…]`   | JSON array of quick-reply buttons |

### Download conversation

The widget includes a ⬇ button in the header. Visitors can download the conversation as:
- **`.txt`** — plain text, human-readable
- **`.json`** — structured data with full metadata

---

## 9. Exposing with Nginx

Ollama stays on your private network — never exposed to the internet. Only the ASP.NET Core API is public-facing.

```nginx
server {
    listen 443 ssl http2;
    server_name api.yourwebsite.com;

    ssl_certificate     /etc/letsencrypt/live/api.yourwebsite.com/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/api.yourwebsite.com/privkey.pem;
    ssl_protocols TLSv1.2 TLSv1.3;

    # Rate limiting — add to http{} block in nginx.conf:
    # limit_req_zone $binary_remote_addr zone=chat:10m rate=5r/s;
    location /api/ {
        limit_req zone=chat burst=10 nodelay;
        proxy_pass         http://127.0.0.1:54036;
        proxy_http_version 1.1;
        proxy_set_header   Host              $host;
        proxy_set_header   X-Forwarded-For   $proxy_add_x_forwarded_for;
        proxy_set_header   X-Forwarded-Proto $scheme;
        proxy_read_timeout 130s;
    }

    # Serve the widget JS
    location ~* \.(js|html)$ {
        proxy_pass http://127.0.0.1:54036;
    }
}

server {
    listen 80;
    server_name api.yourwebsite.com;
    return 301 https://$host$request_uri;
}
```

Free SSL certificate:
```bash
sudo apt install certbot python3-certbot-nginx
sudo certbot --nginx -d api.yourwebsite.com
```

---

## 10. Deploying as a Windows Service

```bash
# Publish a self-contained executable
dotnet publish -c Release -r win-x64 --self-contained -o C:\Services\AiChatWidget

# Install as a Windows Service
sc create AiChatWidget binPath="C:\Services\AiChatWidget\AiChatWidget.Api.exe"
sc description AiChatWidget "AI Chat Widget API"
sc start AiChatWidget
```

Set environment for production:
```bash
# In the service's environment or a .env file alongside the exe:
ASPNETCORE_ENVIRONMENT=Production
```

> **Tip:** Create a dedicated Windows service account with only the SQL Server permissions it needs (`db_datareader`, `db_datawriter`, `db_ddladmin` on the `AiChatWidget` database).

---

## 11. API Reference

### Chat

#### `POST /api/chat`
Send a message, get an AI reply.

**Request:**
```json
{
  "messages": [
    { "role": "user",      "content": "What does your software do?" },
    { "role": "assistant", "content": "NovaSuite is a business management platform..." },
    { "role": "user",      "content": "How much does the Professional plan cost?" }
  ],
  "sessionId": "abc123",
  "leadCaptured": false
}
```

**Response:**
```json
{
  "reply":              "The Professional plan starts at $22,000...",
  "sessionId":          "abc123",
  "requestLeadCapture": true,
  "sources": [
    {
      "documentId": "pricing-plans",
      "title":      "Pricing & Plans",
      "content":    "PROFESSIONAL PLAN — from $22,000...",
      "score":      0.84
    }
  ]
}
```

`sources` is an empty array in Plain mode. `requestLeadCapture: true` signals the widget to show the contact form.

---

#### `POST /api/lead`
Save a captured lead.

```json
{ "name": "Jane Smith", "email": "jane@company.com", "company": "Acme Ltd", "sessionId": "abc123" }
```

#### `GET /api/leads?limit=50&uncontactedOnly=true`
List captured leads. **Protect in production** — add IP allowlist or API key auth.

#### `PATCH /api/leads/{id}/contacted`
Mark a lead as contacted.

#### `GET /api/health`
Liveness check: `{ "status": "healthy", "utc": "2025-01-01T12:00:00Z" }`

---

### RAG Knowledge Base

#### `GET /api/rag/status`
Shows whether RAG is enabled, how many documents and chunks are indexed, and current model settings.

#### `GET /api/rag/documents`
Lists all indexed documents with chunk counts and last-indexed timestamps.

#### `POST /api/rag/index`
Index or re-index a document. Re-indexing the same `documentId` replaces all previous chunks.

```json
{
  "documentId": "support-policy",
  "title":      "Support Policy & SLAs",
  "content":    "Full document text here — as long as you need..."
}
```

#### `DELETE /api/rag/documents/{documentId}`
Remove all chunks for a document.

#### `POST /api/rag/search`
Test retrieval for a query. Useful for tuning `MinScore` and `ChunkSize`.

```json
{ "query": "what is the SLA for critical issues?", "topK": 3 }
```

#### `POST /api/rag/seed`
Load the 8 built-in sample documents. Safe to call multiple times.

---

## 12. How It Works — A Tutorial

### Every chat message, step by step

**Step 1 — Widget sends the full conversation**

Every turn, the widget sends the entire `messages[]` array to the backend:

```javascript
fetch('/api/chat', {
  body: JSON.stringify({ messages, sessionId, leadCaptured })
})
```

Ollama is stateless — it has no memory between calls. So we re-send the entire history each turn. This is the standard LLM memory pattern (the same approach used by OpenAI's API). The `num_ctx: 4096` setting controls how much history fits before older messages are trimmed.

---

**Step 2 — Plain mode: build a static system prompt**

`OllamaService.BuildSystemPrompt()` assembles a prompt from `appsettings.json`:

```
You are Nova, an AI assistant for NovaSuite — an on-premises software company.

KNOWLEDGE BASE:
## About
NovaSuite is a business management platform...

## Pricing
Perpetual licences from $8,500...
```

This is prepended to every conversation. The model always has your business context.

---

**Step 3 — RAG mode: retrieve before generating**

When `Rag:Enabled = true`, before building the prompt, `OllamaService` asks `RagService` for relevant chunks:

```csharp
// 1. Embed the user's latest message
var queryVector = await _embedder.EmbedAsync(userMessage);

// 2. Score every stored chunk via cosine similarity
var scores = chunks.Select(c =>
    EmbeddingService.CosineSimilarity(queryVector, c.Vector));

// 3. Return top-K above MinScore threshold
```

The top-3 chunks replace the static KB block in the system prompt:

```
KNOWLEDGE BASE:
[Source 1: Pricing & Plans (84%)] PROFESSIONAL PLAN — from $22,000...
[Source 2: Support Policy (71%)]  P1 (Critical): 4 business hours...
[Source 3: FAQ (52%)]             Q: Is there a free trial?...
```

The model now answers from your real documentation, not a paragraph summary.

---

**Step 4 — Ollama generates the reply**

The full payload — system prompt + conversation history — is POSTed to:
```
http://localhost:11434/api/chat
```

Everything runs on your local GPU. Nothing leaves the server.

---

**Step 5 — Lead intent detection**

After receiving the reply, the service checks the user's last message against `LeadTriggers`:

```csharp
requestLead = triggers.Any(t =>
    lastMessage.Contains(t, StringComparison.OrdinalIgnoreCase));
```

If matched, `requestLeadCapture: true` is sent back to the widget, which shows the contact form automatically.

---

**Step 6 — Lead saved to SQL Server**

When the visitor submits their details, the widget POSTs to `/api/lead`. `LeadService` writes to the `ChatLeads` table, which was auto-created via DDL check on startup.

---

**The RAG indexing pipeline (one-time setup)**

When you call `POST /api/rag/index` with a document:

```
Full document text (e.g. 2000 words)
          │
          ▼
SplitIntoChunks(chunkSize: 400, overlap: 80)
          │  Produces 6–7 chunks with 80-word overlap at boundaries
          ▼
For each chunk:
  "Pricing & Plans\n\n[chunk text]"
          │
          ▼
  nomic-embed-text → float[768] vector
          │
          ▼
  INSERT INTO KnowledgeChunks (DocumentId, Title, Content, Embedding)
  -- Embedding stored as JSON string: "[0.12, -0.87, 0.34, ...]"
```

Overlap between chunks ensures that a sentence split across two chunks is captured by at least one of them.

---

## 13. Security Checklist

Before going to production:

- [ ] Set `Cors:AllowedOrigins` to your real domain(s) only
- [ ] Set `ASPNETCORE_ENVIRONMENT=Production` on the server
- [ ] Add Nginx rate limiting (`limit_req_zone`) to prevent abuse
- [ ] Protect `/api/leads` with IP allowlist or API key middleware
- [ ] Use a dedicated SQL Server login — `db_datareader` + `db_datawriter` only
- [ ] Confirm Ollama binds to `localhost` only, never `0.0.0.0`
- [ ] Enable TLS 1.2+ only; disable older SSL/TLS versions in Nginx
- [ ] Set up uptime monitoring on `GET /api/health`
- [ ] Review Windows Defender / firewall rules on the server
- [ ] Never commit `appsettings.Production.json` to source control (it's in `.gitignore`)

---

## Contributing

Pull requests are welcome. For major changes please open an issue first.

1. Fork the repo
2. Create a feature branch (`git checkout -b feature/your-idea`)
3. Commit with a clear message (`git commit -m 'Add streaming responses'`)
4. Push and open a PR

Ideas for contributions: streaming responses, multi-language UI, admin dashboard for leads, file-based document ingestion for RAG, PostgreSQL support.

---

## License

MIT — do whatever you want with it. A ⭐ on GitHub is always appreciated.

---

## Acknowledgements

- [Ollama](https://ollama.com) — making local LLMs genuinely easy to run
- [Meta](https://ai.meta.com) — for open-sourcing the Llama family of models
- [Nomic AI](https://nomic.ai) — for `nomic-embed-text`, an excellent open embedding model
- The .NET team — for making ASP.NET Core a joy to work with
