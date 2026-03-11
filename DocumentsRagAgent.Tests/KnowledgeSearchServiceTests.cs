using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Application.Models;
using DocumentsRagAgent.Application.UseCases;
using DocumentsRagAgent.Domain;

namespace DocumentsRagAgent.Tests;

public sealed class KnowledgeSearchServiceTests
{
    [Fact]
    public async Task SearchAsync_ReturnsTopKResultsInScoreOrder()
    {
        var vectorStore = new StubVectorStore(
        [
            new KnowledgeChunk
            {
                SourceName = "Book-A",
                SourcePath = "/books/a.epub",
                ChunkIndex = 0,
                Text = "A chunk",
                Embedding = [0.9f, 0.1f],
            },
            new KnowledgeChunk
            {
                SourceName = "Book-B",
                SourcePath = "/books/b.epub",
                ChunkIndex = 2,
                Text = "B chunk",
                Embedding = [1.0f, 0.0f],
            },
            new KnowledgeChunk
            {
                SourceName = "Book-C",
                SourcePath = "/books/c.epub",
                ChunkIndex = 1,
                Text = "C chunk",
                Embedding = [-0.5f, 0.2f],
            },
        ]);

        await vectorStore.ReplaceAllAsync(vectorStore.Chunks, CancellationToken.None);

        var embeddingService = new StubEmbeddingService(
            new Dictionary<string, float[]>
            {
                ["what is b"] = [1.0f, 0.0f],
            });

        var sut = new KnowledgeSearchService(vectorStore, embeddingService);

        IReadOnlyList<KnowledgeSearchHit> result = await sut.SearchAsync("what is b", topK: 2, CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal("Book-B", result[0].SourceName);
        Assert.Equal("Book-A", result[1].SourceName);
    }

    [Fact]
    public async Task SearchAsync_WithEmptyIndex_ReturnsEmpty()
    {
        var vectorStore = new StubVectorStore([]);
        var sut = new KnowledgeSearchService(
            vectorStore,
            new StubEmbeddingService(new Dictionary<string, float[]>())) ;

        IReadOnlyList<KnowledgeSearchHit> result = await sut.SearchAsync("anything", topK: 5, CancellationToken.None);

        Assert.Empty(result);
    }

    private sealed class StubEmbeddingService : ITextEmbeddingService
    {
        private readonly IReadOnlyDictionary<string, float[]> _vectors;

        public StubEmbeddingService(IReadOnlyDictionary<string, float[]> vectors)
        {
            _vectors = vectors;
        }

        public Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
        {
            if (_vectors.TryGetValue(text, out float[]? vector))
            {
                return Task.FromResult(vector);
            }

            return Task.FromResult(new float[] { 0f, 0f });
        }

        public Task<IReadOnlyList<float[]>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
        {
            IReadOnlyList<float[]> vectors = texts
                .Select(text => _vectors.TryGetValue(text, out float[]? vector) ? vector : new float[] { 0f, 0f })
                .ToList();

            return Task.FromResult(vectors);
        }
    }

    private sealed class StubVectorStore : IKnowledgeVectorStore
    {
        public StubVectorStore(IReadOnlyList<KnowledgeChunk> chunks)
        {
            Chunks = chunks;
        }

        public IReadOnlyList<KnowledgeChunk> Chunks { get; private set; }
        public bool PersistsData => false;

        public Task ReplaceAllAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken)
        {
            Chunks = chunks;
            return Task.CompletedTask;
        }

        public Task UpsertAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken)
        {
            var ids = chunks.Select(chunk => chunk.PointId).ToHashSet();
            Chunks = Chunks.Where(chunk => !ids.Contains(chunk.PointId)).Concat(chunks).ToList();
            return Task.CompletedTask;
        }

        public Task DeleteBySourcePathsAsync(IReadOnlyList<string> sourcePaths, CancellationToken cancellationToken)
        {
            var set = sourcePaths.ToHashSet(StringComparer.Ordinal);
            Chunks = Chunks.Where(chunk => !set.Contains(chunk.SourcePath)).ToList();
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<KnowledgeSearchHit>> SearchByVectorAsync(
            float[] queryEmbedding,
            int topK,
            CancellationToken cancellationToken)
        {
            IReadOnlyList<KnowledgeSearchHit> hits = Chunks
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
            int documentCount = Chunks
                .Select(chunk => chunk.SourcePath)
                .Distinct(StringComparer.Ordinal)
                .Count();

            return Task.FromResult(new KnowledgeStoreStats(Chunks.Count, documentCount));
        }
    }
}
