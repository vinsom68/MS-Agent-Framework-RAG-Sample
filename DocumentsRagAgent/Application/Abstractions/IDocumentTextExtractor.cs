namespace DocumentsRagAgent.Application.Abstractions;

internal interface IDocumentTextExtractor
{
    Task<string> ExtractTextAsync(string path, CancellationToken cancellationToken);
}
