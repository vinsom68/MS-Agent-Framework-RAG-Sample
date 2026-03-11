using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Domain;

namespace DocumentsRagAgent.Application.UseCases;

internal sealed class KnowledgeSearchService
{
    private readonly IKnowledgeVectorStore _knowledgeVectorStore;
    private readonly ITextEmbeddingService _textEmbeddingService;

    public KnowledgeSearchService(IKnowledgeVectorStore knowledgeVectorStore, ITextEmbeddingService textEmbeddingService)
    {
        _knowledgeVectorStore = knowledgeVectorStore;
        _textEmbeddingService = textEmbeddingService;
    }

    public async Task<IReadOnlyList<KnowledgeSearchHit>> SearchAsync(
        string query,
        int topK,
        CancellationToken cancellationToken)
    {
        float[] queryEmbedding = await _textEmbeddingService.EmbedAsync(query, cancellationToken);
        return await _knowledgeVectorStore.SearchByVectorAsync(queryEmbedding, topK, cancellationToken);
    }
}
