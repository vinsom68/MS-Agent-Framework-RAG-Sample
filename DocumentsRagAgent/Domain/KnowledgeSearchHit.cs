namespace DocumentsRagAgent.Domain;

internal sealed record KnowledgeSearchHit(
    string SourceName,
    string SourcePath,
    int ChunkIndex,
    string Text,
    float Score);
