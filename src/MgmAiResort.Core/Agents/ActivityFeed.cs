namespace MgmAiResort.Core.Agents;

public enum TraceKind
{
    Question,
    Plan,
    AgentStarted,
    AgentCompleted,
    Delegation,
    DelegationResult,
    ToolCall,
    ToolResult,
    WorkflowStep,
    Answer,
    Error,
}

public sealed record TraceEvent(
    DateTime Timestamp,
    TraceKind Kind,
    string Agent,
    string Title,
    string? Detail,
    int Depth,
    TimeSpan? Duration = null);

/// <summary>
/// Live trace of what the agent swarm is doing for the current conversation: which agents run,
/// who delegates to whom and which line-of-business tools are called. Fed by agent middleware,
/// rendered by the UI. One feed per browser session.
/// </summary>
public sealed class ActivityFeed
{
    private static readonly AsyncLocal<int> CurrentDepth = new();
    private readonly Lock _gate = new();
    private readonly List<TraceEvent> _events = [];

    public event Action<TraceEvent>? Published;

    /// <summary>Nesting depth of the agent call currently executing on this async flow.</summary>
    public static int Depth
    {
        get => CurrentDepth.Value;
        set => CurrentDepth.Value = value;
    }

    public IReadOnlyList<TraceEvent> Snapshot()
    {
        lock (_gate) { return _events.ToList(); }
    }

    public void Publish(TraceKind kind, string agent, string title, string? detail = null, TimeSpan? duration = null, int? depth = null)
    {
        var evt = new TraceEvent(DateTime.Now, kind, agent, title, Truncate(detail), depth ?? Depth, duration);
        lock (_gate) { _events.Add(evt); }
        Published?.Invoke(evt);
    }

    public void Clear()
    {
        lock (_gate) { _events.Clear(); }
    }

    private static string? Truncate(string? value) =>
        value is { Length: > 1200 } ? value[..1200] + " ..." : value;
}
