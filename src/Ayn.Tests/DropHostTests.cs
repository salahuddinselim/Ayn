using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using WindowsBuddy.Tools.Drop.Host;
using Xunit;

namespace Ayn.Tests;

/// <summary>
/// Tests for the phone transfer host (Drop). They run a real session on the loopback address and talk to it
/// over TCP, the same way a phone browser would.
/// </summary>
public class DropHostTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ayn-drop-tests-" + Guid.NewGuid().ToString("N"));
    private readonly List<DropHostSession> _sessions = new List<DropHostSession>();
    private readonly List<string> _files = new List<string>();

    public void Dispose()
    {
        foreach (var s in _sessions) s.Dispose();
        try
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
        foreach (var f in _files)
        {
            try { File.Delete(f); } catch (IOException) { }
        }
    }

    [Theory]
    [InlineData("holiday photo.jpg", "holiday photo.jpg")]
    [InlineData("..\\..\\evil.exe", "evil.exe")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("", "file")]
    [InlineData("..", "file")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("bad:name?.txt", "bad_name_.txt")]
    public void SafeFileName_KeepsOnlyAPlainName(string raw, string expected)
    {
        Assert.Equal(expected, DropHostSession.SafeFileName(raw));
    }

    [Fact]
    public void Validate_RefusesPublicAddresses()
    {
        var config = Receive("8.8.8.8");
        Assert.Throws<ArgumentException>(() => DropHostSession.Validate(config));
    }

    [Fact]
    public void Validate_AcceptsPrivateAndLoopbackAddresses()
    {
        foreach (var address in new[] { "127.0.0.1", "192.168.1.20", "10.0.0.5", "172.20.1.1", "169.254.3.4" })
        {
            DropHostSession.Validate(Receive(address));
        }
    }

    [Fact]
    public void Receive_PhoneUploadIsSavedAndReported()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var session = Start(Receive(), events);
        var basePath = PathOf(session);

        var (status, _, page) = Http(session.Port, "GET", basePath);
        Assert.Equal(200, status);
        Assert.Contains("Send to Ayn", Encoding.UTF8.GetString(page));

        var content = Encoding.UTF8.GetBytes("hello from the phone");
        var (uploadStatus, _, _) = Http(session.Port, "POST", basePath + "upload", content,
            new Dictionary<string, string> { { "X-Name", Uri.EscapeDataString("notes.txt") } });

        Assert.Equal(200, uploadStatus);
        var received = WaitFor(events, "received");
        var path = (string)received["path"];
        Assert.Equal(Path.Combine(_folder, "notes.txt"), path);
        Assert.Equal(content, File.ReadAllBytes(path));
        Assert.Contains(events, e => (string)e["kind"] == "ready");
        Assert.Contains(events, e => (string)e["kind"] == "status" && (string)e["message"] == "Connected");
    }

    [Fact]
    public void Receive_SavedFileIsMarkedAsFromAnotherDevice()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var session = Start(Receive(), events);
        var (status, _, _) = Http(session.Port, "POST", PathOf(session) + "upload", Encoding.UTF8.GetBytes("x"),
            new Dictionary<string, string> { { "X-Name", "setup.exe" } });

        Assert.Equal(200, status);
        var path = (string)WaitFor(events, "received")["path"];
        Assert.Contains("ZoneId=3", File.ReadAllText(path + ":Zone.Identifier"));
        Assert.True(WindowsBuddy.Services.UntrustedFiles.HasInternetZone(path));
    }

    [Theory]
    [InlineData("invoice\u202Efdp.exe", "invoice_fdp.exe")]
    [InlineData("a\u200Bb.txt", "a_b.txt")]
    [InlineData("CON .txt", "_CON .txt")]
    public void SafeFileName_RemovesHiddenFormattingCharacters(string raw, string expected) =>
        Assert.Equal(expected, DropHostSession.SafeFileName(raw));

    [Theory]
    [InlineData(@"C:\x\setup.exe", true)]
    [InlineData(@"C:\x\run.ps1.", true)]
    [InlineData(@"C:\x\link.lnk", true)]
    [InlineData(@"C:\x\photo.jpg", false)]
    [InlineData(@"C:\x\notes.txt", false)]
    public void UntrustedFiles_KnowsWhichTypesRunCode(string path, bool runnable) =>
        Assert.Equal(runnable, WindowsBuddy.Services.UntrustedFiles.IsRunnable(path));

    [Fact]
    public void StalledConnection_IsClosedWithoutAHeader()
    {
        var session = Start(Receive(), new ConcurrentQueue<IDictionary<string, object>>());
        using var client = new TcpClient();
        client.Connect("127.0.0.1", session.Port);
        var stream = client.GetStream();
        stream.ReadTimeout = 20000;
        // Send nothing. The host must give up on its own instead of holding a connection slot forever.
        var buffer = new byte[1024];
        int total = 0, read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0) total += read;
        Assert.True(total >= 0);
    }

    [Fact]
    public void SameNameTwice_KeepsBothFiles()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var session = Start(Receive(), events);
        var basePath = PathOf(session);
        var headers = new Dictionary<string, string> { { "X-Name", "a.txt" } };

        Http(session.Port, "POST", basePath + "upload", Encoding.UTF8.GetBytes("first"), headers);
        Http(session.Port, "POST", basePath + "upload", Encoding.UTF8.GetBytes("second"), headers);

        WaitUntil(() => events.Count(e => (string)e["kind"] == "received") == 2);
        Assert.Equal("first", File.ReadAllText(Path.Combine(_folder, "a.txt")));
        Assert.Equal("second", File.ReadAllText(Path.Combine(_folder, "a (2).txt")));
    }

    [Fact]
    public void WrongToken_IsNotFound_AndUploadsAreRefused()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var session = Start(Receive(), events);

        var (status, _, _) = Http(session.Port, "POST", "/not-the-token/upload", Encoding.UTF8.GetBytes("x"),
            new Dictionary<string, string> { { "X-Name", "x.txt" } });

        Assert.Equal(404, status);
        Assert.False(Directory.Exists(_folder) && Directory.GetFiles(_folder).Length > 0);
    }

    [Fact]
    public void Upload_WithoutContentLength_IsRefused()
    {
        var session = Start(Receive(), new ConcurrentQueue<IDictionary<string, object>>());
        var raw = "POST " + PathOf(session) + "upload HTTP/1.1\r\nHost: " + session.ExpectedHost + "\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n";

        var (status, _, _) = RawHttp(session.Port, raw);

        Assert.Equal(411, status);
    }

    [Fact]
    public void Upload_LargerThanTheLimit_IsRefusedBeforeAnyBodyIsRead()
    {
        var session = Start(Receive(), new ConcurrentQueue<IDictionary<string, object>>());
        var raw = "POST " + PathOf(session) + "upload HTTP/1.1\r\nHost: " + session.ExpectedHost + "\r\nContent-Length: "
            + (DropHostSession.MaxFileBytes + 1) + "\r\nConnection: close\r\n\r\n";

        var (status, _, _) = RawHttp(session.Port, raw);

        Assert.Equal(413, status);
    }

    [Fact]
    public void PartialUpload_IsDiscarded_AndNotReported()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var session = Start(Receive(), events);
        // Promise 1000 bytes, send 10, then close the connection.
        var raw = "POST " + PathOf(session) + "upload HTTP/1.1\r\nHost: " + session.ExpectedHost + "\r\nContent-Length: 1000\r\nX-Name: half.bin\r\nConnection: close\r\n\r\n0123456789";

        // The host drops a truncated upload without a reply, so only the side effects are checked.
        SendRawIgnoringReply(session.Port, raw);
        Thread.Sleep(300);

        Assert.DoesNotContain(events, e => (string)e["kind"] == "received");
        Assert.False(Directory.Exists(_folder) && Directory.GetFiles(_folder).Length > 0, "A partial file was left behind.");
    }

    [Fact]
    public void Pin_WrongPinIsRefused_AndFiveTriesEndTheSession()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var config = Receive();
        config.UsePin = true;
        var session = Start(config, events);
        var basePath = PathOf(session);
        var wrong = session.Pin == "0000" ? "1111" : "0000";
        var headers = new Dictionary<string, string> { { "X-Name", "p.txt" }, { "X-Pin", wrong } };

        for (int i = 0; i < DropHostSession.MaxPinAttempts - 1; i++)
        {
            var (status, _, _) = Http(session.Port, "POST", basePath + "upload", Encoding.UTF8.GetBytes("x"), headers);
            Assert.Equal(403, status);
        }
        Assert.False(session.Finished);

        Http(session.Port, "POST", basePath + "upload", Encoding.UTF8.GetBytes("x"), headers);

        var error = WaitFor(events, "error");
        Assert.Contains("Too many wrong PIN", (string)error["message"]);
        Assert.False(File.Exists(Path.Combine(_folder, "p.txt")));
    }

    [Fact]
    public void Pin_SpacedDigitsAreNormalised_AndAccepted()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var config = Receive();
        config.UsePin = true;
        var session = Start(config, events);

        // The PC shows the PIN with spaces between digits; a phone keyboard or paste can carry them too.
        var spaced = string.Join(" ", session.Pin.ToCharArray());
        var (status, _, body) = Http(session.Port, "POST", PathOf(session) + "upload", Encoding.UTF8.GetBytes("ok"),
            new Dictionary<string, string> { { "X-Name", "spaced.txt" }, { "X-Pin", " " + spaced + " " } });

        Assert.Equal(200, status);
        WaitFor(events, "received");
    }

    [Fact]
    public void Pin_MissingPinIsRefusedWithAClearReason()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var config = Receive();
        config.UsePin = true;
        var session = Start(config, events);

        var (status, _, body) = Http(session.Port, "POST", PathOf(session) + "upload", Encoding.UTF8.GetBytes("x"),
            new Dictionary<string, string> { { "X-Name", "nopin.txt" } });

        Assert.Equal(403, status);
        Assert.Contains("PIN is required", Encoding.UTF8.GetString(body));
        Assert.False(File.Exists(Path.Combine(_folder, "nopin.txt")));
    }

    [Fact]
    public void Pin_WrongPinTellsThePcHowManyTriesAreLeft()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var config = Receive();
        config.UsePin = true;
        var session = Start(config, events);
        var wrong = session.Pin == "0000" ? "1111" : "0000";

        var (status, _, body) = Http(session.Port, "POST", PathOf(session) + "upload", Encoding.UTF8.GetBytes("x"),
            new Dictionary<string, string> { { "X-Name", "w.txt" }, { "X-Pin", wrong } });

        Assert.Equal(403, status);
        Assert.Contains("Wrong PIN", Encoding.UTF8.GetString(body));
        WaitUntil(() => events.Any(e => (string)e["kind"] == "status" && ((string)e["message"]).Contains("1 of 5")));
        Assert.False(session.Finished);
    }

    [Fact]
    public void Pin_CorrectPinIsAccepted()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var config = Receive();
        config.UsePin = true;
        var session = Start(config, events);

        var (status, _, _) = Http(session.Port, "POST", PathOf(session) + "upload", Encoding.UTF8.GetBytes("ok"),
            new Dictionary<string, string> { { "X-Name", "ok.txt" }, { "X-Pin", session.Pin } });

        Assert.Equal(200, status);
        WaitFor(events, "received");
    }

    [Fact]
    public void SendToPhone_ServesTheFile_AndReportsSent()
    {
        var file = Path.Combine(Path.GetTempPath(), "ayn-drop-send-" + Guid.NewGuid().ToString("N") + ".txt");
        _files.Add(file);
        File.WriteAllText(file, "from the PC");
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var session = Start(new DropHostConfig
        {
            Address = "127.0.0.1",
            Files = new[] { file },
            Receive = false,
            SaveFolder = _folder,
        }, events);
        var basePath = PathOf(session);

        var (pageStatus, _, page) = Http(session.Port, "GET", basePath);
        Assert.Equal(200, pageStatus);
        Assert.Contains(Path.GetFileName(file), Encoding.UTF8.GetString(page));

        var (fileStatus, _, body) = Http(session.Port, "GET", basePath + "file/0");
        Assert.Equal(200, fileStatus);
        Assert.Equal("from the PC", Encoding.UTF8.GetString(body));

        WaitFor(events, "sent");
    }

    [Fact]
    public void SendToPhone_UnknownFileIsNotFound()
    {
        var file = Path.Combine(Path.GetTempPath(), "ayn-drop-send-" + Guid.NewGuid().ToString("N") + ".txt");
        _files.Add(file);
        File.WriteAllText(file, "x");
        var session = Start(new DropHostConfig { Address = "127.0.0.1", Files = new[] { file }, SaveFolder = _folder },
            new ConcurrentQueue<IDictionary<string, object>>());

        var (status, _, _) = Http(session.Port, "GET", PathOf(session) + "file/5");

        Assert.Equal(404, status);
    }

    [Fact]
    public void Session_ExpiresAfterItsLifetime()
    {
        var events = new ConcurrentQueue<IDictionary<string, object>>();
        var session = Start(Receive(), events, TimeSpan.FromMilliseconds(300));

        WaitFor(events, "expired");
        Assert.True(session.Finished);
    }

    private DropHostConfig Receive(string address = "127.0.0.1") => new DropHostConfig
    {
        Address = address,
        Receive = true,
        SaveFolder = _folder,
    };

    private DropHostSession Start(DropHostConfig config, ConcurrentQueue<IDictionary<string, object>> events,
        TimeSpan? lifetime = null)
    {
        var session = new DropHostSession(config, ev => events.Enqueue(ev), lifetime ?? TimeSpan.FromMinutes(5));
        _sessions.Add(session);
        session.Start();
        WaitUntil(() => session.Port > 0);
        return session;
    }

    private static string PathOf(DropHostSession session)
    {
        return new Uri(session.Url).AbsolutePath;
    }

    private static IDictionary<string, object> WaitFor(ConcurrentQueue<IDictionary<string, object>> events, string kind)
    {
        IDictionary<string, object> found = null;
        WaitUntil(() =>
        {
            found = events.FirstOrDefault(e => (string)e["kind"] == kind);
            return found != null;
        });
        return found;
    }

    private static void WaitUntil(Func<bool> condition, int timeoutMs = 8000)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("Condition not met in time.");
            Thread.Sleep(20);
        }
    }

    private static (int status, string headers, byte[] body) Http(int port, string method, string path,
        byte[] body = null, Dictionary<string, string> headers = null)
    {
        var sb = new StringBuilder();
        sb.Append(method).Append(' ').Append(path).Append(" HTTP/1.1\r\nHost: 127.0.0.1:").Append(port).Append("\r\nConnection: close\r\n");
        if (body != null) sb.Append("Content-Length: ").Append(body.Length).Append("\r\n");
        foreach (var h in headers ?? new Dictionary<string, string>())
        {
            sb.Append(h.Key).Append(": ").Append(h.Value).Append("\r\n");
        }
        sb.Append("\r\n");
        using var client = new TcpClient("127.0.0.1", port);
        var stream = client.GetStream();
        stream.ReadTimeout = 10000;
        var head = Encoding.ASCII.GetBytes(sb.ToString());
        stream.Write(head, 0, head.Length);
        if (body != null) stream.Write(body, 0, body.Length);
        client.Client.Shutdown(SocketShutdown.Send);
        return ReadResponse(stream);
    }

    private static (int status, string headers, byte[] body) RawHttp(int port, string raw)
    {
        using var client = new TcpClient("127.0.0.1", port);
        var stream = client.GetStream();
        stream.ReadTimeout = 10000;
        var bytes = Encoding.ASCII.GetBytes(raw);
        stream.Write(bytes, 0, bytes.Length);
        client.Client.Shutdown(SocketShutdown.Send); // tell the host the request is complete
        return ReadResponse(stream);
    }

    private static void SendRawIgnoringReply(int port, string raw)
    {
        using var client = new TcpClient("127.0.0.1", port);
        var stream = client.GetStream();
        stream.ReadTimeout = 10000;
        var bytes = Encoding.ASCII.GetBytes(raw);
        stream.Write(bytes, 0, bytes.Length);
        client.Client.Shutdown(SocketShutdown.Send);
        var sink = new MemoryStream();
        try
        {
            stream.CopyTo(sink);
        }
        catch (IOException)
        {
        }
    }

    private static (int status, string headers, byte[] body) ReadResponse(Stream stream)
    {
        var all = new MemoryStream();
        stream.CopyTo(all);
        var data = all.ToArray();
        int split = -1;
        for (int i = 0; i + 3 < data.Length; i++)
        {
            if (data[i] == '\r' && data[i + 1] == '\n' && data[i + 2] == '\r' && data[i + 3] == '\n')
            {
                split = i;
                break;
            }
        }
        Assert.True(split > 0, "No HTTP response.");
        var headerText = Encoding.ASCII.GetString(data, 0, split);
        int status = int.Parse(headerText.Split(' ')[1]);
        return (status, headerText, data.Skip(split + 4).ToArray());
    }
}

/// <summary>The Drop server answers only the host the QR link names, so a rebinding page or a proxy gets nothing.</summary>
public class DropHostHeaderTests
{
    [Theory]
    [InlineData("192.168.1.5:50123", "192.168.1.5:50123", true)]
    [InlineData("192.168.1.5:50123", "192.168.1.5:50124", false)]
    [InlineData("attacker.example:50123", "192.168.1.5:50123", false)]
    [InlineData("", "192.168.1.5:50123", false)]
    [InlineData(null, "192.168.1.5:50123", false)]
    [InlineData("192.168.1.5:50123", "", false)]
    public void HostHeader_MustNameTheExpectedHost(string header, string expected, bool allowed)
    {
        Assert.Equal(allowed, DropHostSession.HostHeaderMatches(header, expected));
    }
}
