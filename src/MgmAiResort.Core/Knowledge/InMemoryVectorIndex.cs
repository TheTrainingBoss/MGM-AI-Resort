using System.Numerics.Tensors;

namespace MgmAiResort.Core.Knowledge;

/// <summary>
/// A deliberately small in-memory vector index: brute-force cosine similarity with SIMD-accelerated
/// TensorPrimitives. A few hundred menu chunks search in microseconds. Swap for Azure AI Search,
/// Cosmos DB or PostgreSQL pgvector in production.
/// </summary>
public sealed class InMemoryVectorIndex
{
    private readonly Lock _gate = new();
    private readonly List<MenuChunk> _chunks = [];

    public int Count
    {
        get { lock (_gate) { return _chunks.Count; } }
    }

    public void Upsert(IEnumerable<MenuChunk> chunks)
    {
        lock (_gate)
        {
            foreach (var chunk in chunks)
            {
                _chunks.RemoveAll(c => c.Id == chunk.Id);
                _chunks.Add(chunk);
            }
        }
    }

    public IReadOnlyList<(MenuChunk Chunk, double Score)> Search(ReadOnlyMemory<float> query, int top, Func<MenuChunk, bool>? filter = null)
    {
        List<MenuChunk> candidates;
        lock (_gate) { candidates = filter is null ? [.. _chunks] : _chunks.Where(filter).ToList(); }

        return candidates
            .Select(c => (Chunk: c, Score: (double)TensorPrimitives.CosineSimilarity(query.Span, c.Embedding.Span)))
            .OrderByDescending(x => x.Score)
            .Take(top)
            .ToList();
    }
}
