using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Application.Models;
using DocumentsRagAgent.Domain;

namespace DocumentsRagAgent.Infrastructure.Persistence;

internal sealed class InMemoryKnowledgeVectorStore : IKnowledgeVectorStore
{
    private readonly List<KnowledgeChunk> _chunks = [];
    public bool PersistsData => false;

    public Task ReplaceAllAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken)
    {
        _chunks.Clear();
        _chunks.AddRange(chunks);
        return Task.CompletedTask;
    }

    public Task UpsertAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken)
    {
        if (chunks.Count == 0)
        {
            return Task.CompletedTask;
        }

        var ids = new HashSet<long>(chunks.Select(chunk => chunk.PointId));
        _chunks.RemoveAll(existing => ids.Contains(existing.PointId));
        _chunks.AddRange(chunks);
        return Task.CompletedTask;
    }

    public Task DeleteBySourcePathsAsync(IReadOnlyList<string> sourcePaths, CancellationToken cancellationToken)
    {
        if (sourcePaths.Count == 0)
        {
            return Task.CompletedTask;
        }

        var set = new HashSet<string>(sourcePaths, StringComparer.Ordinal);
        _chunks.RemoveAll(chunk => set.Contains(chunk.SourcePath));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<KnowledgeSearchHit>> SearchByVectorAsync(
        float[] queryEmbedding,
        int topK,
        CancellationToken cancellationToken)
    {
        if (_chunks.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<KnowledgeSearchHit>>([]);
        }

        IReadOnlyList<KnowledgeSearchHit> hits = _chunks
            .Select(chunk => new KnowledgeSearchHit(
                chunk.SourceName,
                chunk.SourcePath,
                chunk.ChunkIndex,
                chunk.Text,
                VectorMath.Dot(chunk.Embedding, queryEmbedding)))
            .OrderByDescending(hit => hit.Score)
            .Take(topK)
            .ToList();

        return Task.FromResult(hits);
    }

    public Task<KnowledgeStoreStats> GetStatsAsync(CancellationToken cancellationToken)
    {
        int documentCount = _chunks
            .Select(chunk => chunk.SourcePath)
            .Distinct(StringComparer.Ordinal)
            .Count();

        return Task.FromResult(new KnowledgeStoreStats(_chunks.Count, documentCount));
    }
}
