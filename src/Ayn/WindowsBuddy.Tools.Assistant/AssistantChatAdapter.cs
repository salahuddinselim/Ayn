using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ayn.Agent;
using WindowsBuddy.Extras;

namespace WindowsBuddy.Tools.Assistant;

/// <summary>Connects <see cref="ChatController"/> to the real local agent. Creates the agent only when first asked.</summary>
internal sealed class AssistantChatAdapter : IChatAgent
{
    private readonly AynAgentService _agent;

    private AssistantChatAdapter(AynAgentService agent) => _agent = agent;

    public static async Task<IChatAgent> CreateAsync(CancellationToken ct)
    {
        var host = await AynAgentHost.GetAsync(ct).ConfigureAwait(false);
        return new AssistantChatAdapter(host.Agent);
    }

    public async Task<string> RunAsync(string conversationId, string text, Action<string> onToken,
        bool recordUserTurn, CancellationToken ct)
    {
        // No clipboard or notes context. The only extra context is the user's own saved facts, and only while
        // "learn what you tell Ayn" is on (BuildSummary returns null when it is paused or empty).
        var memory = UserMemoryService.Store.BuildSummary();
        IReadOnlyList<string> context = memory is null ? null : new[] { memory };
        var turn = await _agent.RunAsync(conversationId, text, context, ct, onToken, recordUserTurn).ConfigureAwait(false);
        return turn.Text;
    }
}
