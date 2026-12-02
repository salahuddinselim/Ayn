using System.Net;
using System.Net.Http;
using System.Text;
using Ayn.Agent;
using Ayn.Agent.Inference;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>The llama.cpp client, tested against a fake server so every failure path is exercised without a model.</summary>
public class InferenceProviderTests
{
    private static readonly IReadOnlyList<AynMessage> Messages = new[]
    {
        new AynMessage("system", "Be brief."),
        new AynMessage("user", "hello"),
    };

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_respond(request));
        }
    }

    private static HttpResponseMessage Sse(params string[] events)
    {
        var body = string.Concat(events.Select(e => "data: " + e + "\n\n"));
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "text/event-stream"),
        };
    }

    private static LlamaCppInferenceProvider Provider(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new Uri("http://127.0.0.1:9999/"), "test-model", new FakeHandler(respond));

    private static async Task<List<string>> CollectAsync(IAsyncEnumerable<string> stream)
    {
        var pieces = new List<string>();
        await foreach (var piece in stream) pieces.Add(piece);
        return pieces;
    }

    [Fact]
    public async Task Stream_YieldsEachContentDelta_InOrder_UntilDone()
    {
        var provider = Provider(_ => Sse(
            "{\"choices\":[{\"delta\":{\"content\":\"Hel\"}}]}",
            "{\"choices\":[{\"delta\":{\"content\":\"lo\"}}]}",
            "[DONE]"));

        var pieces = await CollectAsync(provider.StreamChatAsync(Messages, new InferenceOptions(), CancellationToken.None));

        Assert.Equal(new[] { "Hel", "lo" }, pieces);
    }

    [Fact]
    public async Task Stream_SkipsChunksWithoutText()
    {
        var provider = Provider(_ => Sse(
            "{\"choices\":[{\"delta\":{}}]}",
            "{\"choices\":[{\"delta\":{\"content\":\"ok\"}}]}",
            "[DONE]"));

        var pieces = await CollectAsync(provider.StreamChatAsync(Messages, new InferenceOptions(), CancellationToken.None));

        Assert.Equal(new[] { "ok" }, pieces);
    }

    [Fact]
    public async Task Stream_SendsTheMessagesAsOpenAiChatBody_WithStreamOn()
    {
        string? sent = null;
        var provider = Provider(request =>
        {
            sent = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Sse("[DONE]");
        });

        await CollectAsync(provider.StreamChatAsync(Messages, new InferenceOptions(MaxTokens: 64), CancellationToken.None));

        Assert.NotNull(sent);
        Assert.Contains("\"stream\":true", sent);
        Assert.Contains("\"max_tokens\":64", sent);
        Assert.Contains("\"role\":\"user\"", sent);
        Assert.Contains("\"content\":\"hello\"", sent);
    }

    [Fact]
    public async Task HttpError_IsATypedFailure_AndNeverEchoesTheBody()
    {
        var provider = Provider(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("the secret prompt was: hello"),
        });

        var ex = await Assert.ThrowsAsync<InferenceException>(() =>
            CollectAsync(provider.StreamChatAsync(Messages, new InferenceOptions(), CancellationToken.None)));

        Assert.Equal(InferenceErrorKind.InferenceFailed, ex.Kind);
        Assert.Contains("500", ex.Message);
        Assert.DoesNotContain("secret", ex.Message);
    }

    [Fact]
    public async Task ServerError_InTheStream_IsATypedFailure()
    {
        var provider = Provider(_ => Sse("{\"error\":{\"message\":\"out of memory\"}}"));

        var ex = await Assert.ThrowsAsync<InferenceException>(() =>
            CollectAsync(provider.StreamChatAsync(Messages, new InferenceOptions(), CancellationToken.None)));

        Assert.Equal(InferenceErrorKind.InferenceFailed, ex.Kind);
    }

    [Fact]
    public async Task ConnectionRefused_IsApiFailed()
    {
        var provider = Provider(_ => throw new HttpRequestException("connection refused"));

        var ex = await Assert.ThrowsAsync<InferenceException>(() =>
            CollectAsync(provider.StreamChatAsync(Messages, new InferenceOptions(), CancellationToken.None)));

        Assert.Equal(InferenceErrorKind.ApiFailed, ex.Kind);
    }

    [Fact]
    public async Task Cancelling_BeforeTheReply_IsCancelled()
    {
        var provider = Provider(_ => throw new OperationCanceledException());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var ex = await Assert.ThrowsAsync<InferenceException>(() =>
            CollectAsync(provider.StreamChatAsync(Messages, new InferenceOptions(), cts.Token)));

        Assert.Equal(InferenceErrorKind.Cancelled, ex.Kind);
    }

    [Fact]
    public void OnlyLoopbackAddresses_AreAccepted()
    {
        Assert.Throws<ArgumentException>(() => new LlamaCppInferenceProvider(new Uri("http://192.168.1.5:8080/"), "m"));
        Assert.Throws<ArgumentException>(() => new LlamaCppInferenceProvider(new Uri("http://example.com/"), "m"));
    }

    [Fact]
    public void ParseDelta_ReadsContentAndIgnoresOtherFields()
    {
        Assert.Equal("hi", LlamaCppInferenceProvider.ParseDelta("{\"choices\":[{\"delta\":{\"content\":\"hi\"}}]}"));
        Assert.Null(LlamaCppInferenceProvider.ParseDelta("{\"choices\":[{\"delta\":{\"role\":\"assistant\"}}]}"));
        Assert.Null(LlamaCppInferenceProvider.ParseDelta("{\"id\":\"x\"}"));
    }
}
