using DocumentsRagAgent.Domain;

namespace DocumentsRagAgent.Application.Abstractions;

internal interface IFileDiscoveryService
{
    IReadOnlyList<FileSnapshot> Discover(string rootFolder);
}
