using MgmAiResort.Core.Domain;
using Microsoft.Agents.AI;

namespace MgmAiResort.Core.Agents;

/// <summary>
/// Agent Framework context provider: before every agent run it injects the resort clock and the
/// identity of the guest, so every agent in the swarm reasons about the same "tonight" and the same person
/// without the supervisor having to repeat it in each delegated request.
/// </summary>
public sealed class ResortContextProvider(ResortClock clock, GuestContext guest) : AIContextProvider
{
    protected override ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(new AIContext
        {
            Instructions =
                $"""
                 ## Live context
                 - Current resort time: {clock.Describe()}. "Tonight" means this evening, {clock.Today:dddd MMM d}.
                 - Guest you are serving: {guest.Describe()}
                 """,
        });
}
