namespace DocumentsRagAgent.Application.Models;

internal sealed class AppConfig
{
    public required Uri OllamaEndpoint { get; init; }
    public required string ChatModel { get; init; }
    public required string EmbeddingModel { get; init; }
    public required string DocumentFolder { get; init; }
    public required string DataDirectory { get; init; }
    public required string VectorStoreProvider { get; init; }
    public required Uri QdrantEndpoint { get; init; }
    public required string QdrantCollection { get; init; }
    public int ChunkSizeChars { get; init; } = 1300;
    public int ChunkOverlapChars { get; init; } = 200;
    public int EmbeddingBatchSize { get; init; } = 64;
    public int TopK { get; init; } = 5;
    public int OllamaTimeoutSeconds { get; init; } = 1800;

    public string CachePath => Path.Combine(DataDirectory, "document-index.json");

    public static AppConfig FromEnvironment(string[] args)
    {
        string endpoint = args.Length > 0
            ? args[0]
            : Environment.GetEnvironmentVariable("OLLAMA_ENDPOINT") ?? "http://localhost:11434";

        string documentFolder = args.Length > 1
            ? args[1]
            : Environment.GetEnvironmentVariable("DOCUMENT_FOLDER") ?? "/home/user/Downloads/EBooks";

        return new AppConfig
        {
            OllamaEndpoint = new Uri(endpoint),
            DocumentFolder = documentFolder,
            ChatModel = Environment.GetEnvironmentVariable("OLLAMA_CHAT_MODEL") ?? "qwen2.5:3b",
            EmbeddingModel = Environment.GetEnvironmentVariable("OLLAMA_EMBED_MODEL") ?? "nomic-embed-text",
            VectorStoreProvider = (Environment.GetEnvironmentVariable("VECTOR_STORE_PROVIDER") ?? "inmemory").Trim().ToLowerInvariant(),
            QdrantEndpoint = new Uri(Environment.GetEnvironmentVariable("QDRANT_ENDPOINT") ?? "http://localhost:6333"),
            QdrantCollection = Environment.GetEnvironmentVariable("QDRANT_COLLECTION") ?? "documents_rag",
            DataDirectory = Path.Combine(AppContext.BaseDirectory, "data"),
            ChunkSizeChars = ReadInt("RAG_CHUNK_SIZE", 1300),
            ChunkOverlapChars = ReadInt("RAG_CHUNK_OVERLAP", 200),
            EmbeddingBatchSize = ReadInt("RAG_EMBED_BATCH_SIZE", 64),
            TopK = ReadInt("RAG_TOP_K", 5),
            OllamaTimeoutSeconds = ReadInt("OLLAMA_TIMEOUT_SECONDS", 1800),
        };
    }

    private static int ReadInt(string name, int fallback)
        => int.TryParse(Environment.GetEnvironmentVariable(name), out int value) ? value : fallback;
}
