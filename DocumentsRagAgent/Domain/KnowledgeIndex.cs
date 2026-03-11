namespace DocumentsRagAgent.Domain;

internal sealed class KnowledgeIndex
{
    public KnowledgeIndex(IReadOnlyList<KnowledgeChunk> chunks)
    {
        Chunks = chunks;
    }

    public IReadOnlyList<KnowledgeChunk> Chunks { get; }

    public int ChunkCount => Chunks.Count;

    public int DocumentCount => Chunks
        .Select(chunk => chunk.SourcePath)
        .Distinct(StringComparer.Ordinal)
        .Count();
}
