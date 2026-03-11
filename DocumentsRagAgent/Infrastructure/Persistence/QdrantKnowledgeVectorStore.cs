using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Application.Models;
using DocumentsRagAgent.Domain;

namespace DocumentsRagAgent.Infrastructure.Persistence;

internal sealed class QdrantKnowledgeVectorStore : IKnowledgeVectorStore
{
    private readonly HttpClient _httpClient;
    private readonly Uri _endpoint;
    private readonly string _collection;
    private int _knownChunkCount;
    private int _knownDocumentCount;
    public bool PersistsData => true;

    public QdrantKnowledgeVectorStore(HttpClient httpClient, Uri endpoint, string collection)
    {
        _httpClient = httpClient;
        _endpoint = endpoint;
        _collection = collection;
    }

    public async Task ReplaceAllAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken)
    {
        if (chunks.Count == 0)
        {
            await DeleteCollectionIfExistsAsync(cancellationToken);
            _knownChunkCount = 0;
            _knownDocumentCount = 0;
            return;
        }

        int vectorSize = chunks[0].Embedding.Length;
        await RecreateCollectionAsync(vectorSize, cancellationToken);

        const int batchSize = 256;
        for (int start = 0; start < chunks.Count; start += batchSize)
        {
            IReadOnlyList<KnowledgeChunk> batch = chunks.Skip(start).Take(batchSize).ToList();
            await UpsertBatchAsync(batch, cancellationToken);
        }

        _knownChunkCount = chunks.Count;
        _knownDocumentCount = chunks
            .Select(chunk => chunk.SourcePath)
            .Distinct(StringComparer.Ordinal)
            .Count();
    }

    public async Task UpsertAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken)
    {
        if (chunks.Count == 0)
        {
            return;
        }

        int vectorSize = chunks[0].Embedding.Length;
        await EnsureCollectionExistsAsync(vectorSize, cancellationToken);

        const int batchSize = 256;
        for (int start = 0; start < chunks.Count; start += batchSize)
        {
            IReadOnlyList<KnowledgeChunk> batch = chunks.Skip(start).Take(batchSize).ToList();
            await UpsertBatchAsync(batch, cancellationToken);
        }

        _knownChunkCount += chunks.Count;
    }

    public async Task DeleteBySourcePathsAsync(IReadOnlyList<string> sourcePaths, CancellationToken cancellationToken)
    {
        if (sourcePaths.Count == 0)
        {
            return;
        }

        foreach (string sourcePath in sourcePaths.Distinct(StringComparer.Ordinal))
        {
            var payload = new
            {
                filter = new
                {
                    must = new object[]
                    {
                        new
                        {
                            key = "source_path",
                            match = new { value = sourcePath },
                        },
                    },
                },
            };

            _ = await SendJsonAsync(HttpMethod.Post, $"/collections/{_collection}/points/delete?wait=true", payload, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<KnowledgeSearchHit>> SearchByVectorAsync(
        float[] queryEmbedding,
        int topK,
        CancellationToken cancellationToken)
    {
        if (topK <= 0)
        {
            return [];
        }

        var payload = new
        {
            vector = queryEmbedding,
            limit = topK,
            with_payload = true,
            with_vector = false,
        };

        JsonElement response = await SendJsonAsync(HttpMethod.Post, $"/collections/{_collection}/points/search", payload, cancellationToken);
        if (!response.TryGetProperty("result", out JsonElement result) || result.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var hits = new List<KnowledgeSearchHit>();
        foreach (JsonElement point in result.EnumerateArray())
        {
            float score = point.TryGetProperty("score", out JsonElement scoreElement)
                ? scoreElement.GetSingle()
                : 0f;

            if (!point.TryGetProperty("payload", out JsonElement pointPayload) || pointPayload.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string sourceName = pointPayload.TryGetProperty("source_name", out JsonElement sourceNameElement)
                ? sourceNameElement.GetString() ?? "unknown"
                : "unknown";

            string sourcePath = pointPayload.TryGetProperty("source_path", out JsonElement sourcePathElement)
                ? sourcePathElement.GetString() ?? string.Empty
                : string.Empty;

            int chunkIndex = pointPayload.TryGetProperty("chunk_index", out JsonElement chunkIndexElement)
                ? chunkIndexElement.GetInt32()
                : 0;

            string text = pointPayload.TryGetProperty("text", out JsonElement textElement)
                ? textElement.GetString() ?? string.Empty
                : string.Empty;

            hits.Add(new KnowledgeSearchHit(sourceName, sourcePath, chunkIndex, text, score));
        }

        return hits;
    }

    public async Task<KnowledgeStoreStats> GetStatsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var countPayload = new { exact = true };
            JsonElement response = await SendJsonAsync(HttpMethod.Post, $"/collections/{_collection}/points/count", countPayload, cancellationToken);

            int chunkCount = response.TryGetProperty("result", out JsonElement resultElement)
                && resultElement.TryGetProperty("count", out JsonElement countElement)
                ? countElement.GetInt32()
                : _knownChunkCount;

            return new KnowledgeStoreStats(chunkCount, _knownDocumentCount);
        }
        catch
        {
            return new KnowledgeStoreStats(_knownChunkCount, _knownDocumentCount);
        }
    }

    private async Task DeleteCollectionIfExistsAsync(CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, BuildUri($"/collections/{_collection}"));
        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return;
        }

        response.EnsureSuccessStatusCode();
    }

    private async Task RecreateCollectionAsync(int vectorSize, CancellationToken cancellationToken)
    {
        await DeleteCollectionIfExistsAsync(cancellationToken);

        var createPayload = new
        {
            vectors = new
            {
                size = vectorSize,
                distance = "Cosine",
            },
        };

        var request = new HttpRequestMessage(HttpMethod.Put, BuildUri($"/collections/{_collection}"))
        {
            Content = JsonContent.Create(createPayload),
        };

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task EnsureCollectionExistsAsync(int vectorSize, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, BuildUri($"/collections/{_collection}"));
        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            var createPayload = new
            {
                vectors = new
                {
                    size = vectorSize,
                    distance = "Cosine",
                },
            };

            var createRequest = new HttpRequestMessage(HttpMethod.Put, BuildUri($"/collections/{_collection}"))
            {
                Content = JsonContent.Create(createPayload),
            };

            using HttpResponseMessage createResponse = await _httpClient.SendAsync(createRequest, cancellationToken);
            createResponse.EnsureSuccessStatusCode();
            return;
        }

        response.EnsureSuccessStatusCode();
    }

    private async Task UpsertBatchAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken)
    {
        var points = chunks.Select(chunk => new
        {
            id = chunk.PointId,
            vector = chunk.Embedding,
            payload = new
            {
                source_name = chunk.SourceName,
                source_path = chunk.SourcePath,
                chunk_index = chunk.ChunkIndex,
                text = chunk.Text,
            },
        });

        var body = new { points };
        _ = await SendJsonAsync(HttpMethod.Put, $"/collections/{_collection}/points?wait=true", body, cancellationToken);
    }

    private async Task<JsonElement> SendJsonAsync(
        HttpMethod method,
        string relativePath,
        object body,
        CancellationToken cancellationToken)
    {
        string payload = JsonSerializer.Serialize(body);
        var request = new HttpRequestMessage(method, BuildUri(relativePath))
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            string errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException(
                $"Qdrant request failed: {(int)response.StatusCode} {response.ReasonPhrase}. " +
                $"Path={relativePath}. Body={errorBody}");
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return document.RootElement.Clone();
    }

    private Uri BuildUri(string relativePath)
        => new(_endpoint, relativePath);
}
