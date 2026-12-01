using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using WindowsBuddy.Core;
using WindowsBuddy.Services;

namespace WindowsBuddy.Extras.AgentBridge;

public sealed record AgentRequest(string Id, string Agent, string Tool, string Summary, string Cwd);

public sealed record AgentNotice(string Agent, string Message);

/// <summary>
/// Loopback-only bridge between agent hooks and Ayn. It listens on 127.0.0.1 and requires a per-install token.
/// A permission request opens Ayn's approval card. The user's Allow or Deny is returned to the hook. If the user
/// does not answer within <see cref="DecisionWait"/>, the reply is "ask", so the agent shows its own prompt.
/// Nothing leaves this PC.
/// </summary>
public sealed class AgentBridgeServer
{
    public const int DefaultPort = 48912;
    private static int _port = DefaultPort;

    /// <summary>
    /// Active loopback port. Production uses <see cref="DefaultPort"/>; tests can point both the
    /// listener and the hook client at a free ephemeral port so a running Ayn never collides.
    /// </summary>
    public static int Port
    {
        get => System.Threading.Volatile.Read(ref _port);
        set => System.Threading.Volatile.Write(ref _port, value > 0 ? value : DefaultPort);
    }

    public static readonly TimeSpan DecisionWait = TimeSpan.FromSeconds(20);

    public static readonly AgentBridgeServer Instance = new();

    private HttpListener _listener;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

    public event Action<AgentRequest> RequestReceived;
    public event Action<AgentNotice> NoticeReceived;

    /// <summary>Called by the approval card. Decision is "allow" or "deny". Only the first answer counts.</summary>
    public bool Decide(string id, string decision)
    {
        if (decision != "allow" && decision != "deny") return false;
        return _pending.TryGetValue(id, out var tcs) && tcs.TrySetResult(decision);
    }

    public bool IsRunning => _listener != null && _listener.IsListening;

    public static string TokenPath => Path.Combine(AppPaths.DataDir, "bridge-token.txt");

    /// <summary>Creates the token once. The file lives in the user's own AppData folder.</summary>
    public static string EnsureToken()
    {
        Directory.CreateDirectory(AppPaths.DataDir);
        if (File.Exists(TokenPath))
        {
            var existing = File.ReadAllText(TokenPath).Trim();
            if (existing.Length >= 32) return existing;
        }
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        File.WriteAllText(TokenPath, token);
        return token;
    }

    public void Start()
    {
        if (IsRunning) return;
        var token = EnsureToken();
        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        try
        {
            _listener.Start();
        }
        catch (Exception ex)
        {
            _listener = null;
            TransactionLogger.Warn("Agent bridge could not listen on port " + Port + ": " + ex.Message);
            return;
        }
        _ = AcceptLoop(token);
    }

    public void Stop()
    {
        try { _listener?.Stop(); } catch { }
        try { _listener?.Close(); } catch { }
        _listener = null;
    }

    private async Task AcceptLoop(string token)
    {
        var listener = _listener;
        while (listener != null && listener.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = await listener.GetContextAsync(); }
            catch { return; }
            _ = Handle(ctx, token);
        }
    }

    private async Task Handle(HttpListenerContext ctx, string token)
    {
        try
        {
            if (ctx.Request.HttpMethod != "POST" || ctx.Request.Headers["X-Ayn-Token"] != token)
            {
                ctx.Response.StatusCode = 403;
                ctx.Response.Close();
                return;
            }

            using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
            var body = await reader.ReadToEndAsync();
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var path = ctx.Request.Url!.AbsolutePath;

            if (path == "/v1/permission")
            {
                var id = Guid.NewGuid().ToString("N");
                var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pending[id] = tcs;
                try
                {
                    RequestReceived?.Invoke(new AgentRequest(id,
                        Str(root, "agent", "Agent"), Str(root, "tool", "Tool"), Str(root, "summary", ""), Str(root, "cwd", "")));
                    var finished = await Task.WhenAny(tcs.Task, Task.Delay(DecisionWait));
                    var decision = finished == tcs.Task ? tcs.Task.Result : "ask";
                    await Reply(ctx, "{\"decision\":\"" + decision + "\"}");
                }
                finally
                {
                    _pending.TryRemove(id, out _);
                }
                return;
            }

            if (path == "/v1/notify")
            {
                NoticeReceived?.Invoke(new AgentNotice(Str(root, "agent", "Agent"), Str(root, "message", "")));
                ctx.Response.StatusCode = 204;
                ctx.Response.Close();
                return;
            }

            ctx.Response.StatusCode = 404;
            ctx.Response.Close();
        }
        catch
        {
            try { ctx.Response.StatusCode = 400; ctx.Response.Close(); } catch { }
        }
    }

    private static async Task Reply(HttpListenerContext ctx, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        ctx.Response.ContentType = "application/json";
        ctx.Response.ContentLength64 = bytes.Length;
        await ctx.Response.OutputStream.WriteAsync(bytes);
        ctx.Response.Close();
    }

    private static string Str(JsonElement root, string name, string fallback) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;
}

