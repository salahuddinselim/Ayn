using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using QRCoder;

namespace WindowsBuddy.Tools.Drop.Host;

/// <summary>Settings the app sends to the Drop host as one JSON line on stdin.</summary>
public sealed class DropHostConfig
{
    public string Address { get; set; }
    public string[] Files { get; set; }
    public string Text { get; set; }
    public bool Receive { get; set; }
    public bool UsePin { get; set; }
    public string SaveFolder { get; set; }
}

/// <summary>
/// One Drop session: a small HTTP server on a private network address that a phone uses
/// to send files to this PC (receive) or to fetch files and text from it (send).
///
/// Runs inside Ayn.exe in host mode (started with <see cref="SwitchName"/>), so there is no
/// second program to build, sign or install. The app talks to it over stdin and stdout:
/// it writes one JSON config line, and the host writes one JSON event per line:
/// ready (QR as PNG, PIN), status, progress, received, sent, expired, error.
///
/// Security: binds only to a private or loopback IPv4 address; every request needs the random
/// token from the QR link; a wrong PIN is counted and the session ends after five tries;
/// uploads are size-limited and streamed to a temp file that is removed if the transfer breaks;
/// file names are sanitised and never overwrite existing files; the session expires.
/// </summary>
public sealed class DropHostSession : IDisposable
{
    /// <summary>Command-line switch that makes Ayn.exe run as the Drop host.</summary>
    public const string SwitchName = "--drop-host";

    public const long MaxFileBytes = 4L * 1024 * 1024 * 1024;
    public const int MaxPinAttempts = 5;
    public const int MaxHeaderBytes = 8192;

    private const int MaxConcurrentConnections = 8;
    // One address may hold only half the slots, so a single LAN device cannot lock the phone out.
    private const int MaxConnectionsPerAddress = 4;
    // Received files in one session, together, and the free space always left on the save drive.
    public const long MaxSessionBytes = 16L * 1024 * 1024 * 1024;
    public const long MinFreeBytesAfterUpload = 1L * 1024 * 1024 * 1024;
    private const int CopyBufferBytes = 81920;
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan HeaderTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SentGrace = TimeSpan.FromMilliseconds(1500);
    private static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private readonly DropHostConfig _config;
    private readonly Action<IDictionary<string, object>> _emit;
    private readonly TimeSpan _sessionLength;
    private readonly object _gate = new object();
    private readonly SemaphoreSlim _connections = new SemaphoreSlim(MaxConcurrentConnections);
    private readonly CancellationTokenSource _cts = new CancellationTokenSource();
    private readonly HashSet<int> _served = new HashSet<int>();
    private readonly ManualResetEventSlim _ended = new ManualResetEventSlim(false);
    private TcpListener _listener;
    private byte[] _tokenBytes = Array.Empty<byte>();
    private string _token = "";
    private string _pin = "";
    private int _wrongPins;
    private int _uploads;
    private long _receivedBytes;
    private readonly Dictionary<IPAddress, int> _perAddress = new Dictionary<IPAddress, int>();
    // The first device that presents the token. Later requests from any other address are refused, so a token
    // (and PIN) read off the network cannot be replayed from a second device.
    private IPAddress _client;
    private bool _connected;
    private bool _finished;

    public DropHostSession(DropHostConfig config, Action<IDictionary<string, object>> emit, TimeSpan? sessionLength = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _emit = emit ?? throw new ArgumentNullException(nameof(emit));
        _sessionLength = sessionLength ?? TimeSpan.FromMinutes(10);
        Validate(config);
    }

    /// <summary>The address the phone opens, including the token. Set by <see cref="Start"/>.</summary>
    public string Url { get; private set; } = "";

    /// <summary>The port the session listens on. Set by <see cref="Start"/>.</summary>
    public int Port { get; private set; }

    /// <summary>The PIN the phone must send with uploads, or empty when PINs are off.</summary>
    public string Pin => _pin;

    /// <summary>True once the session has emitted its final event (sent, expired or error).</summary>
    public bool Finished
    {
        get
        {
            lock (_gate)
            {
                return _finished;
            }
        }
    }

