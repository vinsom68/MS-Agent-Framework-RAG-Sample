namespace DocumentsRagAgent.Application.Abstractions;

internal interface IIndexingProgressReporter
{
    void Report(string message);
}
