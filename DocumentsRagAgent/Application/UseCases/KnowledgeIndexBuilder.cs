using DocumentsRagAgent.Application.Abstractions;
using DocumentsRagAgent.Application.Models;
using DocumentsRagAgent.Domain;

namespace DocumentsRagAgent.Application.UseCases;

internal sealed class KnowledgeIndexBuilder
{
    private readonly IFileDiscoveryService _fileDiscoveryService;
    private readonly IDocumentTextExtractor _documentTextExtractor;
    private readonly ITextChunker _textChunker;
    private readonly ITextEmbeddingService _textEmbeddingService;
    private readonly IKnowledgeIngestionStateStore _knowledgeIngestionStateStore;
    private readonly IKnowledgeVectorStore _knowledgeVectorStore;
    private readonly IIndexingProgressReporter _progressReporter;

    public KnowledgeIndexBuilder(
        IFileDiscoveryService fileDiscoveryService,
        IDocumentTextExtractor documentTextExtractor,
        ITextChunker textChunker,
        ITextEmbeddingService textEmbeddingService,
        IKnowledgeIngestionStateStore knowledgeIngestionStateStore,
        IKnowledgeVectorStore knowledgeVectorStore,
        IIndexingProgressReporter progressReporter)
    {
        _fileDiscoveryService = fileDiscoveryService;
        _documentTextExtractor = documentTextExtractor;
        _textChunker = textChunker;
        _textEmbeddingService = textEmbeddingService;
        _knowledgeIngestionStateStore = knowledgeIngestionStateStore;
        _knowledgeVectorStore = knowledgeVectorStore;
        _progressReporter = progressReporter;
    }

    public async Task<KnowledgeStoreStats> BuildOrLoadAsync(AppConfig config, CancellationToken cancellationToken)
    {
        IReadOnlyList<FileSnapshot> discoveredFiles = _fileDiscoveryService.Discover(config.DocumentFolder);
        _progressReporter.Report($"Discovered {discoveredFiles.Count} files.");

        var currentByPath = discoveredFiles.ToDictionary(file => file.Path, StringComparer.Ordinal);
        PersistedKnowledgeIndex? cachedIndex = await _knowledgeIngestionStateStore.LoadAsync(cancellationToken);

        if (cachedIndex is null)
        {
            _progressReporter.Report("No cache found. Starting full indexing...");
            IReadOnlyList<KnowledgeChunk> fullChunks = await BuildChunksForFilesAsync(discoveredFiles, config, 0, discoveredFiles.Count, cancellationToken);
            await _knowledgeVectorStore.ReplaceAllAsync(fullChunks, cancellationToken);
            await SaveStateAsync(discoveredFiles, fullChunks, cancellationToken);
            return BuildStatsFromChunks(fullChunks);
        }

        NormalizePointIds(cachedIndex.Chunks);

        var cachedByPath = cachedIndex.Files.ToDictionary(file => file.Path, StringComparer.Ordinal);
        List<string> removedPaths = cachedByPath.Keys.Except(currentByPath.Keys, StringComparer.Ordinal).ToList();

        List<FileSnapshot> changedOrAddedFiles = discoveredFiles
            .Where(file => !cachedByPath.TryGetValue(file.Path, out FileSnapshot? cached)
                           || cached.Length != file.Length
                           || cached.LastWriteUtc != file.LastWriteUtc)
            .ToList();

        if (removedPaths.Count == 0 && changedOrAddedFiles.Count == 0)
        {
            _progressReporter.Report("No document changes detected.");
            KnowledgeStoreStats cachedStats = BuildStatsFromChunks(cachedIndex.Chunks);

            if (!_knowledgeVectorStore.PersistsData)
            {
                _progressReporter.Report("Hydrating in-memory vector store from cache...");
                await _knowledgeVectorStore.ReplaceAllAsync(cachedIndex.Chunks, cancellationToken);
                return cachedStats;
            }

            KnowledgeStoreStats stats = await _knowledgeVectorStore.GetStatsAsync(cancellationToken);
            if (stats.ChunkCount == 0 && cachedIndex.Chunks.Count > 0 && _knowledgeVectorStore.PersistsData)
            {
                _progressReporter.Report("Persistent vector store appears empty. Rehydrating from cache...");
                await _knowledgeVectorStore.ReplaceAllAsync(cachedIndex.Chunks, cancellationToken);
                return cachedStats;
            }

            return new KnowledgeStoreStats(
                stats.ChunkCount == 0 ? cachedStats.ChunkCount : stats.ChunkCount,
                cachedStats.DocumentCount);
        }

        _progressReporter.Report(
            $"Detected changes: {changedOrAddedFiles.Count} added/modified, {removedPaths.Count} removed.");

        var changedPaths = changedOrAddedFiles.Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        List<KnowledgeChunk> unchangedChunks = cachedIndex.Chunks
            .Where(chunk => !changedPaths.Contains(chunk.SourcePath) && !removedPaths.Contains(chunk.SourcePath, StringComparer.Ordinal))
            .ToList();

        IReadOnlyList<KnowledgeChunk> changedChunks = await BuildChunksForFilesAsync(
            changedOrAddedFiles,
            config,
            removedPaths.Count,
            changedOrAddedFiles.Count,
            cancellationToken);

        var newAllChunks = new List<KnowledgeChunk>(unchangedChunks.Count + changedChunks.Count);
        newAllChunks.AddRange(unchangedChunks);
        newAllChunks.AddRange(changedChunks);

        if (_knowledgeVectorStore.PersistsData)
        {
            var deletePaths = removedPaths
                .Concat(changedOrAddedFiles.Select(file => file.Path))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (deletePaths.Count > 0)
            {
                _progressReporter.Report($"Deleting stale vectors for {deletePaths.Count} documents...");
                await _knowledgeVectorStore.DeleteBySourcePathsAsync(deletePaths, cancellationToken);
            }

            if (changedChunks.Count > 0)
            {
                _progressReporter.Report($"Upserting {changedChunks.Count} new/updated chunks...");
                await _knowledgeVectorStore.UpsertAsync(changedChunks, cancellationToken);
            }
        }
        else
        {
            _progressReporter.Report("Updating in-memory vector store...");
            await _knowledgeVectorStore.ReplaceAllAsync(newAllChunks, cancellationToken);
        }

        await SaveStateAsync(discoveredFiles, newAllChunks, cancellationToken);
        _progressReporter.Report("Incremental indexing completed.");

        return BuildStatsFromChunks(newAllChunks);
    }

