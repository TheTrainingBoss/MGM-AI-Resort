using System.Runtime.CompilerServices;
using MgmAiResort.Core.Agents;
using Microsoft.Agents.AI;

namespace MgmAiResort.Core.Orchestration;

/// <summary>
/// Mode 1: supervisor pattern ("agents as tools").
/// The ResortConcierge agent keeps the conversation (AgentSession) and decides, turn by turn, which department
/// agents to call. Department agents can in turn consult each other, so the call graph is decided by the models.
/// </summary>
public sealed class SupervisorOrchestrator(ResortAgents agents, ActivityFeed feed) : IResortOrchestrator
{
    private AgentSession? _session;

    public string Name => "Supervisor (agents as tools)";

    public string Description => "The concierge agent routes each part of the question to department agents it calls as tools; departments consult each other.";

    public async IAsyncEnumerable<string> AskAsync(string message, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        _session ??= await agents.Concierge.CreateSessionAsync(cancellationToken);
        ActivityFeed.Depth = 0;
        feed.Publish(TraceKind.Question, "Guest", "asked", message, depth: 0);

        await foreach (var update in agents.Concierge.RunStreamingAsync(message, _session, cancellationToken: cancellationToken))
        {
            if (!string.IsNullOrEmpty(update.Text))
            {
                yield return update.Text;
            }
        }

        feed.Publish(TraceKind.Answer, ResortDepartments.Concierge, "answered", depth: 0);
    }

    public void Reset() => _session = null;
}
