using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Domain;
using Microsoft.Extensions.AI;

namespace DocumentsRagAgent.Infrastructure.Embedding;

internal sealed class OllamaTextEmbeddingService : ITextEmbeddingService
{
    private readonly OllamaEmbeddingGenerator _embeddingGenerator;

    public OllamaTextEmbeddingService(OllamaEmbeddingGenerator embeddingGenerator)
    {
        _embeddingGenerator = embeddingGenerator;
    }

    public async Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        ReadOnlyMemory<float> vector = await _embeddingGenerator.GenerateVectorAsync(
            text,
            cancellationToken: cancellationToken);

        return VectorMath.Normalize(vector.ToArray());
    }

    public async Task<IReadOnlyList<float[]>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        if (texts.Count == 0)
        {
            return [];
        }

        GeneratedEmbeddings<Embedding<float>> embeddings = await _embeddingGenerator.GenerateAsync(
            texts,
            cancellationToken: cancellationToken);

        if (embeddings.Count != texts.Count)
        {
            throw new InvalidOperationException(
                $"Embedding batch mismatch: requested {texts.Count}, received {embeddings.Count}.");
        }

        return embeddings
            .Select(embedding => VectorMath.Normalize(embedding.Vector.ToArray()))
            .ToList();
    }
}
