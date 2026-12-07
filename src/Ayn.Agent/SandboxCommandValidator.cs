namespace Ayn.Agent;

/// <summary>
/// Strict allow-list for the gated powershell_sandbox tool. The command must be
/// a single, side-effect-free read of local state. Anything that can spawn a
/// process, download code, change policy or chain expressions is rejected.
/// </summary>
/// <remarks>
/// The command is tokenised rather than matched against a blocklist: PowerShell runs
/// <c>(...)</c>, <c>$(...)</c>, <c>@(...)</c> and script blocks inside arguments, so every
/// character that can open an expression is refused. Only ASCII is accepted because
/// PowerShell treats Unicode dashes and quotes like their ASCII forms.
/// </remarks>
public static class SandboxCommandValidator
{
    private const int MaxLength = 512;
    private const int MaxTokens = 16;

    private static readonly HashSet<string> AllowedCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "Get-Date", "Get-ChildItem", "Get-Process", "Get-Item", "Get-Content", "Get-Location",
        "Test-Path", "Where-Object", "Select-Object", "Measure-Object",
    };

    // Full names only: PowerShell also accepts unambiguous prefixes (-Comp for -ComputerName),
    // so an exact match is what keeps -ComputerName, -Credential and -Stream out.
    private static readonly HashSet<string> AllowedParameters = new(StringComparer.OrdinalIgnoreCase)
    {
        "Name", "Path", "LiteralPath", "Filter", "Include", "Exclude", "Recurse", "Depth",
        "File", "Directory", "Hidden", "Force", "Id", "Format", "TotalCount", "Tail",
        "First", "Last", "PathType", "Property", "Sum", "Average", "Maximum", "Minimum",
    };

    public static bool IsAllowed(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return false;
        var value = command.Trim();
        if (value.Length > MaxLength) return false;
        foreach (var c in value)
        {
            if (!IsSafeChar(c)) return false;
        }

        var tokens = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length > MaxTokens) return false;
        if (!AllowedCommands.Contains(tokens[0])) return false;

        for (int i = 1; i < tokens.Length; i++)
        {
            var token = tokens[i];
            if (token[0] == '-')
            {
                if (!AllowedParameters.Contains(token.Substring(1))) return false;
            }
            else if (!IsSafeValue(token))
            {
                return false;
            }
        }
        return true;
    }

    private static bool IsSafeChar(char c) =>
        c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9')
          or ' ' or '-' or '_' or '.' or ':' or '\\' or '/' or '*' or '?';

    private static bool IsSafeValue(string token)
    {
        // UNC and device paths (\\host\share, //host, \\?\, \\.\) would reach the network or raw devices.
        if (token.Length >= 2 && IsSlash(token[0]) && IsSlash(token[1])) return false;
        // A colon is only allowed as a drive letter ("C:\..."): no Env:, HKLM:, Cert:, URLs or ADS streams.
        int colon = token.IndexOf(':');
        if (colon >= 0 && (colon != 1 || !char.IsAsciiLetter(token[0]) || token.IndexOf(':', 2) >= 0)) return false;
        return true;
    }

    private static bool IsSlash(char c) => c is '\\' or '/';
}
