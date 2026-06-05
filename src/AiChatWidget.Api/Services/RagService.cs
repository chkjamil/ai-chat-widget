using System.Text.Json;
using Microsoft.Data.SqlClient;
using AiChatWidget.Api.Models;

namespace AiChatWidget.Api.Services;

/// <summary>
/// Retrieval-Augmented Generation (RAG) service.
///
/// HOW IT WORKS:
///   1. At startup (or on demand), knowledge documents are split into chunks
///      and each chunk is embedded into a float[] vector via nomic-embed-text.
///   2. Vectors are stored as JSON strings in the KnowledgeChunks SQL table.
///   3. At query time, the user's question is embedded and compared to every
///      stored chunk using cosine similarity (computed in .NET, not SQL).
///   4. The top-K most relevant chunks are returned and injected into the
///      LLM system prompt before the model generates its reply.
///
/// WHY SQL SERVER (not a vector DB)?
///   - Zero extra infrastructure — works with your existing MSSQL instance
///   - Perfectly adequate for knowledge bases up to ~50,000 chunks
///   - Keeps the entire stack on-prem with no new moving parts
///
/// FOR LARGER SCALE:
///   Replace the in-memory similarity loop with pgvector (Postgres),
///   Qdrant, or Milvus if you need sub-millisecond retrieval over millions
///   of vectors.
/// </summary>
public class RagService
{
    private readonly string                 _connStr;
    private readonly EmbeddingService       _embedder;
    private readonly IConfiguration        _config;
    private readonly ILogger<RagService>   _logger;

    // In-memory cache: loaded once, refreshed when chunks change
    private List<KnowledgeChunk> _cache = [];
    private DateTime             _cacheLoadedAt = DateTime.MinValue;
    private readonly TimeSpan    _cacheTtl = TimeSpan.FromMinutes(10);
    private readonly SemaphoreSlim _cacheLock = new(1, 1);

    public RagService(
        IConfiguration config,
        EmbeddingService embedder,
        ILogger<RagService> logger)
    {
        _connStr  = config.GetConnectionString("DefaultConnection")
                    ?? throw new InvalidOperationException("DefaultConnection missing");
        _embedder = embedder;
        _config   = config;
        _logger   = logger;
    }

    // ── Schema ────────────────────────────────────────────────────────────────
    public async Task EnsureSchemaAsync()
    {
        const string ddl = """
            IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'KnowledgeChunks')
            CREATE TABLE KnowledgeChunks (
                Id          INT IDENTITY(1,1) PRIMARY KEY,
                DocumentId  NVARCHAR(200) NOT NULL,   -- logical document name
                ChunkIndex  INT           NOT NULL,   -- position within document
                Title       NVARCHAR(500) NOT NULL,
                Content     NVARCHAR(MAX) NOT NULL,
                Embedding   NVARCHAR(MAX) NOT NULL,   -- JSON float array
                CreatedAt   DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
                INDEX IX_KnowledgeChunks_DocId (DocumentId)
            );
            """;

        await using var conn = new SqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(ddl, conn);
        await cmd.ExecuteNonQueryAsync();
        _logger.LogInformation("KnowledgeChunks schema verified.");
    }

    // ── Index a document ──────────────────────────────────────────────────────
    /// <summary>
    /// Splits a document into chunks, embeds each one, and upserts into SQL.
    /// Re-indexing the same documentId replaces all previous chunks for it.
    /// </summary>
    public async Task IndexDocumentAsync(string documentId, string title, string content)
    {
        var chunkSize    = _config.GetValue<int>("Rag:ChunkSize",    400);
        var chunkOverlap = _config.GetValue<int>("Rag:ChunkOverlap", 80);

        var chunks = SplitIntoChunks(content, chunkSize, chunkOverlap);

        _logger.LogInformation("Indexing '{DocId}' → {Count} chunks", documentId, chunks.Count);

        // Delete existing chunks for this document
        await DeleteDocumentChunksAsync(documentId);

        await using var conn = new SqlConnection(_connStr);
        await conn.OpenAsync();

        for (int i = 0; i < chunks.Count; i++)
        {
            var chunkText = chunks[i];
            var textToEmbed = $"{title}\n\n{chunkText}";   // prepend title for better retrieval

            var vector = await _embedder.EmbedAsync(textToEmbed);
            if (vector is null)
            {
                _logger.LogWarning("Skipping chunk {I} of '{DocId}' — embedding failed", i, documentId);
                continue;
            }

            var embJson = JsonSerializer.Serialize(vector);

            const string sql = """
                INSERT INTO KnowledgeChunks (DocumentId, ChunkIndex, Title, Content, Embedding)
                VALUES (@DocId, @Idx, @Title, @Content, @Emb)
                """;

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@DocId",   documentId);
            cmd.Parameters.AddWithValue("@Idx",     i);
            cmd.Parameters.AddWithValue("@Title",   title);
            cmd.Parameters.AddWithValue("@Content", chunkText);
            cmd.Parameters.AddWithValue("@Emb",     embJson);
            await cmd.ExecuteNonQueryAsync();
        }

        // Invalidate cache
        _cacheLoadedAt = DateTime.MinValue;
        _logger.LogInformation("Indexed '{DocId}' successfully.", documentId);
    }

