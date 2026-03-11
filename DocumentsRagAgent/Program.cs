using DocumentsRagAgent;
using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Application.Models;
using DocumentsRagAgent.Application.UseCases;
using DocumentsRagAgent.Infrastructure.Embedding;
using DocumentsRagAgent.Infrastructure.Extraction;
using DocumentsRagAgent.Infrastructure.Files;
using DocumentsRagAgent.Infrastructure.Persistence;
using DocumentsRagAgent.Infrastructure.Text;
using DocumentsRagAgent.Presentation;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

HostApplicationBuilder builder = new(new HostApplicationBuilderSettings
{
    Args = args,
    ApplicationName = typeof(Program).Assembly.GetName().Name,
    ContentRootPath = Directory.GetCurrentDirectory(),
    DisableDefaults = true,
});

builder.Configuration.AddEnvironmentVariables();
builder.Configuration.AddInMemoryCollection(BuildPositionalArgumentOverrides(args));

builder.Services.AddSingleton(sp => AppConfig.FromConfiguration(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton<IOptions<AppConfig>>(sp => Options.Create(sp.GetRequiredService<AppConfig>()));

builder.Services.AddSingleton(sp =>
{
    var config = sp.GetRequiredService<AppConfig>();
    return new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(Math.Max(60, config.OllamaTimeoutSeconds)),
    };
});

builder.Services.AddSingleton(sp =>
{
    var config = sp.GetRequiredService<AppConfig>();
    return new OllamaChatClient(config.OllamaEndpoint, config.ChatModel, sp.GetRequiredService<HttpClient>());
});

builder.Services.AddSingleton(sp =>
{
    var config = sp.GetRequiredService<AppConfig>();
    return new OllamaEmbeddingGenerator(config.OllamaEndpoint, config.EmbeddingModel, sp.GetRequiredService<HttpClient>());
});

builder.Services.AddSingleton<ITextEmbeddingService, OllamaTextEmbeddingService>();
builder.Services.AddSingleton<IFileDiscoveryService, RecursiveFileDiscoveryService>();
builder.Services.AddSingleton<IDocumentTextExtractor, DocumentTextExtractor>();
builder.Services.AddSingleton<IIndexingProgressReporter, ConsoleIndexingProgressReporter>();
builder.Services.AddSingleton<IKnowledgeIngestionStateStore>(sp =>
{
    var config = sp.GetRequiredService<AppConfig>();
    return new JsonKnowledgeIngestionStateStore(config.CachePath);
});
builder.Services.AddSingleton<ITextChunker>(sp =>
{
    var config = sp.GetRequiredService<AppConfig>();
    return new FixedSizeTextChunker(config.ChunkSizeChars, config.ChunkOverlapChars);
});
builder.Services.AddSingleton<IKnowledgeVectorStore>(sp =>
{
    var config = sp.GetRequiredService<AppConfig>();
    return config.VectorStoreProvider switch
    {
        "qdrant" => new QdrantKnowledgeVectorStore(
            sp.GetRequiredService<HttpClient>(),
            config.QdrantEndpoint,
            config.QdrantCollection),
        _ => new InMemoryKnowledgeVectorStore(),
    };
});
builder.Services.AddSingleton<KnowledgeIndexBuilder>();
builder.Services.AddSingleton<KnowledgeSearchService>();
builder.Services.AddHostedService<DocumentsRagAgentHostedService>();

using IHost host = builder.Build();
await host.RunAsync();

static Dictionary<string, string?> BuildPositionalArgumentOverrides(string[] args)
{
    var overrides = new Dictionary<string, string?>(StringComparer.Ordinal);

    if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
    {
        overrides["OLLAMA_ENDPOINT"] = args[0];
    }

    if (args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]))
    {
        overrides["DOCUMENT_FOLDER"] = args[1];
    }

    return overrides;
}
