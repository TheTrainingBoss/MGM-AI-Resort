namespace MgmAiResort.Core.Orchestration;

public interface IResortOrchestrator
{
    string Name { get; }

    string Description { get; }

    /// <summary>Answers a guest message, streaming the reply text as it is produced.</summary>
    IAsyncEnumerable<string> AskAsync(string message, CancellationToken cancellationToken = default);

    /// <summary>Forgets the conversation.</summary>
    void Reset();
}
