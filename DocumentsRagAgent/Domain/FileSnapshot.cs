namespace DocumentsRagAgent.Domain;

internal sealed class FileSnapshot
{
    public required string Path { get; init; }
    public required long Length { get; init; }
    public required DateTimeOffset LastWriteUtc { get; init; }
}
