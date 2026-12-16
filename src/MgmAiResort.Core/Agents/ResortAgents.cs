using System.Diagnostics;
using System.Text.Json;
using MgmAiResort.Core.Domain;
using MgmAiResort.Core.Knowledge;
using MgmAiResort.Core.Tools;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace MgmAiResort.Core.Agents;

/// <summary>
/// Builds the agent swarm for one guest session.
///
///                       ResortConcierge (supervisor)
///      ┌──────────┬───────────┬──────────┬───────────┬──────────────┐
///   Hotel      Dining  ──►  Casino     Spa ──► Dining   Entertainment ──► Dining, Casino   GuestServices
///
/// Every specialist is a ChatClientAgent with its own line-of-business tools. Agents are exposed to other
/// agents with AsAIFunction(), which is what lets the supervisor route and lets departments consult each other.
/// Every agent is wrapped with Agent Framework middleware (run + function invocation) that feeds the live activity trace.
/// </summary>
public sealed class ResortAgents
{
    private static readonly JsonSerializerOptions TraceJson = new(AIJsonUtilities.DefaultOptions) { WriteIndented = false };

    private readonly IChatClient _chatClient;
    private readonly ActivityFeed _feed;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ResortContextProvider _contextProvider;

    public ResortAgents(
        IChatClient chatClient,
        ResortState state,
        GuestContext guest,
        MenuKnowledgeBase knowledge,
        ActivityFeed feed,
        ILoggerFactory loggerFactory)
    {
        // Let an agent run several tool calls from one model turn concurrently, so the concierge can
        // query Hotel and Dining (or Spa and Box Office) in parallel. ChatClientAgent reuses this
        // FunctionInvokingChatClient instead of adding its own.
        _chatClient = chatClient.GetService<FunctionInvokingChatClient>() is not null
            ? chatClient
            : chatClient.AsBuilder()
                .UseFunctionInvocation(loggerFactory, f =>
                {
                    f.AllowConcurrentInvocation = true;
                    f.MaximumIterationsPerRequest = 15;
                })
                .Build();
        _feed = feed;
        _loggerFactory = loggerFactory;
        _contextProvider = new ResortContextProvider(state.Clock, guest);

        // Leaf agents first, then the agents that consult them, then the supervisor.
        Casino = Build(ResortDepartments.Casino, AgentInstructions.CasinoDescription, AgentInstructions.Casino,
            new CasinoTools(state, guest).AsTools());

        Hotel = Build(ResortDepartments.Hotel, AgentInstructions.HotelDescription, AgentInstructions.Hotel,
            new HotelTools(state, guest).AsTools());

        GuestServices = Build(ResortDepartments.GuestServices, AgentInstructions.GuestServicesDescription, AgentInstructions.GuestServices,
            new GuestServicesTools(state, guest).AsTools());

        Dining = Build(ResortDepartments.Dining, AgentInstructions.DiningDescription, AgentInstructions.Dining,
            [.. new DiningTools(state, guest, knowledge).AsTools(), Casino.AsAIFunction()]);

        Spa = Build(ResortDepartments.Spa, AgentInstructions.SpaDescription, AgentInstructions.Spa,
            [.. new SpaTools(state, guest).AsTools(), Dining.AsAIFunction()]);

        Entertainment = Build(ResortDepartments.Entertainment, AgentInstructions.EntertainmentDescription, AgentInstructions.Entertainment,
            [.. new EntertainmentTools(state, guest).AsTools(), Dining.AsAIFunction(), Casino.AsAIFunction()]);

        Specialists = new Dictionary<string, AIAgent>
        {
            [ResortDepartments.Hotel] = Hotel,
            [ResortDepartments.Dining] = Dining,
            [ResortDepartments.Spa] = Spa,
            [ResortDepartments.Casino] = Casino,
            [ResortDepartments.Entertainment] = Entertainment,
            [ResortDepartments.GuestServices] = GuestServices,
        };

        // The supervisor only has the department agents as tools.
        Concierge = Build(ResortDepartments.Concierge, AgentInstructions.ConciergeDescription, AgentInstructions.Concierge,
            Specialists.Values.Select(a => (AITool)a.AsAIFunction()).ToList());

        Triage = Build("Triage", "Splits a guest message into department tasks.", AgentInstructions.Triage, []);
        Composer = Build("ConciergeComposer", "Merges department answers into one reply.", AgentInstructions.Composer, []);
    }

