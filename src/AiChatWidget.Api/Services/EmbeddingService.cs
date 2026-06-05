using System.Net.Http.Json;
using System.Text.Json;

namespace AiChatWidget.Api.Services;

/// <summary>
/// Generates text embeddings using nomic-embed-text via Ollama.
/// Vectors are 768-dimensional floats stored as JSON in SQL Server.
///
/// Why nomic-embed-text?
///   - Free, local, no API key
///   - Excellent semantic understanding for retrieval tasks
///   - Small footprint (~270 MB), fits alongside llama3.1:8b in 16 GB VRAM
///
/// Pull the model before first use:  ollama pull nomic-embed-text
/// </summary>
public class EmbeddingService
{
    private readonly HttpClient                  _http;
    private readonly IConfiguration             _config;
    private readonly ILogger<EmbeddingService>  _logger;

    public EmbeddingService(HttpClient http, IConfiguration config, ILogger<EmbeddingService> logger)
    {
        _http   = http;
        _config = config;
        _logger = logger;
    }

    /// <summary>Embed a single piece of text. Returns null on failure.</summary>
    public async Task<float[]?> EmbedAsync(string text)
    {
        var ollamaUrl = _config["Ollama:BaseUrl"]       ?? "http://localhost:11434";
        var model     = _config["Ollama:EmbedModel"]    ?? "nomic-embed-text";

        var payload = new { model, prompt = text.Trim() };

        try
        {
            var response = await _http.PostAsJsonAsync($"{ollamaUrl}/api/embeddings", payload);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var doc  = JsonDocument.Parse(json);

            var vector = doc.RootElement
                            .GetProperty("embedding")
                            .EnumerateArray()
                            .Select(e => e.GetSingle())
                            .ToArray();

            return vector;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Embedding failed for text: {Preview}",
                text.Length > 60 ? text[..60] + "…" : text);
            return null;
        }
    }

    /// <summary>
    /// Cosine similarity between two equal-length vectors.
    /// Returns a value between -1 (opposite) and 1 (identical).
    /// </summary>
    public static float CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length)
            throw new ArgumentException("Vectors must be the same length");

        double dot  = 0, magA = 0, magB = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dot  += a[i] * b[i];
            magA += a[i] * a[i];
            magB += b[i] * b[i];
        }

        var denom = Math.Sqrt(magA) * Math.Sqrt(magB);
        return denom == 0 ? 0f : (float)(dot / denom);
    }
}
