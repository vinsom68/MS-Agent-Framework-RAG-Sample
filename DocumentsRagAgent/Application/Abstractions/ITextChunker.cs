namespace DocumentsRagAgent.Application.Abstractions;

internal interface ITextChunker
{
    IReadOnlyList<string> Split(string text);
}
