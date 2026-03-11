using Microsoft.Extensions.Configuration;

namespace DocumentsRagAgent.Application.Models;

internal sealed class AppConfig
{
    public Uri OllamaEndpoint { get; set; } = new("http://localhost:11434");
    public string ChatModel { get; set; } = "qwen2.5:3b";
    public string EmbeddingModel { get; set; } = "nomic-embed-text";
    public string DocumentFolder { get; set; } = "/home/user/Downloads/EBooks";
    public string DataDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "data");
    public string VectorStoreProvider { get; set; } = "inmemory";
    public Uri QdrantEndpoint { get; set; } = new("http://localhost:6333");
    public string QdrantCollection { get; set; } = "documents_rag";
    public int ChunkSizeChars { get; set; } = 1300;
    public int ChunkOverlapChars { get; set; } = 200;
    public int EmbeddingBatchSize { get; set; } = 64;
    public int TopK { get; set; } = 5;
    public int OllamaTimeoutSeconds { get; set; } = 1800;

    public string CachePath => Path.Combine(DataDirectory, "document-index.json");

    public static AppConfig FromConfiguration(IConfiguration configuration)
    {
        return new AppConfig
        {
            OllamaEndpoint = ReadUri(configuration, "OLLAMA_ENDPOINT", "http://localhost:11434"),
            DocumentFolder = configuration["DOCUMENT_FOLDER"] ?? "/home/user/Downloads/EBooks",
            ChatModel = configuration["OLLAMA_CHAT_MODEL"] ?? "qwen2.5:3b",
            EmbeddingModel = configuration["OLLAMA_EMBED_MODEL"] ?? "nomic-embed-text",
            VectorStoreProvider = (configuration["VECTOR_STORE_PROVIDER"] ?? "inmemory").Trim().ToLowerInvariant(),
            QdrantEndpoint = ReadUri(configuration, "QDRANT_ENDPOINT", "http://localhost:6333"),
            QdrantCollection = configuration["QDRANT_COLLECTION"] ?? "documents_rag",
            DataDirectory = configuration["DATA_DIRECTORY"] ?? Path.Combine(AppContext.BaseDirectory, "data"),
            ChunkSizeChars = ReadInt(configuration, "RAG_CHUNK_SIZE", 1300),
            ChunkOverlapChars = ReadInt(configuration, "RAG_CHUNK_OVERLAP", 200),
            EmbeddingBatchSize = ReadInt(configuration, "RAG_EMBED_BATCH_SIZE", 64),
            TopK = ReadInt(configuration, "RAG_TOP_K", 5),
            OllamaTimeoutSeconds = ReadInt(configuration, "OLLAMA_TIMEOUT_SECONDS", 1800),
        };
    }

    private static int ReadInt(IConfiguration configuration, string name, int fallback)
        => int.TryParse(configuration[name], out int value) ? value : fallback;

    private static Uri ReadUri(IConfiguration configuration, string name, string fallback)
        => new(configuration[name] ?? fallback);
}
