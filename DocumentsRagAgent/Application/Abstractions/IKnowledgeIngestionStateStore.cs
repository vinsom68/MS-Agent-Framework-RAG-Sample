using DocumentsRagAgent.Application.Models;

namespace DocumentsRagAgent.Application.Abstractions;

internal interface IKnowledgeIngestionStateStore
{
    Task<PersistedKnowledgeIndex?> LoadAsync(CancellationToken cancellationToken);
    Task SaveAsync(PersistedKnowledgeIndex index, CancellationToken cancellationToken);
}
