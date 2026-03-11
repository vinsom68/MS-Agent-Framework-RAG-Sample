using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Application.Models;
using DocumentsRagAgent.Application.UseCases;
using DocumentsRagAgent.Infrastructure.Embedding;
using DocumentsRagAgent.Infrastructure.Extraction;
using DocumentsRagAgent.Infrastructure.Files;
using DocumentsRagAgent.Infrastructure.Persistence;
using DocumentsRagAgent.Infrastructure.Text;
using DocumentsRagAgent.Presentation;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

AppConfig config = AppConfig.FromEnvironment(args);
Directory.CreateDirectory(config.DataDirectory);

using var httpClient = new HttpClient
{
    Timeout = TimeSpan.FromSeconds(Math.Max(60, config.OllamaTimeoutSeconds)),
};

using var chatClient = new OllamaChatClient(config.OllamaEndpoint, config.ChatModel, httpClient);
using var embeddingGenerator = new OllamaEmbeddingGenerator(config.OllamaEndpoint, config.EmbeddingModel, httpClient);

var embeddingService = new OllamaTextEmbeddingService(embeddingGenerator);
var fileDiscoveryService = new RecursiveFileDiscoveryService();
var textExtractor = new DocumentTextExtractor();
var textChunker = new FixedSizeTextChunker(config.ChunkSizeChars, config.ChunkOverlapChars);
var ingestionStateStore = new JsonKnowledgeIngestionStateStore(config.CachePath);
var progressReporter = new ConsoleIndexingProgressReporter();
IKnowledgeVectorStore vectorStore = config.VectorStoreProvider switch
{
    "qdrant" => new QdrantKnowledgeVectorStore(httpClient, config.QdrantEndpoint, config.QdrantCollection),
    _ => new InMemoryKnowledgeVectorStore(),
};

var indexBuilder = new KnowledgeIndexBuilder(
    fileDiscoveryService,
    textExtractor,
    textChunker,
    embeddingService,
    ingestionStateStore,
    vectorStore,
    progressReporter);

Console.WriteLine($"Using document folder: {config.DocumentFolder}");
Console.WriteLine($"Chat model: {config.ChatModel}");
Console.WriteLine($"Embedding model: {config.EmbeddingModel}");
Console.WriteLine($"Vector store provider: {config.VectorStoreProvider}");
Console.WriteLine("Building or loading vector index...");

var indexStats = await indexBuilder.BuildOrLoadAsync(config, CancellationToken.None);
var knowledgeSearchService = new KnowledgeSearchService(vectorStore, embeddingService);

Console.WriteLine($"Indexed {indexStats.ChunkCount} chunks from {indexStats.DocumentCount} files.");

var textSearchProvider = new TextSearchProvider(
    async (query, cancellationToken) =>
    {
        var hits = await knowledgeSearchService.SearchAsync(query, config.TopK, cancellationToken);

        return hits.Select(hit => new TextSearchProvider.TextSearchResult
        {
            SourceName = hit.SourceName,
            SourceLink = hit.SourcePath,
            Text = $"[{hit.SourceName} | chunk {hit.ChunkIndex + 1}]\n{hit.Text}",
            RawRepresentation = hit,
        });
    },
    new TextSearchProviderOptions
    {
        SearchTime = TextSearchProviderOptions.TextSearchBehavior.BeforeAIInvoke,
        RecentMessageMemoryLimit = 4,
        ContextPrompt = AgentPrompts.RetrievalContextPrompt,
        CitationsPrompt = AgentPrompts.CitationsPrompt,
    });

var agent = new ChatClientAgent(
    chatClient,
    new ChatClientAgentOptions
    {
        Id = "documents-rag-agent",
        Name = "documents-rag-agent",
        Description = "Answers questions using local documents with retrieval-augmented generation.",
        AIContextProviders = [textSearchProvider],
        ChatOptions = new ChatOptions
        {
            Temperature = 0.1f,
        },
    });

var session = await agent.CreateSessionAsync();

Console.WriteLine();
Console.WriteLine("Ready. Type a question, or 'exit' to quit.");

while (true)
{
    Console.Write("\nYou: ");
    string? input = Console.ReadLine();

    if (string.IsNullOrWhiteSpace(input))
    {
        continue;
    }

    if (string.Equals(input.Trim(), "exit", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }

    try
    {
        var response = await agent.RunAsync(
            new ChatMessage(ChatRole.User, input),
            session,
            new ChatClientAgentRunOptions(
                new ChatOptions
                {
                    Instructions = AgentPrompts.Instructions,
                }));

        Console.WriteLine($"\nAgent:\n{response.Text}");
    }
    catch (TaskCanceledException)
    {
        Console.WriteLine(
            $"\nRequest timed out after {Math.Max(60, config.OllamaTimeoutSeconds)} seconds. " +
            "Increase OLLAMA_TIMEOUT_SECONDS or use a smaller prompt/model.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"\nRequest failed: {ex.Message}");
    }
}
