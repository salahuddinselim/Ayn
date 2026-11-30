using System;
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
        // No clipboard or notes context: the chat sends only what the user typed in this conversation.
        var turn = await _agent.RunAsync(conversationId, text, null, ct, onToken, recordUserTurn).ConfigureAwait(false);
        return turn.Text;
    }
}
