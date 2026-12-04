using System;
using System.IO;
using Ayn.Agent;
using WindowsBuddy.Services;

namespace WindowsBuddy.Tools.Assistant;

/// <summary>
/// The one local user-memory store for this app. It lives under %LOCALAPPDATA%\Ayn\memory and is read by the
/// Assistant (chat commands and context) and by Settings → Learned About You.
/// </summary>
public static class UserMemoryService
{
    private static readonly Lazy<UserMemoryStore> _store =
        new(() => new UserMemoryStore(Path.Combine(AppPaths.DataDir, "memory", "user-memory.json")));

    public static UserMemoryStore Store => _store.Value;
}
