using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Domain;

namespace DocumentsRagAgent.Infrastructure.Files;

internal sealed class RecursiveFileDiscoveryService : IFileDiscoveryService
{
    private static readonly HashSet<string> SupportedExtensions =
        [".pdf", ".epub", ".txt", ".md"];

    public IReadOnlyList<FileSnapshot> Discover(string rootFolder)
    {
        if (!Directory.Exists(rootFolder))
        {
            throw new DirectoryNotFoundException($"Document folder does not exist: {rootFolder}");
        }

        return Directory
            .EnumerateFiles(rootFolder, "*", SearchOption.AllDirectories)
            .Where(path => SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .Select(path =>
            {
                var fileInfo = new FileInfo(path);
                return new FileSnapshot
                {
                    Path = path,
                    Length = fileInfo.Length,
                    LastWriteUtc = fileInfo.LastWriteTimeUtc,
                };
            })
            .ToList();
    }
}
