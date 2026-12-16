using System.Text;
using MgmAiResort.Core.Domain;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace MgmAiResort.Core.Knowledge;

/// <summary>
/// Retrieval-augmented generation over the restaurant PDFs: each restaurant publishes a small PDF
/// (menu, happy hour, hours of operation). At startup the PDFs are read with PdfPig, chunked,
/// embedded with Azure OpenAI (Microsoft.Extensions.AI IEmbeddingGenerator) and stored in an in-memory vector index.
/// </summary>
public sealed class MenuKnowledgeBase
{
    private const int MaxChunkChars = 750;

    private readonly ResortState _state;
    private readonly ILogger<MenuKnowledgeBase> _logger;
    private readonly InMemoryVectorIndex _index = new();
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly EmbeddingGenerationOptions _embeddingOptions = new() { Dimensions = MenuChunk.Dimensions };
    private IEmbeddingGenerator<string, Embedding<float>> _embedder;
    private string _embeddingModel;

    public MenuKnowledgeBase(
        ResortState state,
        ILogger<MenuKnowledgeBase> logger,
        IEmbeddingGenerator<string, Embedding<float>>? azureEmbedder = null,
        string? azureEmbeddingModel = null)
    {
        _state = state;
        _logger = logger;
        _embedder = azureEmbedder ?? new LocalHashingEmbeddingGenerator();
        _embeddingModel = azureEmbedder is null ? "local hashing (offline fallback)" : $"Azure OpenAI {azureEmbeddingModel}";
        Status = new KnowledgeStatus(false, 0, 0, _embeddingModel, azureEmbedder is null ? "No AzureOpenAI:EmbeddingDeployment configured, using local keyword embeddings." : null);
    }

    public KnowledgeStatus Status { get; private set; }

    public Task Ready => _ready.Task;

    /// <summary>Reads every PDF in the folder, chunks it, embeds it and upserts it into the vector store.</summary>
    public async Task IngestAsync(string folder, CancellationToken cancellationToken = default)
    {
        try
        {
            var files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.pdf").OrderBy(f => f).ToArray() : [];
            if (files.Length == 0)
            {
                Status = Status with { Ready = true, Warning = $"No restaurant PDFs found in {folder}. Run tools/MgmAiResort.MenuPdfGenerator." };
                _logger.LogWarning("No restaurant PDFs found in {Folder}", folder);
                return;
            }

            var chunks = files.SelectMany(ReadPdf).ToList();
            try
            {
                await EmbedAsync(chunks, cancellationToken);
            }
            catch (Exception ex) when (_embedder is not LocalHashingEmbeddingGenerator)
            {
                _logger.LogWarning(ex, "Azure OpenAI embedding failed, falling back to local hashing embeddings.");
                _embedder = new LocalHashingEmbeddingGenerator();
                _embeddingModel = "local hashing (offline fallback)";
                Status = Status with { Warning = $"Azure embedding failed ({ex.GetType().Name}: {ex.Message}). Using local keyword embeddings." };
                await EmbedAsync(chunks, cancellationToken);
            }

            _index.Upsert(chunks);
            Status = Status with { Ready = true, Documents = files.Length, Chunks = chunks.Count, EmbeddingModel = _embeddingModel };
            _logger.LogInformation("Indexed {Chunks} chunks from {Files} restaurant PDFs using {Model}", chunks.Count, files.Length, _embeddingModel);
        }
        catch (Exception ex)
        {
            Status = Status with { Ready = true, Warning = $"Menu indexing failed: {ex.Message}" };
            _logger.LogError(ex, "Menu indexing failed");
        }
        finally
        {
            _ready.TrySetResult();
        }
    }

    public async Task<IReadOnlyList<MenuSearchHit>> SearchAsync(string query, string? restaurantId, int top, CancellationToken cancellationToken = default)
    {
        await _ready.Task.WaitAsync(TimeSpan.FromSeconds(60), cancellationToken);
        if (Status.Chunks == 0) return [];

        var embedding = await _embedder.GenerateAsync([query], _embeddingOptions, cancellationToken);
        var results = _index.Search(embedding[0].Vector, top, restaurantId is null ? null : c => c.RestaurantId == restaurantId);
        var hits = results
            .Select(r => new MenuSearchHit(r.Chunk.RestaurantId, r.Chunk.RestaurantName, r.Chunk.FileName, r.Chunk.Page, r.Chunk.Text, r.Score))
            .ToList();

        return hits;
    }

    private async Task EmbedAsync(List<MenuChunk> chunks, CancellationToken cancellationToken)
    {
        foreach (var batch in chunks.Chunk(16))
        {
            var vectors = await _embedder.GenerateAsync(batch.Select(c => c.Text), _embeddingOptions, cancellationToken);
            for (var i = 0; i < batch.Length; i++) batch[i].Embedding = vectors[i].Vector;
        }
    }

    private IEnumerable<MenuChunk> ReadPdf(string path)
    {
        var fileName = Path.GetFileName(path);
        var restaurantId = Path.GetFileNameWithoutExtension(path);
        var restaurantName = _state.FindRestaurant(restaurantId)?.Name ?? restaurantId;

        using var document = PdfDocument.Open(path);
        var chunks = new List<MenuChunk>();
        foreach (var page in document.GetPages())
        {
            var text = ContentOrderTextExtractor.GetText(page);
            var index = 0;
            foreach (var body in ChunkText(text))
            {
                chunks.Add(new MenuChunk
                {
                    Id = $"{restaurantId}-p{page.Number}-{index++}",
                    RestaurantId = restaurantId,
                    RestaurantName = restaurantName,
                    FileName = fileName,
                    Page = page.Number,
                    // Prefix every chunk with the restaurant so the embedding carries that context.
                    Text = $"[{restaurantName}]\n{body}",
                });
            }
        }

        _logger.LogInformation("Read {File}: {Count} chunks", fileName, chunks.Count);
        return chunks;
    }

    /// <summary>
    /// Section-aware chunking: a line in ALL CAPS starts a new section (the menus use headings like
    /// "HAPPY HOUR" or "HOURS OF OPERATION"); long sections are split at line boundaries.
    /// </summary>
    internal static IEnumerable<string> ChunkText(string text)
    {
        var lines = text.Replace("\r", "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var current = new StringBuilder();
        var hasBody = false;
        string? heading = null;

        foreach (var line in lines)
        {
            var isHeading = line.Length is > 3 and < 60 && line.Any(char.IsLetter) && line == line.ToUpperInvariant();
            if (isHeading)
            {
                // Consecutive headings (page banner, restaurant name, "MENU", section) stay together.
                if (hasBody) { yield return current.ToString().Trim(); current.Clear(); hasBody = false; }
                heading = line;
                current.AppendLine(line);
                continue;
            }

            if (hasBody && current.Length + line.Length > MaxChunkChars)
            {
                yield return current.ToString().Trim();
                current.Clear();
                if (heading is not null) current.AppendLine(heading + " (continued)");
            }

            current.AppendLine(line);
            hasBody = true;
        }

        if (hasBody) yield return current.ToString().Trim();
    }
}
