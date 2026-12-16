using MgmAiResort.Core.Knowledge;

namespace MgmAiResort.Web;

/// <summary>Reads, chunks, embeds and indexes the restaurant PDFs when the app starts.</summary>
public sealed class MenuIngestionService(MenuKnowledgeBase knowledge, IConfiguration configuration) : BackgroundService
{
    public static string MenuFolder(IConfiguration configuration) =>
        configuration["Resort:MenuFolder"] is { Length: > 0 } folder
            ? folder
            : Path.Combine(AppContext.BaseDirectory, "data", "menus");

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        knowledge.IngestAsync(MenuFolder(configuration), stoppingToken);
}