    private async Task<IReadOnlyList<KnowledgeChunk>> BuildChunksForFilesAsync(
        IReadOnlyList<FileSnapshot> files,
        AppConfig config,
        int startIndex,
        int totalFiles,
        CancellationToken cancellationToken)
    {
        var chunks = new List<KnowledgeChunk>();

        for (int fileOffset = 0; fileOffset < files.Count; fileOffset++)
        {
            FileSnapshot file = files[fileOffset];
            cancellationToken.ThrowIfCancellationRequested();

            _progressReporter.Report($"[{startIndex + fileOffset + 1}/{startIndex + totalFiles}] Reading {file.Path}");

            string text = await _documentTextExtractor.ExtractTextAsync(file.Path, cancellationToken);
            if (string.IsNullOrWhiteSpace(text))
            {
                _progressReporter.Report("  Skipped (no extractable text).");
                continue;
            }

            IReadOnlyList<string> splitChunks = _textChunker.Split(text);
            _progressReporter.Report($"  Extracted and split into {splitChunks.Count} chunks.");

            var nonEmptyChunks = splitChunks
                .Select((chunkText, chunkIndex) => new { ChunkText = chunkText, ChunkIndex = chunkIndex })
                .Where(item => !string.IsNullOrWhiteSpace(item.ChunkText))
                .ToList();

            int batchSize = Math.Max(1, config.EmbeddingBatchSize);
            for (int start = 0; start < nonEmptyChunks.Count; start += batchSize)
            {
                var batch = nonEmptyChunks.Skip(start).Take(batchSize).ToList();
                IReadOnlyList<string> batchTexts = batch.Select(item => item.ChunkText).ToList();
                IReadOnlyList<float[]> embeddings = await _textEmbeddingService.EmbedBatchAsync(batchTexts, cancellationToken);

                for (int i = 0; i < batch.Count; i++)
                {
                    chunks.Add(new KnowledgeChunk
                    {
                        PointId = ChunkIdGenerator.Create(file.Path, batch[i].ChunkIndex),
                        SourceName = Path.GetFileName(file.Path),
                        SourcePath = file.Path,
                        ChunkIndex = batch[i].ChunkIndex,
                        Text = batch[i].ChunkText,
                        Embedding = embeddings[i],
                    });

                    if (chunks.Count % 100 == 0)
                    {
                        _progressReporter.Report($"  Progress: {chunks.Count} chunks embedded so far in this pass.");
                    }
                }
            }
        }

        return chunks;
    }

    private static void NormalizePointIds(List<KnowledgeChunk> chunks)
    {
        for (int i = 0; i < chunks.Count; i++)
        {
            KnowledgeChunk chunk = chunks[i];
            if (chunk.PointId > 0)
            {
                continue;
            }

            chunks[i] = new KnowledgeChunk
            {
                PointId = ChunkIdGenerator.Create(chunk.SourcePath, chunk.ChunkIndex),
                SourceName = chunk.SourceName,
                SourcePath = chunk.SourcePath,
                ChunkIndex = chunk.ChunkIndex,
                Text = chunk.Text,
                Embedding = chunk.Embedding,
            };
        }
    }

    private async Task SaveStateAsync(
        IReadOnlyList<FileSnapshot> files,
        IReadOnlyList<KnowledgeChunk> chunks,
        CancellationToken cancellationToken)
    {
        var state = new PersistedKnowledgeIndex
        {
            GeneratedUtc = DateTimeOffset.UtcNow,
            Files = files.ToList(),
            Chunks = chunks.ToList(),
        };

        _progressReporter.Report("Saving ingestion state...");
        await _knowledgeIngestionStateStore.SaveAsync(state, cancellationToken);
    }

    private static KnowledgeStoreStats BuildStatsFromChunks(IReadOnlyList<KnowledgeChunk> chunks)
    {
        int documents = chunks
            .Select(chunk => chunk.SourcePath)
            .Distinct(StringComparer.Ordinal)
            .Count();

        return new KnowledgeStoreStats(chunks.Count, documents);
    }
}