    // ── Retrieve top-K chunks for a query ─────────────────────────────────────
    /// <summary>
    /// Embeds the query, scores every stored chunk, returns the top K.
    /// </summary>
    public async Task<List<RetrievedChunk>> RetrieveAsync(string query, int topK = 3)
    {
        var queryVector = await _embedder.EmbedAsync(query);
        if (queryVector is null) return [];

        var chunks = await GetCachedChunksAsync();
        if (chunks.Count == 0) return [];

        var minScore = _config.GetValue<float>("Rag:MinScore", 0.30f);

        var scored = chunks
            .Select(c => new RetrievedChunk
            {
                DocumentId = c.DocumentId,
                Title      = c.Title,
                Content    = c.Content,
                Score      = EmbeddingService.CosineSimilarity(queryVector, c.Vector)
            })
            .Where(r => r.Score >= minScore)
            .OrderByDescending(r => r.Score)
            .Take(topK)
            .ToList();

        _logger.LogDebug("RAG: query='{Q}' → {N} chunks above threshold {T}",
            query.Length > 50 ? query[..50] + "…" : query,
            scored.Count, minScore);

        return scored;
    }

    // ── List indexed documents ────────────────────────────────────────────────
    public async Task<List<DocumentSummary>> ListDocumentsAsync()
    {
        const string sql = """
            SELECT DocumentId, MIN(Title) AS Title,
                   COUNT(*) AS ChunkCount, MAX(CreatedAt) AS LastIndexed
            FROM KnowledgeChunks
            GROUP BY DocumentId
            ORDER BY MIN(Title)
            """;

        var results = new List<DocumentSummary>();
        await using var conn = new SqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        await using var rdr = await cmd.ExecuteReaderAsync();
        while (await rdr.ReadAsync())
        {
            results.Add(new DocumentSummary
            {
                DocumentId   = (string)rdr["DocumentId"],
                Title        = (string)rdr["Title"],
                ChunkCount   = (int)rdr["ChunkCount"],
                LastIndexed  = (DateTime)rdr["LastIndexed"]
            });
        }
        return results;
    }

    // ── Delete a document ─────────────────────────────────────────────────────
    public async Task DeleteDocumentChunksAsync(string documentId)
    {
        const string sql = "DELETE FROM KnowledgeChunks WHERE DocumentId = @DocId";
        await using var conn = new SqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@DocId", documentId);
        await cmd.ExecuteNonQueryAsync();
        _cacheLoadedAt = DateTime.MinValue;
    }

    // ── Cache ─────────────────────────────────────────────────────────────────
    private async Task<List<KnowledgeChunk>> GetCachedChunksAsync()
    {
        if (DateTime.UtcNow - _cacheLoadedAt < _cacheTtl)
            return _cache;

        await _cacheLock.WaitAsync();
        try
        {
            if (DateTime.UtcNow - _cacheLoadedAt < _cacheTtl)
                return _cache;

            _cache = await LoadAllChunksAsync();
            _cacheLoadedAt = DateTime.UtcNow;
            _logger.LogInformation("RAG cache refreshed — {Count} chunks loaded.", _cache.Count);
        }
        finally { _cacheLock.Release(); }

        return _cache;
    }

    private async Task<List<KnowledgeChunk>> LoadAllChunksAsync()
    {
        const string sql = "SELECT DocumentId, Title, Content, Embedding FROM KnowledgeChunks";
        var chunks = new List<KnowledgeChunk>();

        await using var conn = new SqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        await using var rdr = await cmd.ExecuteReaderAsync();
        while (await rdr.ReadAsync())
        {
            var embJson = (string)rdr["Embedding"];
            var vector  = JsonSerializer.Deserialize<float[]>(embJson) ?? [];
            chunks.Add(new KnowledgeChunk
            {
                DocumentId = (string)rdr["DocumentId"],
                Title      = (string)rdr["Title"],
                Content    = (string)rdr["Content"],
                Vector     = vector
            });
        }
        return chunks;
    }

    // ── Chunking algorithm ────────────────────────────────────────────────────
    /// <summary>
    /// Splits text into overlapping word-boundary chunks.
    /// Overlap preserves context at chunk boundaries so retrieval
    /// doesn't lose sentences that span two chunks.
    /// </summary>
    private static List<string> SplitIntoChunks(string text, int chunkSize, int overlap)
    {
        var words  = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var chunks = new List<string>();
        int i      = 0;

        while (i < words.Length)
        {
            var slice = words.Skip(i).Take(chunkSize);
            chunks.Add(string.Join(" ", slice));
            i += chunkSize - overlap;
            if (i >= words.Length) break;
        }
        return chunks;
    }

    // ── Internal models ───────────────────────────────────────────────────────
    private class KnowledgeChunk
    {
        public string  DocumentId { get; set; } = "";
        public string  Title      { get; set; } = "";
        public string  Content    { get; set; } = "";
        public float[] Vector     { get; set; } = [];
    }
}
