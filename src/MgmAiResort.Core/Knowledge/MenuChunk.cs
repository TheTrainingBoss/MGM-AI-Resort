namespace MgmAiResort.Core.Knowledge;

/// <summary>One chunk of a restaurant PDF, stored in the vector store.</summary>
public sealed class MenuChunk
{
    public const int Dimensions = 1536;

    public string Id { get; set; } = string.Empty;

    public string RestaurantId { get; set; } = string.Empty;

    public string RestaurantName { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public int Page { get; set; }

    public string Text { get; set; } = string.Empty;

    public ReadOnlyMemory<float> Embedding { get; set; }
}

public sealed record MenuSearchHit(string RestaurantId, string RestaurantName, string FileName, int Page, string Text, double Score);

public sealed record KnowledgeStatus(bool Ready, int Documents, int Chunks, string EmbeddingModel, string? Warning);
