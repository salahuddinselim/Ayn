using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Ayn.Agent.Inference;

/// <summary>
/// Talks to a running llama-server over loopback HTTP, using its OpenAI-compatible chat endpoint with
/// Server-Sent Events. It only ever connects to the address it is given, which must be 127.0.0.1.
/// </summary>
public sealed class LlamaCppInferenceProvider : IInferenceProvider, IDisposable
{
    private readonly HttpClient _http;
    private readonly string _modelId;

    public LlamaCppInferenceProvider(Uri baseAddress, string modelId, HttpMessageHandler? handler = null, string? apiKey = null)
    {
        if (baseAddress.Host != "127.0.0.1")
        {
            throw new ArgumentException("The inference server must be on 127.0.0.1.", nameof(baseAddress));
        }
        _modelId = modelId;
        _http = handler == null
            ? new HttpClient { BaseAddress = baseAddress, Timeout = Timeout.InfiniteTimeSpan }
            : new HttpClient(handler, disposeHandler: false) { BaseAddress = baseAddress, Timeout = Timeout.InfiniteTimeSpan };
        if (!string.IsNullOrEmpty(apiKey))
        {
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        IReadOnlyList<AynMessage> messages, InferenceOptions options, [EnumeratorCancellation] CancellationToken ct)
    {
        var body = new
        {
            model = _modelId,
            messages = messages.Select(m => new { role = m.Role, content = m.Content }).ToArray(),
            stream = true,
            max_tokens = options.MaxTokens,
            temperature = options.Temperature,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw new InferenceException(InferenceErrorKind.Cancelled, "Generation was cancelled.");
        }
        catch (HttpRequestException ex)
        {
            throw new InferenceException(InferenceErrorKind.ApiFailed, "The inference runtime did not answer.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                // Only the status code is kept. The body can echo the prompt, so it is not logged or shown.
                throw new InferenceException(InferenceErrorKind.InferenceFailed,
                    "The inference runtime returned HTTP " + (int)response.StatusCode + ".");
            }

            using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (true)
            {
                string? line;
                try
                {
                    line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw new InferenceException(InferenceErrorKind.Cancelled, "Generation was cancelled.");
                }
                catch (IOException ex)
                {
                    throw new InferenceException(InferenceErrorKind.ApiFailed, "The reply stream was interrupted.", ex);
                }

                if (line == null) yield break;
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                var payload = line.Substring(5).Trim();
                if (payload == "[DONE]") yield break;

                var piece = ParseDelta(payload);
                if (!string.IsNullOrEmpty(piece)) yield return piece;
            }
        }
    }

    /// <summary>Reads the text of one streamed chunk, and turns a server error into a typed failure.</summary>
    public static string? ParseDelta(string payload)
    {
        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;
        if (root.TryGetProperty("error", out _))
        {
            throw new InferenceException(InferenceErrorKind.InferenceFailed, "The model could not finish the reply.");
        }
        if (root.TryGetProperty("choices", out var choices)
            && choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0
            && choices[0].TryGetProperty("delta", out var delta)
            && delta.TryGetProperty("content", out var content)
            && content.ValueKind == JsonValueKind.String)
        {
            return content.GetString();
        }
        return null;
    }

    public void Dispose() => _http.Dispose();
}
