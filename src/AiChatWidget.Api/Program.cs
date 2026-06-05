using AiChatWidget.Api.Data;
using AiChatWidget.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Services ──────────────────────────────────────────────────────────────────
builder.Services.AddControllers();

var ragEnabled = builder.Configuration.GetValue<bool>("Rag:Enabled", false);

// Named HttpClient for Ollama chat — generous timeout for LLM inference
builder.Services.AddHttpClient("OllamaClient", client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
});

// Named HttpClient for Ollama embeddings — separate pool, shorter timeout
builder.Services.AddHttpClient("EmbedClient", client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
});

// OllamaService — manually constructed so we can inject optional RagService
builder.Services.AddScoped<OllamaService>(sp =>
{
    var httpFactory = sp.GetRequiredService<IHttpClientFactory>();
    var http = httpFactory.CreateClient("OllamaClient");
    var config = sp.GetRequiredService<IConfiguration>();
    var logger = sp.GetRequiredService<ILogger<OllamaService>>();
    var rag = ragEnabled ? sp.GetService<RagService>() : null;
    return new OllamaService(http, config, logger, rag);
});

if (ragEnabled)
{
    // EmbeddingService — uses the named "EmbedClient" HttpClient
    builder.Services.AddSingleton<EmbeddingService>(sp =>
    {
        var httpFactory = sp.GetRequiredService<IHttpClientFactory>();
        var http = httpFactory.CreateClient("EmbedClient");
        var config = sp.GetRequiredService<IConfiguration>();
        var logger = sp.GetRequiredService<ILogger<EmbeddingService>>();
        return new EmbeddingService(http, config, logger);
    });

    // RagService — depends on EmbeddingService
    builder.Services.AddSingleton<RagService>(sp =>
    {
        var embedder = sp.GetRequiredService<EmbeddingService>();
        var config = sp.GetRequiredService<IConfiguration>();
        var logger = sp.GetRequiredService<ILogger<RagService>>();
        return new RagService(config, embedder, logger);
    });

    // SeedDataService — depends on RagService
    builder.Services.AddSingleton<SeedDataService>(sp =>
    {
        var rag = sp.GetRequiredService<RagService>();
        var logger = sp.GetRequiredService<ILogger<SeedDataService>>();
        return new SeedDataService(rag, logger);
    });
}
else
{
    // Null stubs so RagController resolves — it returns 503 when RAG is disabled
    builder.Services.AddSingleton<EmbeddingService>(_ => null!);
    builder.Services.AddSingleton<RagService>(_ => null!);
    builder.Services.AddSingleton<SeedDataService>(_ => null!);
}

builder.Services.AddSingleton<LeadService>();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("WidgetPolicy", policy =>
    {
        var origins = builder.Configuration
                             .GetSection("Cors:AllowedOrigins")
                             .Get<string[]>() ?? [];

        if (builder.Environment.IsDevelopment())
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        else
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
    });
});

// ── Pipeline ──────────────────────────────────────────────────────────────────
var app = builder.Build();

app.UseCors("WidgetPolicy");
app.UseDefaultFiles(new DefaultFilesOptions { DefaultFileNames = ["index.html"] });
app.UseStaticFiles();
app.UseRouting();
app.MapControllers();

// ── Bootstrap DB and seed on startup ─────────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var leads = scope.ServiceProvider.GetRequiredService<LeadService>();
    await leads.EnsureSchemaAsync();

    if (ragEnabled)
    {
        var rag = scope.ServiceProvider.GetRequiredService<RagService>();
        await rag.EnsureSchemaAsync();

        var autoSeed = builder.Configuration.GetValue<bool>("Rag:AutoSeedOnEmpty", false);
        if (autoSeed)
        {
            var docs = await rag.ListDocumentsAsync();
            if (docs.Count == 0)
            {
                app.Logger.LogInformation("RAG: knowledge base is empty — running auto-seed...");
                var seed = scope.ServiceProvider.GetRequiredService<SeedDataService>();
                var count = await seed.SeedAsync();
                app.Logger.LogInformation("RAG: auto-seed complete — {Count} documents indexed.", count);
            }
            else
            {
                app.Logger.LogInformation("RAG: {Count} documents already indexed, skipping seed.", docs.Count);
            }
        }
    }
}

var mode = ragEnabled
    ? "RAG mode  — llama3.2:3b + nomic-embed-text"
    : "Plain mode — llama3.2:3b, no RAG";
app.Logger.LogInformation("AiChatWidget started — {Mode}", mode);

app.Run();