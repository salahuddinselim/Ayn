using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WindowsBuddy.Extras;

/// <summary>
/// Google sign-in the way desktop apps do it: the user signs in in their own browser, Google redirects to
/// http://127.0.0.1:{port} on this PC, and the app exchanges the code using PKCE. No password is typed into Ayn,
/// no client secret is needed, and the tokens are stored encrypted on this PC only. Nothing goes to an Ayn server.
/// </summary>
public static class GoogleAuth
{
    public const string Scopes = "https://www.googleapis.com/auth/calendar.readonly https://www.googleapis.com/auth/gmail.readonly";
    private const string AuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    /// <summary>Opens the browser, waits for the loopback redirect, and stores the refresh token encrypted.</summary>
    public static async Task<bool> SignInAsync(string clientId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(clientId)) throw new InvalidOperationException("Add your Google client ID first.");

        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var state = Base64Url(RandomNumberGenerator.GetBytes(16));
        int port = FreePort();
        var redirect = $"http://127.0.0.1:{port}/";

        using var listener = new HttpListener();
        listener.Prefixes.Add(redirect);
        listener.Start();

        var url = AuthEndpoint + "?" + string.Join("&",
            "client_id=" + Uri.EscapeDataString(clientId),
            "redirect_uri=" + Uri.EscapeDataString(redirect),
            "response_type=code",
            "scope=" + Uri.EscapeDataString(Scopes),
            "code_challenge=" + challenge,
            "code_challenge_method=S256",
            "access_type=offline",
            "prompt=consent",
            "state=" + state);
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

        // Wait for the browser to come back to 127.0.0.1 (up to 3 minutes). Another local program can hit the port
        // first, so requests without the right state are answered and ignored until the real redirect arrives.
        var deadline = Task.Delay(TimeSpan.FromMinutes(3), ct);
        string code;
        while (true)
        {
            var contextTask = listener.GetContextAsync();
            var finished = await Task.WhenAny(contextTask, deadline);
            if (finished != contextTask) throw new TimeoutException("Sign-in was not finished in the browser.");
            var ctx = await contextTask;

            var query = ctx.Request.QueryString;
            bool stateMatches = string.Equals(query["state"], state, StringComparison.Ordinal);
            code = stateMatches ? query["code"] : null;
            string page = !stateMatches
                ? "This sign-in link did not come from Ayn. You can close this tab."
                : string.IsNullOrEmpty(code)
                    ? "Sign-in was cancelled. You can close this tab."
                    : "Ayn is connected. You can close this tab.";
            var bytes = Encoding.UTF8.GetBytes("<html><body style='font-family:Segoe UI;padding:40px'><h2>" + page + "</h2></body></html>");
            ctx.Response.ContentType = "text/html";
            ctx.Response.ContentLength64 = bytes.Length;
            await ctx.Response.OutputStream.WriteAsync(bytes, ct);
            ctx.Response.Close();
            if (stateMatches) break;
        }

        if (string.IsNullOrEmpty(code)) return false;

        var form = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["code"] = code,
            ["code_verifier"] = verifier,
            ["grant_type"] = "authorization_code",
            ["redirect_uri"] = redirect
        };
        using var resp = await Http.PostAsync(TokenEndpoint, new FormUrlEncodedContent(form), ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("Google did not accept the sign-in: " + Short(body));

        using var doc = JsonDocument.Parse(body);
        var refresh = doc.RootElement.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;
        var access = doc.RootElement.GetProperty("access_token").GetString();
        int expires = doc.RootElement.TryGetProperty("expires_in", out var ex) ? ex.GetInt32() : 3600;
        if (string.IsNullOrEmpty(refresh)) throw new InvalidOperationException("Google did not return a refresh token. Try connecting again.");

        var cfg = AynExtrasService.Instance.Config;
        cfg.GoogleClientId = clientId;
        cfg.GoogleRefreshToken = SecretStore.Protect(refresh);
        cfg.GoogleConnected = true;
        cfg.Save();
        Cache(access, expires);
        return true;
    }

    /// <summary>Returns a valid access token, refreshing it from the encrypted refresh token when needed.</summary>
    public static async Task<string> AccessTokenAsync(CancellationToken ct = default)
    {
        if (_access != null && DateTime.UtcNow < _accessExpires) return _access;
        var cfg = AynExtrasService.Instance.Config;
        var refresh = SecretStore.Unprotect(cfg.GoogleRefreshToken);
        if (string.IsNullOrEmpty(refresh) || string.IsNullOrEmpty(cfg.GoogleClientId))
            throw new InvalidOperationException("Not connected to Google.");

        var form = new Dictionary<string, string>
        {
            ["client_id"] = cfg.GoogleClientId,
            ["refresh_token"] = refresh,
            ["grant_type"] = "refresh_token"
        };
        using var resp = await Http.PostAsync(TokenEndpoint, new FormUrlEncodedContent(form), ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("Google sign-in expired. Connect again.");
        using var doc = JsonDocument.Parse(body);
        var access = doc.RootElement.GetProperty("access_token").GetString();
        int expires = doc.RootElement.TryGetProperty("expires_in", out var ex) ? ex.GetInt32() : 3600;
        Cache(access, expires);
        return access;
    }

    /// <summary>Removes the stored tokens from this PC. The grant on Google's side can be removed at myaccount.google.com.</summary>
    public static void Disconnect()
    {
        var cfg = AynExtrasService.Instance.Config;
        cfg.GoogleRefreshToken = "";
        cfg.GoogleConnected = false;
        cfg.Save();
        _access = null;
    }

    private static string _access;
    private static DateTime _accessExpires;

    private static void Cache(string access, int expiresIn)
    {
        _access = access;
        _accessExpires = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 60));
    }

    /// <summary>Authorized GET with the user's own token. Returns the JSON body.</summary>
    public static async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct = default)
    {
        var token = await AccessTokenAsync(ct);
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        using var resp = await Http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("Google request failed: " + Short(body));
        return JsonDocument.Parse(body);
    }

    private static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        int port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    private static string Base64Url(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Short(string s) => s.Length > 160 ? s.Substring(0, 160) : s;
}
