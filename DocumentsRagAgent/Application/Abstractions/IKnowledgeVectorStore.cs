using DocumentsRagAgent.Application.Models;
using DocumentsRagAgent.Domain;

namespace DocumentsRagAgent.Application.Abstractions;

internal interface IKnowledgeVectorStore
{
    bool PersistsData { get; }
    Task ReplaceAllAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken);
    Task UpsertAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken);
    Task DeleteBySourcePathsAsync(IReadOnlyList<string> sourcePaths, CancellationToken cancellationToken);
    Task<IReadOnlyList<KnowledgeSearchHit>> SearchByVectorAsync(float[] queryEmbedding, int topK, CancellationToken cancellationToken);
    Task<KnowledgeStoreStats> GetStatsAsync(CancellationToken cancellationToken);
}