    public static void Validate(DropHostConfig config)
    {
        if (config == null) throw new ArgumentException("Missing settings.");
        if (!IPAddress.TryParse(config.Address ?? "", out var ip) || !IsPrivateOrLoopback(ip))
        {
            throw new ArgumentException("Drop only listens on a private network address.");
        }
        if (config.Receive)
        {
            if (string.IsNullOrWhiteSpace(config.SaveFolder)) throw new ArgumentException("No folder to save into.");
            return;
        }
        bool hasFiles = config.Files != null && config.Files.Length > 0;
        if (!hasFiles && string.IsNullOrEmpty(config.Text)) throw new ArgumentException("Nothing to send.");
        foreach (var file in config.Files ?? Array.Empty<string>())
        {
            if (!File.Exists(file)) throw new FileNotFoundException("A file to send is missing.", file);
        }
    }

    internal static bool IsPrivateOrLoopback(IPAddress ip)
    {
        if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        return b[0] == 127
            || b[0] == 10
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254);
    }

    /// <summary>Starts listening, emits the ready event with the QR code, and starts the expiry timer.</summary>
    public void Start()
    {
        var ip = IPAddress.Parse(_config.Address);
        _listener = new TcpListener(ip, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;

        _token = Base64UrlEncode(RandomNumberGenerator.GetBytes(16));
        _tokenBytes = Encoding.ASCII.GetBytes(_token);
        if (_config.UsePin)
        {
            _pin = RandomNumberGenerator.GetInt32(0, 10000).ToString("D4", CultureInfo.InvariantCulture);
        }
        Url = "http://" + ip + ":" + Port + "/" + _token + "/";

        using (var generator = new QRCodeGenerator())
        using (var data = generator.CreateQrCode(Url, QRCodeGenerator.ECCLevel.Q))
        {
            var png = new PngByteQRCode(data).GetGraphic(8);
            _emit(new Dictionary<string, object>
            {
                { "kind", "ready" },
                { "qr", Convert.ToBase64String(png) },
                { "url", Url },
                { "pin", _pin },
            });
        }

        _ = Task.Run(AcceptLoopAsync);
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(_sessionLength, _cts.Token).ConfigureAwait(false);
                Finish("expired", null);
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    /// <summary>Blocks until the session ends (sent, expired, error or stopped).</summary>
    public void WaitForEnd() => _ended.Wait();

    /// <summary>Stops listening without emitting an event. Safe to call more than once.</summary>
    public void Stop()
    {
        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        try
        {
            _listener?.Stop();
        }
        catch (Exception)
        {
        }
        _ended.Set();
    }

    public void Dispose()
    {
        Stop();
        _connections.Dispose();
        _cts.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                return;
            }
            _ = Task.Run(() => HandleClientAsync(client));
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        using (client)
        {
            var remote = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
            if (remote == null || !TryEnterAddress(remote)) return;
            try
            {
                if (!_connections.Wait(0)) return;
                // NetworkStream.ReadTimeout only applies to synchronous reads, so every async read gets a deadline.
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                try
                {
                    var stream = client.GetStream();
                    stream.WriteTimeout = (int)IdleTimeout.TotalMilliseconds;
                    idle.CancelAfter(HeaderTimeout);
                    var head = await ReadHeadAsync(stream, idle.Token).ConfigureAwait(false);
                    if (head == null)
                    {
                        await WriteTextAsync(stream, 400, "Bad Request", "Bad request.").ConfigureAwait(false);
                        return;
                    }
                    head.Remote = remote;
                    head.Idle = idle;
                    await RouteAsync(head, stream).ConfigureAwait(false);
                    await DrainAsync(stream, head).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // A dropped or stalled phone connection is normal; nothing to report to the user.
                }
                finally
                {
                    _connections.Release();
                }
            }
            finally
            {
                LeaveAddress(remote);
            }
        }
    }

    private bool TryEnterAddress(IPAddress remote)
    {
        lock (_gate)
        {
            if (_client != null && !_client.Equals(remote)) return false;
            _perAddress.TryGetValue(remote, out int count);
            if (count >= MaxConnectionsPerAddress) return false;
            _perAddress[remote] = count + 1;
            return true;
        }
    }

    private void LeaveAddress(IPAddress remote)
    {
        lock (_gate)
        {
            if (_perAddress.TryGetValue(remote, out int count))
            {
                if (count <= 1) _perAddress.Remove(remote);
                else _perAddress[remote] = count - 1;
            }
        }
    }

    /// <summary>Binds the session to the first address with a valid token. False when another device already holds it.</summary>
    private bool BindClient(IPAddress remote)
    {
        lock (_gate)
        {
            if (_client == null) _client = remote;
            return _client.Equals(remote);
        }
    }

    /// <summary>The host the QR link uses: this PC's address and the session port. A request must name exactly this host.</summary>
    public string ExpectedHost => (_config?.Address ?? "") + ":" + Port.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// True when a Host header names the expected host. A DNS-rebinding page or a proxy sends another host name, and
    /// the Wi-Fi share server already rejects those. Pure, so it is unit-tested.
    /// </summary>
    public static bool HostHeaderMatches(string hostHeader, string expectedHost) =>
        !string.IsNullOrEmpty(hostHeader) && !string.IsNullOrEmpty(expectedHost)
        && string.Equals(hostHeader.Trim(), expectedHost, StringComparison.OrdinalIgnoreCase);

    private async Task RouteAsync(RequestHead head, Stream stream)
    {
        head.Headers.TryGetValue("Host", out var hostHeader);
        if (!HostHeaderMatches(hostHeader, ExpectedHost))
        {
            await WriteTextAsync(stream, 404, "Not Found", "Not found.").ConfigureAwait(false);
            return;
        }

        var segments = head.Target.Split('?')[0].Split('/');
        // Expected: "", token, rest...
        if (segments.Length < 2 || segments[0].Length != 0 || !TokenMatches(segments[1]) || !BindClient(head.Remote))
        {
            await WriteTextAsync(stream, 404, "Not Found", "Not found.").ConfigureAwait(false);
            return;
        }
        MarkConnected();
        string rest = string.Join("/", segments.Skip(2));

        if (head.Method == "GET" && rest.Length == 0)
        {
            await WritePageAsync(stream).ConfigureAwait(false);
        }
        else if (head.Method == "GET" && rest.StartsWith("file/", StringComparison.Ordinal))
        {
            await ServeFileAsync(stream, rest.Substring(5)).ConfigureAwait(false);
        }
        else if (head.Method == "POST" && rest == "upload")
        {
            await ReceiveUploadAsync(head, stream).ConfigureAwait(false);
        }
        else
        {
            await WriteTextAsync(stream, 404, "Not Found", "Not found.").ConfigureAwait(false);
        }
    }

    private bool TokenMatches(string candidate)
    {
        var bytes = Encoding.ASCII.GetBytes(candidate ?? "");
        return bytes.Length == _tokenBytes.Length && CryptographicOperations.FixedTimeEquals(bytes, _tokenBytes);
    }

    private void MarkConnected()
    {
        bool first;
        lock (_gate)
        {
            first = !_connected;
            _connected = true;
        }
        if (first)
        {
            _emit(new Dictionary<string, object> { { "kind", "status" }, { "message", "Connected" } });
        }
    }

    private async Task WritePageAsync(Stream stream)
    {
        var html = _config.Receive ? ReceivePage() : SendPage();
        await WriteAsync(stream, 200, "OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html), null)
            .ConfigureAwait(false);
    }

    private string ReceivePage()
    {
        // No dynamic values are placed in this page, so there is nothing to escape.
        const string pinField = "<label>PIN shown on your PC<input id=\"pin\" inputmode=\"numeric\" maxlength=\"4\" autocomplete=\"off\"></label>";
        return "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">"
            + "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Ayn Drop</title>"
            + "<style>body{font-family:system-ui,sans-serif;margin:0;padding:24px;background:#111;color:#eee}"
            + "label{display:block;margin:16px 0}input,button{font-size:18px;padding:10px;margin-top:8px}"
            + "button{background:#3b82f6;color:#fff;border:0;border-radius:8px;width:100%}li{margin:8px 0}</style>"
            + "</head><body><h1>Send to Ayn</h1><p>Choose files. They are saved on the PC you scanned.</p>"
            + (_config.UsePin ? pinField : "")
            + "<input id=\"files\" type=\"file\" multiple><button id=\"go\">Send</button><ul id=\"log\"></ul>"
            + "<script>(function(){var base=location.pathname.replace(/\\/?$/,'/');"
            + "var log=document.getElementById('log');"
            + "document.getElementById('go').onclick=async function(){"
            + "var files=document.getElementById('files').files;var pinEl=document.getElementById('pin');"
            + "var pin=pinEl?pinEl.value.replace(/\\D/g,''):'';"
            + "if(pinEl&&pin.length!==4){var no=document.createElement('li');no.textContent='Enter the 4-digit PIN shown on your PC first.';log.appendChild(no);return;}"
            + "for(var i=0;i<files.length;i++){var f=files[i];var li=document.createElement('li');"
            + "li.textContent=f.name+' ... sending';log.appendChild(li);"
            + "try{var r=await fetch(base+'upload',{method:'POST',headers:{'X-Name':encodeURIComponent(f.name),'X-Pin':pin},body:f});"
            + "li.textContent=f.name+(r.ok?' sent':' failed ('+r.status+') '+(await r.text()));}"
            + "catch(e){li.textContent=f.name+' failed: '+e;}}};})();</script></body></html>";
    }

    private string SendPage()
    {
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Ayn Drop</title>");
        sb.Append("<style>body{font-family:system-ui,sans-serif;margin:0;padding:24px;background:#111;color:#eee}");
        sb.Append("a{color:#7db7ff;font-size:18px}li{margin:12px 0}pre{white-space:pre-wrap;word-break:break-word;background:#1d1d1d;padding:12px;border-radius:8px}</style>");
        sb.Append("</head><body><h1>From Ayn</h1>");
        var files = _config.Files ?? Array.Empty<string>();
        if (files.Length > 0)
        {
            sb.Append("<ul>");
            for (int i = 0; i < files.Length; i++)
            {
                var info = new FileInfo(files[i]);
                sb.Append("<li><a href=\"file/").Append(i).Append("\" download>")
                  .Append(WebUtility.HtmlEncode(info.Name)).Append("</a> (")
                  .Append(FormatSize(info.Length)).Append(")</li>");
            }
            sb.Append("</ul>");
        }
        if (!string.IsNullOrEmpty(_config.Text))
        {
            sb.Append("<h2>Message</h2><pre>").Append(WebUtility.HtmlEncode(_config.Text)).Append("</pre>");
            MarkServed(files.Length);
        }
        sb.Append("</body></html>");
        return sb.ToString();
    }

    private async Task ServeFileAsync(Stream stream, string indexText)
    {
        var files = _config.Files ?? Array.Empty<string>();
        if (_config.Receive || !int.TryParse(indexText, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
            || index < 0 || index >= files.Length || !File.Exists(files[index]))
        {
            await WriteTextAsync(stream, 404, "Not Found", "Not found.").ConfigureAwait(false);
            return;
        }
        var info = new FileInfo(files[index]);
        using (var file = new FileStream(info.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, CopyBufferBytes, FileOptions.Asynchronous))
        {
            var disposition = "attachment; filename*=UTF-8''" + Uri.EscapeDataString(info.Name);
            await WriteHeadAsync(stream, 200, "OK", "application/octet-stream", file.Length,
                new[] { "Content-Disposition: " + disposition }).ConfigureAwait(false);
            await file.CopyToAsync(stream, CopyBufferBytes).ConfigureAwait(false);
        }
        MarkServed(index);
    }

    private async Task ReceiveUploadAsync(RequestHead head, Stream stream)
    {
        if (!_config.Receive)
        {
            await WriteTextAsync(stream, 405, "Method Not Allowed", "Not accepting files.").ConfigureAwait(false);
            return;
        }
        if (_config.UsePin)
        {
            head.Headers.TryGetValue("X-Pin", out var givenPin);
            string given = NormalizePin(givenPin);
            bool alreadyLocked;
            lock (_gate)
            {
                alreadyLocked = _wrongPins >= MaxPinAttempts;
            }
            // After the last allowed try no PIN is compared at all, so requests racing the shutdown cannot keep guessing.
            if (alreadyLocked)
            {
                await WriteTextAsync(stream, 403, "Forbidden", "Too many wrong PINs. Start Drop again on your PC.").ConfigureAwait(false);
                return;
            }
            if (!FixedEquals(given, _pin))
            {
                int wrong;
                bool locked;
                lock (_gate)
                {
                    _wrongPins++;
                    wrong = _wrongPins;
                    locked = _wrongPins >= MaxPinAttempts;
                }
                if (locked)
                {
                    // End the session first: the body discard below can take seconds.
                    Finish("error", "Too many wrong PIN attempts. Start Drop again.");
                    await DiscardBodyAsync(stream, head).ConfigureAwait(false);
                    await WriteTextAsync(stream, 403, "Forbidden", "Too many wrong PINs. Start Drop again on your PC.").ConfigureAwait(false);
                    return;
                }
                // Read and discard the body first. Answering before the client has finished sending makes the
                // socket reset, so the phone would never see the reason.
                await DiscardBodyAsync(stream, head).ConfigureAwait(false);
                string reason = given.Length == 0
                    ? "A PIN is required. Enter the 4-digit PIN shown on your PC."
                    : "Wrong PIN. Check the 4-digit PIN shown on your PC.";
                _emit(new Dictionary<string, object>
                {
                    { "kind", "status" },
                    { "message", "Wrong PIN (" + wrong.ToString(CultureInfo.InvariantCulture) + " of " + MaxPinAttempts.ToString(CultureInfo.InvariantCulture) + " used)" },
                });
                await WriteTextAsync(stream, 403, "Forbidden", reason).ConfigureAwait(false);
                return;
            }
        }
        if (head.Headers.ContainsKey("Transfer-Encoding")
            || !head.Headers.TryGetValue("Content-Length", out var lengthText)
            || !long.TryParse(lengthText, NumberStyles.None, CultureInfo.InvariantCulture, out long length))
        {
            await WriteTextAsync(stream, 411, "Length Required", "A Content-Length is required.").ConfigureAwait(false);
            return;
        }
        if (length < 0 || length > MaxFileBytes)
        {
            await WriteTextAsync(stream, 413, "Payload Too Large", "File is too large for Drop.").ConfigureAwait(false);
            return;
        }
        if (!ReserveSpace(length))
        {
            await WriteTextAsync(stream, 507, "Insufficient Storage", "Not enough free space on the PC for this file.").ConfigureAwait(false);
            return;
        }

        head.Headers.TryGetValue("X-Name", out var rawName);
        string name = SafeFileName(Uri.UnescapeDataString(rawName ?? ""));
        int index;
        lock (_gate)
        {
            _uploads++;
            index = _uploads;
        }

        string folder = _config.SaveFolder;
        Directory.CreateDirectory(folder);
        string temp = Path.Combine(folder, ".ayn-" + Guid.NewGuid().ToString("N") + ".part");
        bool saved = false;
        try
        {
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, CopyBufferBytes, FileOptions.Asynchronous))
            {
                await CopyBodyAsync(stream, fs, length, name, index, head.Idle).ConfigureAwait(false);
                head.BodyRead = length;
            }
            string finalPath = MoveToUniquePath(temp, folder, name);
            saved = true;
            MarkFromPhone(finalPath);
            _emit(new Dictionary<string, object> { { "kind", "received" }, { "path", finalPath } });
            await WriteTextAsync(stream, 200, "OK", "Saved.").ConfigureAwait(false);
        }
        finally
        {
            if (!saved)
            {
                TryDelete(temp);
                lock (_gate)
                {
                    _receivedBytes -= length;
                }
            }
        }
    }

    /// <summary>Counts an upload against the session limit and checks the drive keeps a free-space reserve.</summary>
    private bool ReserveSpace(long length)
    {
        long free;
        try
        {
            free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(_config.SaveFolder))).AvailableFreeSpace;
        }
        catch (Exception)
        {
            free = long.MaxValue;
        }
        lock (_gate)
        {
            if (_receivedBytes + length > MaxSessionBytes) return false;
            if (free - length < MinFreeBytesAfterUpload) return false;
            _receivedBytes += length;
            return true;
        }
    }

    /// <summary>
    /// Marks a received file as coming from another device (Mark-of-the-Web, internet zone), so SmartScreen and
    /// Office Protected View check it before it runs. Drives without alternate data streams (FAT, exFAT) are skipped.
    /// </summary>
    internal static void MarkFromPhone(string path)
    {
        try
        {
            File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        }
        catch (Exception)
        {
        }
    }

    private async Task CopyBodyAsync(Stream source, Stream target, long length, string name, int index, CancellationTokenSource idle)
    {
        var buffer = new byte[CopyBufferBytes];
        var clock = Stopwatch.StartNew();
        long remaining = length;
        long done = 0;
        long lastEmitMs = -1000;
        int lastPercent = -1;
        while (remaining > 0)
        {
            idle?.CancelAfter(IdleTimeout);
            int read = await source.ReadAsync(buffer, 0, (int)Math.Min(buffer.Length, remaining), idle?.Token ?? CancellationToken.None).ConfigureAwait(false);
            if (read == 0) throw new EndOfStreamException("The phone stopped sending early.");
            await target.WriteAsync(buffer, 0, read).ConfigureAwait(false);
            remaining -= read;
            done += read;

            int percent = length == 0 ? 100 : (int)(done * 100 / length);
            long now = clock.ElapsedMilliseconds;
            if (remaining == 0 || (percent != lastPercent && now - lastEmitMs >= 200))
            {
                long seconds = Math.Max(now, 1);
                long rate = done * 1000 / seconds;
                long eta = rate > 0 ? (length - done) * 1000 / rate : 0;
                _emit(new Dictionary<string, object>
                {
                    { "kind", "progress" },
                    { "percent", percent },
                    { "bytes", done },
                    { "total", length },
                    { "rate", rate },
                    { "eta", eta },
                    { "name", name },
                    { "file", index },
                    { "files", index },
                });
                lastEmitMs = now;
                lastPercent = percent;
            }
        }
    }

    private void MarkServed(int item)
    {
        bool allServed;
        lock (_gate)
        {
            if (_finished) return;
            _served.Add(item);
            allServed = _served.Count >= ItemCount;
        }
        if (allServed)
        {
            // Give the phone a moment to finish reading the last response before the host exits.
            _ = Task.Run(async () =>
            {
                await Task.Delay(SentGrace).ConfigureAwait(false);
                Finish("sent", null);
            });
        }
    }

    private int ItemCount => (_config.Files?.Length ?? 0) + (string.IsNullOrEmpty(_config.Text) ? 0 : 1);

    private void Finish(string kind, string message)
    {
        lock (_gate)
        {
            if (_finished) return;
            _finished = true;
        }
        var ev = new Dictionary<string, object> { { "kind", kind } };
        if (message != null) ev["message"] = message;
        try
        {
            _emit(ev);
        }
        catch (Exception)
        {
        }
        Stop();
    }

    /// <summary>Turns a phone-supplied name into a safe file name inside the save folder.</summary>
    public static string SafeFileName(string raw)
    {
        string name = Path.GetFileName((raw ?? "").Replace('\\', '/'));
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
        {
            // Format characters (right-to-left override, zero-width) can make "x\u202Efdp.exe" display as "xexe.pdf".
            bool hidden = char.GetUnicodeCategory(c) == UnicodeCategory.Format;
            sb.Append(c < ' ' || hidden || Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        }
        name = sb.ToString().Trim().TrimEnd('.');
        if (name.Length == 0) name = "file";
        if (name.Length > 150)
        {
            var ext = Path.GetExtension(name);
            if (ext.Length > 20) ext = "";
            name = name.Substring(0, 150 - ext.Length) + ext;
        }
        if (ReservedNames.Contains(Path.GetFileNameWithoutExtension(name).TrimEnd(' ', '.')))
        {
            name = "_" + name;
        }
        return name;
    }

    /// <summary>Moves a finished temp file to the first free name ("a.txt", "a (2).txt", ...). Never overwrites.</summary>
    internal static string MoveToUniquePath(string source, string folder, string name)
    {
        string stem = Path.GetFileNameWithoutExtension(name);
        string ext = Path.GetExtension(name);
        for (int i = 0; i < 1000; i++)
        {
            string candidate = Path.Combine(folder, i == 0 ? name : stem + " (" + (i + 1).ToString(CultureInfo.InvariantCulture) + ")" + ext);
            try
            {
                File.Move(source, candidate); // throws IOException when the target exists
                return candidate;
            }
            catch (IOException) when (File.Exists(candidate))
            {
            }
        }
        throw new IOException("Too many files with this name.");
    }

    /// <summary>
    /// Reads and discards the rest of a small request body. Closing a socket with unread data resets the
    /// connection, and the phone would then see a network error instead of the answer we just sent.
    /// </summary>
    private static async Task DrainAsync(Stream stream, RequestHead head)
    {
        if (!head.Headers.TryGetValue("Content-Length", out var text)
            || !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long declared))
        {
            return;
        }
        long remaining = Math.Min(declared - head.BodyRead, 65536);
        var buffer = new byte[8192];
        while (remaining > 0)
        {
            head.Idle?.CancelAfter(IdleTimeout);
            int read = await stream.ReadAsync(buffer, 0, (int)Math.Min(buffer.Length, remaining), head.Idle?.Token ?? CancellationToken.None).ConfigureAwait(false);
            if (read == 0) break;
            remaining -= read;
        }
    }

    private static async Task<RequestHead> ReadHeadAsync(Stream stream, CancellationToken ct)
    {
        var bytes = new List<byte>(512);
        var one = new byte[1];
        while (true)
        {
            int read = await stream.ReadAsync(one, 0, 1, ct).ConfigureAwait(false);
            if (read == 0) return null;
            bytes.Add(one[0]);
            if (bytes.Count > MaxHeaderBytes) return null;
            int c = bytes.Count;
            if (c >= 4 && bytes[c - 4] == '\r' && bytes[c - 3] == '\n' && bytes[c - 2] == '\r' && bytes[c - 1] == '\n')
            {
                break;
            }
        }
        var text = Encoding.ASCII.GetString(bytes.ToArray());
        var lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
        var requestLine = lines[0].Split(' ');
        if (requestLine.Length != 3 || !requestLine[2].StartsWith("HTTP/1.", StringComparison.Ordinal)) return null;
        var head = new RequestHead { Method = requestLine[0], Target = requestLine[1] };
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            int colon = lines[i].IndexOf(':');
            if (colon <= 0) return null;
            head.Headers[lines[i].Substring(0, colon).Trim()] = lines[i].Substring(colon + 1).Trim();
        }
        return head;
    }

    /// <summary>Reads and drops the request body (bounded by Content-Length, the upload limit and a short timeout).</summary>
    private static async Task DiscardBodyAsync(Stream stream, RequestHead head)
    {
        if (!head.Headers.TryGetValue("Content-Length", out var lengthText)
            || !long.TryParse(lengthText, NumberStyles.None, CultureInfo.InvariantCulture, out long length))
        {
            return;
        }
        long remaining = Math.Min(Math.Max(0L, length), MaxFileBytes);
        var buffer = new byte[16 * 1024];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            while (remaining > 0)
            {
                int read = await stream.ReadAsync(buffer, 0, (int)Math.Min(buffer.Length, remaining), timeout.Token).ConfigureAwait(false);
                if (read <= 0) break;
                remaining -= read;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
    }

    private static Task WriteTextAsync(Stream stream, int code, string reason, string text)
    {
        return WriteAsync(stream, code, reason, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(text), null);
    }

    private static async Task WriteAsync(Stream stream, int code, string reason, string contentType, byte[] body, string[] extra)
    {
        await WriteHeadAsync(stream, code, reason, contentType, body.Length, extra).ConfigureAwait(false);
        await stream.WriteAsync(body, 0, body.Length).ConfigureAwait(false);
    }

    private static async Task WriteHeadAsync(Stream stream, int code, string reason, string contentType, long length, string[] extra)
    {
        var sb = new StringBuilder();
        sb.Append("HTTP/1.1 ").Append(code).Append(' ').Append(reason).Append("\r\n");
        sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
        sb.Append("Content-Length: ").Append(length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        sb.Append("Cache-Control: no-store\r\n");
        sb.Append("X-Content-Type-Options: nosniff\r\n");
        sb.Append("Referrer-Policy: no-referrer\r\n");
        sb.Append("Content-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; form-action 'none'\r\n");
        foreach (var line in extra ?? Array.Empty<string>())
        {
            sb.Append(line).Append("\r\n");
        }
        sb.Append("Connection: close\r\n\r\n");
        var head = Encoding.ASCII.GetBytes(sb.ToString());
        await stream.WriteAsync(head, 0, head.Length).ConfigureAwait(false);
    }

    /// <summary>
    /// Keeps only the digits of a typed PIN, so "1 2 3 4", " 1234 " and "1234" are the same code. Letters and
    /// symbols are dropped, so a PIN typed with them is judged on its digits alone.
    /// </summary>
    internal static string NormalizePin(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            if (c >= '0' && c <= '9') sb.Append(c);
        }
        return sb.ToString();
    }

    private static bool FixedEquals(string a, string b)
    {
        var x = Encoding.UTF8.GetBytes(a);
        var y = Encoding.UTF8.GetBytes(b);
        return x.Length == y.Length && CryptographicOperations.FixedTimeEquals(x, y);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " KB";
        return (bytes / 1024.0 / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception)
        {
        }
    }

    private sealed class RequestHead
    {
        public string Method { get; set; } = "";
        public string Target { get; set; } = "";
        public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Bytes of the request body already read; the rest is drained before the connection closes.</summary>
        public long BodyRead { get; set; }
        public IPAddress Remote { get; set; }
        /// <summary>Deadline for the next read; restarted before each read of the body.</summary>
        public CancellationTokenSource Idle { get; set; }
    }

    /// <summary>
    /// Host-mode entry point. Reads the config line from <paramref name="input"/> and writes events to
    /// <paramref name="output"/>. Returns when the session ends or the app closes the pipe.
    /// </summary>
    public static int RunProcess(Stream input, Stream output)
    {
        var utf8 = new UTF8Encoding(false);
        using var reader = new StreamReader(input, utf8);
        using var writer = new StreamWriter(output, utf8) { AutoFlush = true, NewLine = "\n" };
        var serializer = new JavaScriptSerializer { MaxJsonLength = 4194304 };
        var gate = new object();
        Action<IDictionary<string, object>> emit = ev =>
        {
            lock (gate)
            {
                writer.WriteLine(serializer.Serialize(ev));
            }
        };

        DropHostConfig config;
        try
        {
            config = serializer.Deserialize<DropHostConfig>(reader.ReadLine() ?? "");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("drop-host settings: " + ex.GetType().Name + ": " + ex.Message.Replace('\n', ' '));
            emit(new Dictionary<string, object> { { "kind", "error" }, { "message", "Ayn Drop could not read its settings." } });
            return 2;
        }

        DropHostSession session;
        try
        {
            session = new DropHostSession(config, emit);
            session.Start();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("drop-host start: " + ex.GetType().Name + ": " + ex.Message.Replace('\n', ' '));
            emit(new Dictionary<string, object>
            {
                { "kind", "error" },
                { "message", "Could not start Ayn Drop. Check your private network and try again." },
            });
            return 1;
        }

        using (session)
        {
            // The app keeps stdin open while it wants the session. When it closes the pipe, stop quietly.
            _ = Task.Run(() =>
            {
                try
                {
                    reader.ReadToEnd();
                }
                catch (Exception)
                {
                }
                session.Stop();
            });
            session.WaitForEnd();
        }
        return 0;
    }
}
