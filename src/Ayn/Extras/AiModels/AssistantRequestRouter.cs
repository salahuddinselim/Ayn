using System.Threading;
using System.Threading.Tasks;
using Ayn.Agent;
using WindowsBuddy.Tools.Assistant;

namespace WindowsBuddy.Extras.AiModels;

/// <summary>
/// The single deterministic entry point for text typed into the Assistant chat and text spoken to Ayn.
/// Both paths must make the same decision in the same order, in English, Bangla script or Banglish:
/// memory/PC/note commands, then grounded tools over the user's own data.
/// Only ordinary conversation is left to the local chat model.
/// </summary>
public static class AssistantRequestRouter
{
    /// <summary>Returns Ayn's reply, or null when the message is ordinary chat for the model.</summary>
    public static async Task<string> TryRunAsync(string text, UserMemoryStore memory, IPcActions pc,
        INoteWriter notes, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var action = await AssistantCommands.TryRunAsync(text, memory, pc, notes, ct).ConfigureAwait(false);
        if (action is not null) return action;

        var intent = AssistantRouter.Route(text);
        if (intent != AssistantIntent.Chat) return await AssistantTools.RunAsync(intent, text, ct).ConfigureAwait(false);

        return null;
    }
}
