using DocumentsRagAgent.Application.Abstractions;

namespace DocumentsRagAgent.Presentation;

internal sealed class ConsoleIndexingProgressReporter : IIndexingProgressReporter
{
    public void Report(string message)
    {
        Console.WriteLine(message);
    }
}
