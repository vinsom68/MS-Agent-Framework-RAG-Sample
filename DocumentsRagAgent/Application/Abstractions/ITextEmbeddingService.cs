namespace DocumentsRagAgent.Application.Abstractions;

internal interface ITextEmbeddingService
{
    Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken);
    Task<IReadOnlyList<float[]>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken);
}
