using Microsoft.AspNetCore.Mvc;
using AiChatWidget.Api.Models;
using AiChatWidget.Api.Data;
using AiChatWidget.Api.Services;

namespace AiChatWidget.Api.Controllers;

/// <summary>
/// Manages the RAG knowledge base.
///
/// All endpoints return 503 when Rag:Enabled = false in appsettings.json.
///
/// Endpoints:
///   GET  /api/rag/documents       — list all indexed documents
///   POST /api/rag/index           — index (or re-index) a document
///   DEL  /api/rag/documents/{id}  — remove a document
///   POST /api/rag/search          — test retrieval for a query
///   POST /api/rag/seed            — load the built-in sample data
/// </summary>
[ApiController]
[Route("api/rag")]
public class RagController : ControllerBase
{
    private readonly RagService _rag;
    private readonly SeedDataService _seed;
    private readonly IConfiguration _config;
    private readonly ILogger<RagController> _logger;

    public RagController(
        RagService rag,
        SeedDataService seed,
        IConfiguration config,
        ILogger<RagController> logger)
    {
        _rag = rag;
        _seed = seed;
        _config = config;
        _logger = logger;
    }

    private bool RagEnabled => _config.GetValue<bool>("Rag:Enabled", false);
    private IActionResult RagDisabledResult() =>
        StatusCode(503, new { error = "RAG is disabled. Set \"Rag:Enabled\": true in appsettings.json and restart." });

    /// <summary>List all indexed documents.</summary>
    [HttpGet("documents")]
    public async Task<IActionResult> ListDocuments()
    {
        if (!RagEnabled) return RagDisabledResult();
        var docs = await _rag.ListDocumentsAsync();
        return Ok(docs);
    }

    /// <summary>Index or re-index a document.</summary>
    [HttpPost("index")]
    public async Task<IActionResult> IndexDocument([FromBody] IndexRequest req)
    {
        if (!RagEnabled) return RagDisabledResult();
        if (string.IsNullOrWhiteSpace(req.DocumentId) || string.IsNullOrWhiteSpace(req.Content))
            return BadRequest(new { error = "documentId and content are required" });

        await _rag.IndexDocumentAsync(req.DocumentId, req.Title, req.Content);
        return Ok(new { success = true, documentId = req.DocumentId });
    }

    /// <summary>Delete all chunks for a document.</summary>
    [HttpDelete("documents/{documentId}")]
    public async Task<IActionResult> DeleteDocument(string documentId)
    {
        if (!RagEnabled) return RagDisabledResult();
        await _rag.DeleteDocumentChunksAsync(documentId);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Test retrieval — POST body: { "query": "how does billing work?", "topK": 3 }
    /// </summary>
    [HttpPost("search")]
    public async Task<IActionResult> Search([FromBody] SearchRequest req)
    {
        if (!RagEnabled) return RagDisabledResult();
        if (string.IsNullOrWhiteSpace(req.Query))
            return BadRequest(new { error = "query is required" });

        var results = await _rag.RetrieveAsync(req.Query, req.TopK);
        return Ok(new { query = req.Query, count = results.Count, results });
    }

    /// <summary>
    /// Seed the knowledge base with sample documents.
    /// Safe to re-run — existing docs are replaced, not duplicated.
    /// </summary>
    [HttpPost("seed")]
    public async Task<IActionResult> Seed()
    {
        if (!RagEnabled) return RagDisabledResult();
        var count = await _seed.SeedAsync();
        return Ok(new { success = true, documentsIndexed = count });
    }

    /// <summary>GET /api/rag/status — quick check of RAG state.</summary>
    [HttpGet("status")]
    public async Task<IActionResult> Status()
    {
        if (!RagEnabled)
            return Ok(new { enabled = false, message = "Set Rag:Enabled=true in appsettings.json to activate RAG." });

        var docs = await _rag.ListDocumentsAsync();
        var embedUrl = _config["Ollama:BaseUrl"] ?? "http://localhost:11434";
        var model = _config["Ollama:EmbedModel"] ?? "nomic-embed-text";

        return Ok(new
        {
            enabled = true,
            embedModel = model,
            ollamaUrl = embedUrl,
            documentsCount = docs.Count,
            totalChunks = docs.Sum(d => d.ChunkCount),
            topK = _config.GetValue<int>("Rag:TopK", 3),
            minScore = _config.GetValue<float>("Rag:MinScore", 0.30f),
            documents = docs
        });
    }
}

public class SearchRequest
{
    public string Query { get; set; } = "";
    public int TopK { get; set; } = 3;
}