/// <summary>
/// Runs as "Ayn.exe agent-hook permission|notify". Claude sends the hook event on stdin. This client only reports
/// the event to Ayn and never writes a decision, so Claude always shows its own prompt. Any failure is silent.
/// </summary>
public static class AgentHookClient
{
    public static int Run(string[] args)
    {
        try
        {
            var mode = args.Length > 1 ? args[1] : "";
            using var stdin = Console.OpenStandardInput();
            using var reader = new StreamReader(stdin, Encoding.UTF8);
            return Process(mode, reader.ReadToEnd(), Console.Out);
        }
        catch
        {
            return 0; // never block the agent
        }
    }

    /// <summary>Handles one hook event. Writes the decision to <paramref name="stdout"/> only when the card answered.</summary>
    public static int Process(string mode, string hookJson, TextWriter stdout)
    {
        try
        {
            using var doc = JsonDocument.Parse(hookJson);
            var root = doc.RootElement;

            var tokenPath = AgentBridgeServer.TokenPath;
            if (!File.Exists(tokenPath)) return 0;
            var token = File.ReadAllText(tokenPath).Trim();

            using var http = new HttpClient { Timeout = mode == "permission" ? TimeSpan.FromSeconds(30) : TimeSpan.FromSeconds(5) };
            http.DefaultRequestHeaders.Add("X-Ayn-Token", token);

            if (mode == "permission")
            {
                var payload = JsonSerializer.Serialize(new
                {
                    agent = "Claude Code",
                    tool = Str(root, "tool_name", "Tool"),
                    summary = Summarize(root),
                    cwd = Str(root, "cwd", "")
                });
                var response = http.PostAsync($"http://127.0.0.1:{AgentBridgeServer.Port}/v1/permission",
                    new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
                var reply = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                using var answer = JsonDocument.Parse(reply);
                var decision = Str(answer.RootElement, "decision", "ask");
                WriteDecision(decision, stdout);
            }
            else if (mode == "notify")
            {
                var payload = JsonSerializer.Serialize(new
                {
                    agent = "Claude Code",
                    message = Str(root, "message", "Claude needs your attention")
                });
                http.PostAsync($"http://127.0.0.1:{AgentBridgeServer.Port}/v1/notify",
                    new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
            }
            return 0;
        }
        catch
        {
            return 0; // never block the agent
        }
    }

    /// <summary>
    /// Claude Code reads a decision from stdout as hookSpecificOutput. "ask" writes nothing, so Claude
    /// shows its own prompt.
    /// </summary>
    private static void WriteDecision(string decision, TextWriter stdout)
    {
        if (decision == "allow")
        {
            stdout.Write("{\"hookSpecificOutput\":{\"hookEventName\":\"PermissionRequest\",\"decision\":{\"behavior\":\"allow\"}}}");
        }
        else if (decision == "deny")
        {
            stdout.Write("{\"hookSpecificOutput\":{\"hookEventName\":\"PermissionRequest\",\"decision\":{\"behavior\":\"deny\",\"message\":\"Denied in Ayn\"}}}");
        }
        stdout.Flush();
    }

    private static string Summarize(JsonElement root)
    {
        if (root.TryGetProperty("tool_input", out var input) && input.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in new[] { "command", "file_path", "path", "url", "pattern" })
            {
                if (input.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String)
                {
                    var s = v.GetString() ?? "";
                    return s.Length > 240 ? s.Substring(0, 240) + "…" : s;
                }
            }
        }
        return "";
    }

    private static string Str(JsonElement root, string name, string fallback) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;
}
