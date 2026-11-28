using System.Text.RegularExpressions;

namespace Ayn.Agent;

/// <summary>
/// Strict allow-list for the gated powershell_sandbox tool. The command must be
/// a single, side-effect-free read of local state. Anything that can spawn a
/// process, download code, change policy or chain expressions is rejected.
/// </summary>
public static class SandboxCommandValidator
{
    private static readonly Regex Allowed = new(
        @"^(Get-(Date|ChildItem|Process|Item|Content|Location)|Test-Path|Where-Object|Select-Object|Measure-Object)(\s+[^\s;|&`$]+)*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly string[] ForbiddenTokens =
    {
        "iex", "invoke-expression", "start-process", "remove-item", "set-executionpolicy",
        "downloadstring", "webclient", "frombase64string", "add-type", "new-object",
        "set-content", "out-file", "stop-process", "taskkill", "reg ", "cmd.exe", "shutdown"
    };

    private static readonly char[] ForbiddenCharacters = { ';', '&', '|', '`', '$', '{', '}', '<', '>' };

    public static bool IsAllowed(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return false;
        var value = command.Trim();
        if (value.Length > 512) return false;
        if (value.IndexOfAny(ForbiddenCharacters) >= 0) return false;
        if (ForbiddenTokens.Any(t => value.Contains(t, StringComparison.OrdinalIgnoreCase))) return false;
        return Allowed.IsMatch(value);
    }
}
