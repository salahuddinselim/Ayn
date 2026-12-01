using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using WindowsBuddy.Extras.AgentBridge;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// The approval round trip over the loopback bridge: a card answer goes back to the hook, and silence means "ask".
/// Uses a free ephemeral loopback port so the tests are independent of a running Ayn instance.
/// </summary>
[Collection("AgentBridge")]
public class AgentBridgeDecisionTests : IDisposable
{
    public AgentBridgeDecisionTests()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        AgentBridgeServer.Port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
    }

    public void Dispose() => AgentBridgeServer.Port = AgentBridgeServer.DefaultPort;

    private static async Task<string> PostPermissionAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };
        http.DefaultRequestHeaders.Add("X-Ayn-Token", AgentBridgeServer.EnsureToken());
        var body = "{\"agent\":\"Claude Code\",\"tool\":\"Bash\",\"summary\":\"git status\",\"cwd\":\"C:\\\\x\"}";
        var response = await http.PostAsync($"http://127.0.0.1:{AgentBridgeServer.Port}/v1/permission",
            new StringContent(body, Encoding.UTF8, "application/json"));
        return await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Allow_FromTheCard_ReachesTheHook()
    {
        var server = AgentBridgeServer.Instance;
        server.Start();
        Action<AgentRequest> answer = r => Task.Run(async () => { await Task.Delay(300); server.Decide(r.Id, "allow"); });
        server.RequestReceived += answer;
        try
        {
            var reply = await PostPermissionAsync();
            Assert.Contains("\"decision\":\"allow\"", reply);
        }
        finally
        {
            server.RequestReceived -= answer;
            server.Stop();
        }
    }

    [Fact]
    public async Task Deny_FromTheCard_ReachesTheHook()
    {
        var server = AgentBridgeServer.Instance;
        server.Start();
        Action<AgentRequest> answer = r => Task.Run(async () => { await Task.Delay(300); server.Decide(r.Id, "deny"); });
        server.RequestReceived += answer;
        try
        {
            var reply = await PostPermissionAsync();
            Assert.Contains("\"decision\":\"deny\"", reply);
        }
        finally
        {
            server.RequestReceived -= answer;
            server.Stop();
        }
    }

    [Fact]
    public async Task NoAnswer_FallsBackToAsk()
    {
        var server = AgentBridgeServer.Instance;
        server.Start();
        var reply = await PostPermissionAsync();
        Assert.Contains("\"decision\":\"ask\"", reply);
        server.Stop();
    }

    [Fact]
    public void Decide_UnknownOrInvalid_IsRejected()
    {
        Assert.False(AgentBridgeServer.Instance.Decide("no-such-id", "allow"));
        Assert.False(AgentBridgeServer.Instance.Decide("no-such-id", "maybe"));
    }

    [Fact]
    public async Task Hook_PrintsAllow_OnlyWhenTheCardAllows()
    {
        var server = AgentBridgeServer.Instance;
        server.Start();
        Action<AgentRequest> answer = r => Task.Run(async () => { await Task.Delay(300); server.Decide(r.Id, "allow"); });
        server.RequestReceived += answer;
        try
        {
            using var stdout = new System.IO.StringWriter();
            AgentHookClient.Process("permission", "{\"tool_name\":\"Bash\",\"tool_input\":{\"command\":\"git status\"},\"cwd\":\"C:\\\\x\"}", stdout);
            Assert.Equal("{\"hookSpecificOutput\":{\"hookEventName\":\"PermissionRequest\",\"decision\":{\"behavior\":\"allow\"}}}", stdout.ToString());
        }
        finally
        {
            server.RequestReceived -= answer;
            server.Stop();
        }
    }

    [Fact]
    public async Task Hook_PrintsNothing_WhenNoAnswer()
    {
        var server = AgentBridgeServer.Instance;
        server.Start();
        try
        {
            using var stdout = new System.IO.StringWriter();
            await Task.Run(() => AgentHookClient.Process("permission", "{\"tool_name\":\"Bash\",\"tool_input\":{\"command\":\"ls\"}}", stdout));
            Assert.Equal("", stdout.ToString());
        }
        finally
        {
            server.Stop();
        }
    }}
