using DocumentsRagAgent.Domain;

namespace DocumentsRagAgent.Application.Models;

internal sealed class PersistedKnowledgeIndex
{
    public DateTimeOffset GeneratedUtc { get; init; }
    public List<FileSnapshot> Files { get; init; } = [];
    public List<KnowledgeChunk> Chunks { get; init; } = [];
}
