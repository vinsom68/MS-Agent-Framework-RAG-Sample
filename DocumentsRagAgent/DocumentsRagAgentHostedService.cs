using DocumentsRagAgent.Application.Models;
using DocumentsRagAgent.Application.UseCases;
using DocumentsRagAgent.Presentation;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DocumentsRagAgent;

internal sealed class DocumentsRagAgentHostedService : BackgroundService
{
    private readonly AppConfig _config;
    private readonly KnowledgeIndexBuilder _indexBuilder;
    private readonly KnowledgeSearchService _knowledgeSearchService;
    private readonly OllamaChatClient _chatClient;
    private readonly IHostApplicationLifetime _applicationLifetime;

    public DocumentsRagAgentHostedService(
        IOptions<AppConfig> config,
        KnowledgeIndexBuilder indexBuilder,
        KnowledgeSearchService knowledgeSearchService,
        OllamaChatClient chatClient,
        IHostApplicationLifetime applicationLifetime)
    {
        _config = config.Value;
        _indexBuilder = indexBuilder;
        _knowledgeSearchService = knowledgeSearchService;
        _chatClient = chatClient;
        _applicationLifetime = applicationLifetime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            Directory.CreateDirectory(_config.DataDirectory);

            Console.WriteLine($"Using document folder: {_config.DocumentFolder}");
            Console.WriteLine($"Chat model: {_config.ChatModel}");
            Console.WriteLine($"Embedding model: {_config.EmbeddingModel}");
            Console.WriteLine($"Vector store provider: {_config.VectorStoreProvider}");
            Console.WriteLine("Building or loading vector index...");

            var indexStats = await _indexBuilder.BuildOrLoadAsync(_config, stoppingToken);
            Console.WriteLine($"Indexed {indexStats.ChunkCount} chunks from {indexStats.DocumentCount} files.");

            var textSearchProvider = new TextSearchProvider(
                async (query, token) =>
                {
                    var hits = await _knowledgeSearchService.SearchAsync(query, _config.TopK, token);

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
                _chatClient,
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

            var session = await agent.CreateSessionAsync(stoppingToken);

            Console.WriteLine();
            Console.WriteLine("Ready. Type a question, or 'exit' to quit.");

            while (!stoppingToken.IsCancellationRequested)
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
                            }),
                        stoppingToken);

                    Console.WriteLine($"\nAgent:\n{response.Text}");
                }
                catch (TaskCanceledException) when (!stoppingToken.IsCancellationRequested)
                {
                    Console.WriteLine(
                        $"\nRequest timed out after {Math.Max(60, _config.OllamaTimeoutSeconds)} seconds. " +
                        "Increase OLLAMA_TIMEOUT_SECONDS or use a smaller prompt/model.");
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"\nRequest failed: {ex.Message}");
                }
            }
        }
        finally
        {
            _applicationLifetime.StopApplication();
        }
    }
}
