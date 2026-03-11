# Document RAG Agent (Microsoft Agent Framework + Ollama)

This project is a C# Retrieval-Augmented Generation (RAG) chat app that:

- Uses **Microsoft Agent Framework** (`ChatClientAgent` + `TextSearchProvider`)
- Uses local **Ollama** for both inference and embeddings
- Indexes all supported documents under `/home/user/Downloads/EBooks`

## Architecture

The code is structured with Clean Architecture boundaries:

- `Domain`: core entities and pure domain rules (`KnowledgeChunk`, vector math).
- `Application`: use cases + interfaces (`KnowledgeIndexBuilder`, `KnowledgeSearchService`).
- `Infrastructure`: adapters for filesystem, EPUB/PDF extraction, Ollama embeddings, JSON persistence.
- `Program.cs` (composition root): wiring dependencies, agent setup, and CLI loop.

SOLID is applied by:

- Single Responsibility: extraction, chunking, embeddings, persistence, and search are separate classes.
- Open/Closed + DIP: use cases depend on interfaces (`ITextEmbeddingService`, `IKnowledgeVectorStore`, `IKnowledgeIngestionStateStore`, etc.).
- Interface Segregation: small focused abstractions per capability.

## Storage Abstraction

Persistence is now split into two ports so storage can be swapped without changing use cases:

- `IKnowledgeIngestionStateStore`: tracks ingestion metadata and chunk snapshots (currently JSON file).
- `IKnowledgeVectorStore`: stores searchable vectors and executes similarity search (currently in-memory implementation).

Current wiring in `Program.cs`:

- `JsonKnowledgeIngestionStateStore` for file-based state.
- `InMemoryKnowledgeVectorStore` for vector retrieval.
- `QdrantKnowledgeVectorStore` available via config for vector DB usage.

To move to a vector DB, implement `IKnowledgeVectorStore` (and optionally `IKnowledgeIngestionStateStore` if you want metadata there too), then replace composition-root wiring.

## Supported files

- `.pdf`
- `.epub`
- `.txt`
- `.md`

## 1) Pull Ollama models

```bash
ollama pull qwen2.5:3b
ollama pull nomic-embed-text
```

You can use different models via env vars below.

## 2) Build

```bash
dotnet build
```

## 3) Start Qdrant (Docker)

From repo root (`/home/user/Documents/DEV/MsAgentFw`):

```bash
docker compose -f docker-compose.qdrant.yml up -d
```

Using `make` from repo root:

```bash
make qdrant-up
```

Check health:

```bash
curl http://localhost:6333/healthz
```

## 4) Run

```bash
dotnet run
```

Defaults:

- `OLLAMA_ENDPOINT=http://localhost:11434`
- `OLLAMA_CHAT_MODEL=qwen2.5:3b`
- `OLLAMA_EMBED_MODEL=nomic-embed-text`
- `OLLAMA_TIMEOUT_SECONDS=1800`
- `DOCUMENT_FOLDER=/home/user/Downloads/EBooks`
- `VECTOR_STORE_PROVIDER=inmemory` (`inmemory` or `qdrant`)
- `QDRANT_ENDPOINT=http://localhost:6333`
- `QDRANT_COLLECTION=documents_rag`
- `RAG_EMBED_BATCH_SIZE=64` (increase for speed if your machine handles it)

Example with overrides:

```bash
OLLAMA_CHAT_MODEL=llama3.1:8b \
OLLAMA_EMBED_MODEL=nomic-embed-text \
DOCUMENT_FOLDER=/home/user/Downloads/EBooks \
dotnet run
```

Example using Qdrant vector DB:

```bash
VECTOR_STORE_PROVIDER=qdrant \
QDRANT_ENDPOINT=http://localhost:6333 \
QDRANT_COLLECTION=documents_rag \
dotnet run
```

Or load the provided env file:

```bash
set -a
source .env.qdrant
set +a
dotnet run
```

Using `make` from repo root:

```bash
make run-qdrant
```

Useful `make` targets:

- `make qdrant-up`
- `make qdrant-down`
- `make qdrant-ps`
- `make qdrant-logs`
- `make qdrant-health`

## Notes

- First run builds embeddings and persists a cache at:
  - `bin/Debug/net9.0/data/document-index.json`
- Index cache is automatically rebuilt when document files change.
- Type `exit` to quit the interactive chat.
