using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using MgmAiResort.Core.Agents;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;

namespace MgmAiResort.Core.Orchestration;

/// <summary>Structured output of the triage step.</summary>
public sealed class TriagePlan
{
    [Description("One task per department that must act. Empty when no department is needed.")]
    public List<DepartmentTask> Tasks { get; set; } = [];

    [Description("Short reply when no department is needed (greetings, thanks). Otherwise null.")]
    public string? DirectAnswer { get; set; }
}

public sealed class DepartmentTask
{
    [Description("Exactly one of: HotelFrontDesk, DiningConcierge, SpaWellness, CasinoHost, EntertainmentBoxOffice, GuestServices")]
    public string Department { get; set; } = string.Empty;

    [Description("Self-contained request for that department, including any details from the conversation.")]
    public string Request { get; set; } = string.Empty;
}

public sealed record DepartmentAnswer(string Department, string Request, string Answer);

/// <summary>
/// Mode 2: deterministic graph built with Microsoft.Agents.AI.Workflows.
///
///   [Triage] --(fan-out, only to the departments in the plan)--> [Hotel] [Dining] [Spa] [Casino] [Entertainment] [GuestServices]
///                                                                    \______\_____\____|_______/_______________/
///                                                                                      v
///                                                                                [Composer] --> output
///
/// The triage agent returns a typed plan (structured output), the selected departments run concurrently,
/// and the composer merges their answers. Department agents still consult each other through their tools.
/// </summary>
public sealed class WorkflowOrchestrator(ResortAgents agents, ActivityFeed feed) : IResortOrchestrator
{
    private const int HistoryTurns = 4;
    private readonly List<(string Guest, string Concierge)> _history = [];

    public string Name => "Workflow (fan-out / fan-in)";

    public string Description => "A Workflows graph: a triage agent produces a typed plan, selected departments run in parallel, a composer merges the answers.";

    public async IAsyncEnumerable<string> AskAsync(string message, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ActivityFeed.Depth = 0;
        feed.Publish(TraceKind.Question, "Guest", "asked", message, depth: 0);

        var workflow = BuildWorkflow(BuildTriageInput(message), message);

        string? answer = null;
        await using (var run = await InProcessExecution.RunStreamingAsync(workflow, message, cancellationToken: cancellationToken))
        {
            await foreach (var evt in run.WatchStreamAsync(cancellationToken))
            {
                switch (evt)
                {
                    case WorkflowOutputEvent output when output.Data is string text:
                        answer = text;
                        break;
                    case ExecutorInvokedEvent invoked:
                        feed.Publish(TraceKind.WorkflowStep, invoked.ExecutorId, "executor invoked", depth: 0);
                        break;
                    case WorkflowErrorEvent error:
                        feed.Publish(TraceKind.Error, "Workflow", "error", error.Data?.ToString(), depth: 0);
                        break;
                }
            }
        }

        answer ??= "I'm sorry, I could not complete that request. Please try again.";
        _history.Add((message, answer));
        if (_history.Count > HistoryTurns) _history.RemoveAt(0);

        feed.Publish(TraceKind.Answer, "Composer", "answered", depth: 0);
        yield return answer;
    }

    public void Reset() => _history.Clear();

    private Workflow BuildWorkflow(string triageInput, string guestMessage)
    {
        var departments = ResortDepartments.Specialists.ToList();
        TriagePlan plan = new();
        var answers = new List<DepartmentAnswer>();
        var gate = new Lock();

        // Executors that call YieldOutputAsync must declare their output types.
        Type[] yieldsText = [typeof(string)];

        // 1. Triage: structured output -> TriagePlan
        var triage = new FunctionExecutor<string, TriagePlan>("Triage", async (string _, IWorkflowContext context, CancellationToken ct) =>
        {
            var sw = Stopwatch.StartNew();
            var response = await agents.Triage.RunAsync<TriagePlan>(triageInput, cancellationToken: ct);
            plan = response.Result ?? new TriagePlan();
            plan.Tasks = plan.Tasks
                .Where(t => departments.Contains(t.Department))
                .GroupBy(t => t.Department).Select(g => g.First())
                .ToList();

            feed.Publish(TraceKind.Plan, "Triage",
                plan.Tasks.Count == 0 ? "no department needed" : $"plan: {string.Join(", ", plan.Tasks.Select(t => t.Department))}",
                string.Join("\n", plan.Tasks.Select(t => $"{t.Department}: {t.Request}")), sw.Elapsed, 0);

            if (plan.Tasks.Count == 0)
            {
                await context.YieldOutputAsync(plan.DirectAnswer ?? "How may I help you with your stay?", ct);
            }

            return plan;
        }, outputTypes: yieldsText).BindExecutor();

        // 2. One executor per department; each runs its specialist agent on its task.
        var departmentExecutors = departments.Select(name =>
            ExecutorBindingExtensions.BindAsExecutor<TriagePlan, DepartmentAnswer>(async (TriagePlan p, IWorkflowContext _, CancellationToken ct) =>
            {
                var task = p.Tasks.First(t => t.Department == name);
                ActivityFeed.Depth = 0;
                var response = await agents.Specialists[name].RunAsync(task.Request, cancellationToken: ct);
                return new DepartmentAnswer(name, task.Request, response.Text);
            }, name)).ToList();

        // 3. Composer: waits for every planned department, then writes the reply.
        var composer = new FunctionExecutor<DepartmentAnswer>("Composer", async (DepartmentAnswer answer, IWorkflowContext context, CancellationToken ct) =>
        {
            bool complete;
            lock (gate)
            {
                answers.Add(answer);
                complete = answers.Count == plan.Tasks.Count;
            }

            if (!complete) return;

            var prompt = new StringBuilder()
                .AppendLine($"Guest message: {guestMessage}")
                .AppendLine()
                .AppendLine("Department answers:");
            foreach (var a in answers) prompt.AppendLine($"### {ResortDepartments.Find(a.Department).DisplayName}\n{a.Answer}\n");

            ActivityFeed.Depth = 0;
            var reply = await agents.Composer.RunAsync(prompt.ToString(), cancellationToken: ct);
            await context.YieldOutputAsync(reply.Text, ct);
        }, outputTypes: yieldsText).BindExecutor();

        var builder = new WorkflowBuilder(triage)
            .WithName("MGM AI Resort concierge workflow")
            .AddFanOutEdge<TriagePlan>(triage, departmentExecutors,
                (p, _) => p is null ? [] : p.Tasks.Select(t => departments.IndexOf(t.Department)).Where(i => i >= 0).ToList());

        foreach (var executor in departmentExecutors)
        {
            builder.AddEdge(executor, composer);
        }

        return builder.WithOutputFrom(triage, composer).Build();
    }

    private string BuildTriageInput(string message)
    {
        if (_history.Count == 0) return message;
        var sb = new StringBuilder("Recent conversation:\n");
        foreach (var (g, c) in _history) sb.AppendLine($"Guest: {g}").AppendLine($"Concierge: {c}");
        sb.AppendLine().AppendLine($"New guest message: {message}");
        return sb.ToString();
    }
}