    public AIAgent Concierge { get; }
    public AIAgent Hotel { get; }
    public AIAgent Dining { get; }
    public AIAgent Spa { get; }
    public AIAgent Casino { get; }
    public AIAgent Entertainment { get; }
    public AIAgent GuestServices { get; }

    /// <summary>Workflow mode: structured-output triage step and the final answer composer.</summary>
    public AIAgent Triage { get; }
    public AIAgent Composer { get; }

    public IReadOnlyDictionary<string, AIAgent> Specialists { get; }

    private AIAgent Build(string name, string description, string instructions, IList<AITool> tools)
    {
        var agent = _chatClient.AsAIAgent(new ChatClientAgentOptions
        {
            Name = name,
            Description = description,
            ChatOptions = new ChatOptions
            {
                Instructions = instructions,
                Tools = tools,
                AllowMultipleToolCalls = tools.Count > 0 ? true : null,
            },
            AIContextProviders = [_contextProvider],
        }, _loggerFactory);

        return agent
            .AsBuilder()
            .Use(TraceFunctionCallAsync)   // function-invocation middleware: every tool call and every agent-to-agent delegation
            .Use((messages, session, options, next, ct) => TraceAgentRunAsync(name, messages, session, options, next, ct))  // run middleware
            .Build();
    }

    /// <summary>Agent run middleware. Tracks nesting depth so the UI can draw the delegation tree.</summary>
    private async Task TraceAgentRunAsync(
        string agentName,
        IEnumerable<ChatMessage> messages,
        AgentSession? session,
        AgentRunOptions? options,
        Func<IEnumerable<ChatMessage>, AgentSession?, AgentRunOptions?, CancellationToken, Task> next,
        CancellationToken cancellationToken)
    {
        var depth = ActivityFeed.Depth + 1;
        ActivityFeed.Depth = depth;

        var input = messages.LastOrDefault(m => m.Role == ChatRole.User)?.Text;
        _feed.Publish(TraceKind.AgentStarted, agentName, "started", input, depth: depth);
        var sw = Stopwatch.StartNew();
        try
        {
            await next(messages, session, options, cancellationToken);
            _feed.Publish(TraceKind.AgentCompleted, agentName, "finished", duration: sw.Elapsed, depth: depth);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _feed.Publish(TraceKind.Error, agentName, "failed", ex.Message, sw.Elapsed, depth);
            throw;
        }
    }

    /// <summary>Function invocation middleware. Sees both plain tools and other agents invoked as tools.</summary>
    private async ValueTask<object?> TraceFunctionCallAsync(
        AIAgent callingAgent,
        FunctionInvocationContext context,
        Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next,
        CancellationToken cancellationToken)
    {
        var caller = callingAgent.Name ?? "agent";
        var function = context.Function.Name;
        var isDelegation = Specialists?.ContainsKey(function) == true;
        var depth = ActivityFeed.Depth;

        var args = isDelegation
            ? string.Join(" ", context.Arguments.Values.Select(v => v?.ToString()))
            : JsonSerializer.Serialize(context.Arguments, TraceJson);

        _feed.Publish(isDelegation ? TraceKind.Delegation : TraceKind.ToolCall, caller, function, args, depth: depth);
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await next(context, cancellationToken);
            _feed.Publish(isDelegation ? TraceKind.DelegationResult : TraceKind.ToolResult, caller, function, Describe(result), sw.Elapsed, depth);
            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _feed.Publish(TraceKind.Error, caller, function, ex.Message, sw.Elapsed, depth);
            throw;
        }
    }

    private static string? Describe(object? result) => result switch
    {
        null => null,
        string s => s,
        AgentResponse r => r.Text,
        JsonElement j => j.ValueKind == JsonValueKind.String ? j.GetString() : j.GetRawText(),
        _ => JsonSerializer.Serialize(result, TraceJson),
    };
}
