using System.Text;
using Microsoft.Extensions.AI;

namespace MgmAiResort.Core.Knowledge;

/// <summary>
/// Offline fallback embedder (feature hashing of words and word pairs). It is keyword-level, not
/// truly semantic, but it lets the PDF search work on stage even if no embedding deployment is configured.
/// </summary>
public sealed class LocalHashingEmbeddingGenerator(int dimensions = MenuChunk.Dimensions) : IEmbeddingGenerator<string, Embedding<float>>
{
    private static readonly HashSet<string> StopWords =
        ["the", "a", "an", "and", "or", "of", "to", "in", "on", "for", "with", "at", "is", "are", "be", "by", "our", "your", "we", "you", "it", "from", "what", "do", "does", "any"];

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        var result = new GeneratedEmbeddings<Embedding<float>>();
        foreach (var value in values)
        {
            result.Add(new Embedding<float>(Embed(value)) { ModelId = "local-hashing" });
        }

        return Task.FromResult(result);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType == typeof(EmbeddingGeneratorMetadata) ? new EmbeddingGeneratorMetadata("local-hashing", null, "local-hashing", dimensions) : null;

    public void Dispose() { }

    private float[] Embed(string text)
    {
        var vector = new float[dimensions];
        var tokens = Tokenize(text);
        for (var i = 0; i < tokens.Count; i++)
        {
            Add(vector, tokens[i], 1f);
            if (i + 1 < tokens.Count) Add(vector, tokens[i] + "_" + tokens[i + 1], 0.5f);
        }

        var norm = MathF.Sqrt(vector.Sum(v => v * v));
        if (norm > 0) for (var i = 0; i < vector.Length; i++) vector[i] /= norm;
        return vector;
    }

    private void Add(float[] vector, string token, float weight)
    {
        uint hash = 2166136261;
        foreach (var c in token) { hash ^= c; hash *= 16777619; }
        vector[hash % (uint)dimensions] += (hash & 0x80000000) == 0 ? weight : -weight;
    }

    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var sb = new StringBuilder();
        foreach (var ch in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch)) { sb.Append(ch); continue; }
            Flush();
        }

        Flush();
        return tokens;

        void Flush()
        {
            if (sb.Length == 0) return;
            var word = sb.ToString();
            sb.Clear();
            if (StopWords.Contains(word)) return;
            // Very light stemming so "tacos" matches "taco".
            if (word.Length > 4 && word.EndsWith('s') && !word.EndsWith("ss")) word = word[..^1];
            tokens.Add(word);
        }
    }
}
