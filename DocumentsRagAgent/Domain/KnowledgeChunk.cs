namespace DocumentsRagAgent.Domain;

internal sealed class KnowledgeChunk
{
    public long PointId { get; init; }
    public required string SourceName { get; init; }
    public required string SourcePath { get; init; }
    public required int ChunkIndex { get; init; }
    public required string Text { get; init; }
    public required float[] Embedding { get; init; }
}
