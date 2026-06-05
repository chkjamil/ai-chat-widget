namespace AiChatWidget.Api.Models;

// ── Chat ─────────────────────────────────────────────────────────────────────

public record ChatMessage(string Role, string Content);

public class ChatRequest
{
    public List<ChatMessage> Messages     { get; set; } = [];
    public string?           SessionId    { get; set; }
    public bool              LeadCaptured { get; set; }
}

public class ChatResponse
{
    public string  Reply              { get; set; } = "";
    public string  SessionId          { get; set; } = "";
    public bool    RequestLeadCapture { get; set; }

    /// <summary>Chunks used for this reply (only populated when RAG is enabled).</summary>
    public List<RetrievedChunk> Sources { get; set; } = [];
}

// ── Lead ──────────────────────────────────────────────────────────────────────

public class LeadRequest
{
    public string? Name      { get; set; }
    public string  Email     { get; set; } = "";
    public string? Company   { get; set; }
    public string? Phone     { get; set; }
    public string? Message   { get; set; }
    public string? SessionId { get; set; }
}

public class LeadRecord : LeadRequest
{
    public int      Id          { get; set; }
    public DateTime CapturedAt  { get; set; }
    public bool     IsContacted { get; set; }
}

// ── RAG ───────────────────────────────────────────────────────────────────────

public class RetrievedChunk
{
    public string DocumentId { get; set; } = "";
    public string Title      { get; set; } = "";
    public string Content    { get; set; } = "";

    /// <summary>Cosine similarity score 0-1. Higher = more relevant.</summary>
    public float  Score      { get; set; }
}

public class DocumentSummary
{
    public string   DocumentId  { get; set; } = "";
    public string   Title       { get; set; } = "";
    public int      ChunkCount  { get; set; }
    public DateTime LastIndexed { get; set; }
}

public class IndexRequest
{
    public string DocumentId { get; set; } = "";
    public string Title      { get; set; } = "";
    public string Content    { get; set; } = "";
}
