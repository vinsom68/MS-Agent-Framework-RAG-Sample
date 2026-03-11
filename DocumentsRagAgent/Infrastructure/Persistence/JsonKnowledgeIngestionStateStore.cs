using System.Text.Json;
using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Application.Models;

namespace DocumentsRagAgent.Infrastructure.Persistence;

internal sealed class JsonKnowledgeIngestionStateStore : IKnowledgeIngestionStateStore
{
    private readonly string _path;

    public JsonKnowledgeIngestionStateStore(string path)
    {
        _path = path;
    }

    public async Task<PersistedKnowledgeIndex?> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            return null;
        }

        await using var stream = File.OpenRead(_path);
        return await JsonSerializer.DeserializeAsync<PersistedKnowledgeIndex>(stream, cancellationToken: cancellationToken);
    }

    public async Task SaveAsync(PersistedKnowledgeIndex index, CancellationToken cancellationToken)
    {
        await using var stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(
            stream,
            index,
            new JsonSerializerOptions { WriteIndented = false },
            cancellationToken);
    }
}
