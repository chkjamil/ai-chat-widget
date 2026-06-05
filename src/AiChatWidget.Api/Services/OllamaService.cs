using System.Net.Http.Json;
using System.Text.Json;
using AiChatWidget.Api.Models;

namespace AiChatWidget.Api.Services;

/// <summary>
/// Sends conversation history to a local Ollama instance and returns the reply.
///
/// RAG MODE (Rag:Enabled = true):
///   Before calling the LLM, retrieves the most semantically relevant knowledge
///   chunks for the user's latest message and injects them into the system prompt.
///   This grounds the model's answer in your actual documentation.
///
/// PLAIN MODE (Rag:Enabled = false):
///   Falls back to the static KnowledgeBase sections in appsettings.json.
///   No embedding model needed — works out of the box.
/// </summary>
public class OllamaService
{
    private readonly HttpClient              _http;
    private readonly IConfiguration         _config;
    private readonly RagService?             _rag;
    private readonly ILogger<OllamaService> _logger;

    // Inject RagService as optional — it will be null when RAG is disabled
    public OllamaService(
        HttpClient http,
        IConfiguration config,
        ILogger<OllamaService> logger,
        RagService? rag = null)
    {
        _http   = http;
        _config = config;
        _logger = logger;
        _rag    = rag;
    }

    public async Task<(string Reply, bool RequestLeadCapture, List<RetrievedChunk> Sources)> ChatAsync(
        List<ChatMessage> messages, bool leadAlreadyCaptured)
    {
        var ollamaUrl = _config["Ollama:BaseUrl"] ?? "http://localhost:11434";
        var model     = _config["Ollama:Model"]   ?? "llama3.2:3b";
        var ragEnabled = _config.GetValue<bool>("Rag:Enabled", false);

        // ── RAG: retrieve relevant context ───────────────────────────────────
        List<RetrievedChunk> sources = [];
        string? ragContext = null;

        if (ragEnabled && _rag is not null)
        {
            var lastUserMsg = messages.LastOrDefault(m => m.Role == "user")?.Content ?? "";
            if (!string.IsNullOrWhiteSpace(lastUserMsg))
            {
                var topK = _config.GetValue<int>("Rag:TopK", 3);
                sources = await _rag.RetrieveAsync(lastUserMsg, topK);

                if (sources.Count > 0)
                {
                    ragContext = string.Join("\n\n---\n\n",
                        sources.Select((c, i) =>
                            $"[Source {i + 1}: {c.Title} (relevance: {c.Score:P0})]\n{c.Content}"));

                    _logger.LogInformation(
                        "RAG: injected {N} chunks (top score: {Score:F3})",
                        sources.Count, sources[0].Score);
                }
                else
                {
                    _logger.LogDebug("RAG: no chunks above threshold for this query");
                }
            }
        }

        var systemPrompt = BuildSystemPrompt(ragContext);

        var payload = new
        {
            model,
            stream   = false,
            system   = systemPrompt,
            messages = messages.Select(m => new { role = m.Role, content = m.Content }),
            options  = new
            {
                temperature = double.Parse(_config["Ollama:Temperature"] ?? "0.4"),
                num_ctx     = int.Parse(_config["Ollama:ContextWindow"]  ?? "4096")
            }
        };

        HttpResponseMessage httpResponse;
        try
        {
            httpResponse = await _http.PostAsJsonAsync($"{ollamaUrl}/api/chat", payload);
            httpResponse.EnsureSuccessStatusCode();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ollama request failed for model {Model}", model);
            return ("I'm having trouble connecting right now. Please try again in a moment.", false, []);
        }

        var json  = await httpResponse.Content.ReadAsStringAsync();
        var doc   = JsonDocument.Parse(json);
        var reply = doc.RootElement
                       .GetProperty("message")
                       .GetProperty("content")
                       .GetString() ?? "";

        // ── Lead intent detection ────────────────────────────────────────────
        bool requestLead = false;
        if (!leadAlreadyCaptured)
        {
            var triggers    = _config.GetSection("ChatWidget:LeadTriggers").Get<string[]>() ?? DefaultLeadTriggers;
            var lastMessage = messages.LastOrDefault(m => m.Role == "user")?.Content ?? "";
            requestLead = triggers.Any(t => lastMessage.Contains(t, StringComparison.OrdinalIgnoreCase));
        }

        return (reply, requestLead, sources);
    }

    // ── Build system prompt ──────────────────────────────────────────────────
    private string BuildSystemPrompt(string? ragContext)
    {
        var widget = _config.GetSection("ChatWidget");

        var businessName  = widget["BusinessName"]  ?? "our company";
        var businessType  = widget["BusinessType"]  ?? "business";
        var assistantName = widget["AssistantName"] ?? "AI Assistant";
        var primaryGoal   = widget["PrimaryGoal"]   ?? "help visitors learn about our products and services";
        var tone          = widget["Tone"]           ?? "professional, friendly and concise";
        var maxWords      = widget["MaxReplyWords"]  ?? "100";

        // Knowledge block: RAG context takes priority over static KB
        string knowledgeBlock;
        if (ragContext is not null)
        {
            knowledgeBlock = $"""
                The following context was retrieved from the knowledge base.
                Base your answer on this information. If the context does not
                contain the answer, say so honestly.

                {ragContext}
                """;
        }
        else
        {
            var kbSections = widget.GetSection("KnowledgeBase").GetChildren()
                .Select(s => $"## {s.Key}\n{s.Value}")
                .ToList();

            knowledgeBlock = kbSections.Count > 0
                ? string.Join("\n\n", kbSections)
                : "Answer questions helpfully based on general knowledge about the business.";
        }

        return $"""
            You are {assistantName}, an AI assistant for {businessName} — a {businessType}.

            YOUR GOAL:
            {primaryGoal}

            TONE & STYLE:
            - Be {tone}
            - Keep replies under {maxWords} words unless the user asks for more detail
            - Use plain language; avoid jargon unless the user uses it first
            - Respond in the same language the user writes in
            - Use line breaks for readability; use **bold** for key points

            KNOWLEDGE BASE:
            {knowledgeBlock}

            LEAD CAPTURE:
            - When a user asks about pricing, demos, trials, or purchasing, answer their
              question and mention a team member can provide personalised details
            - The widget handles the contact form — never ask for details directly in chat

            BOUNDARIES:
            - If asked something outside your knowledge, say so honestly
            - Never invent specific facts (prices, dates, names) you do not know
            - Never discuss competitors negatively
            """;
    }

    private static readonly string[] DefaultLeadTriggers =
    [
        "demo", "trial", "pricing", "price", "quote", "cost", "purchase",
        "buy", "subscribe", "interested", "contact", "speak", "call",
        "schedule", "meeting", "sales", "plan", "package"
    ];
}
