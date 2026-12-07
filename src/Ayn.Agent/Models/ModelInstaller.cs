using System.Net;
using System.Net.Http.Headers;

namespace Ayn.Agent.Models;

/// <summary>
/// Downloads catalogue models into the models folder. A download needs a <see cref="DownloadConsent"/>, resumes a partial
/// file, checks the whole file's SHA-256 before it is accepted, and moves a file that fails the check to quarantine.
/// </summary>
public sealed class ModelInstaller
{
    private static readonly string[] AllowedDomains = { "huggingface.co", "hf.co", "github.com", "githubusercontent.com" };

    private readonly string _folder;
    private readonly HttpClient _http;

    public ModelInstaller(string modelsFolder, HttpMessageHandler? handler = null)
    {
        _folder = Path.GetFullPath(modelsFolder);
        _http = handler == null
            ? new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = Timeout.InfiniteTimeSpan }
            : new HttpClient(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
    }

    public string FinalPath(ModelSpec spec) => Path.Combine(_folder, spec.FileName);

    public string PartialPath(ModelSpec spec) => FinalPath(spec) + ".part";

    public string QuarantineFolder => Path.Combine(_folder, "quarantine");

    /// <summary>True when the address is https and on a Hugging Face domain. Nothing else is downloaded.</summary>
    public static bool IsAllowedUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        return uri.Scheme == Uri.UriSchemeHttps && IsAllowedHost(uri.Host);
    }

    private static bool IsAllowedHost(string host) =>
        AllowedDomains.Any(d => host.Equals(d, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Downloads the model and returns its final path. Cancelling keeps the partial file, so the next call resumes it.
    /// A file that fails its checksum is moved to quarantine and an <see cref="IntegrityException"/> is thrown.
    /// </summary>
    public async Task<string> DownloadAsync(ModelSpec spec, DownloadConsent? consent, IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        if (consent == null || !string.Equals(consent.ModelId, spec.Id, StringComparison.Ordinal))
        {
            throw new ConsentRequiredException(spec.Id);
        }
        if (!ModelFiles.IsSha256Hex(spec.Sha256Hex)) throw new ArgumentException("The catalogue entry has no valid SHA-256.", nameof(spec));
        if (spec.ExpectedBytes <= 0) throw new ArgumentException("The catalogue entry has no expected size.", nameof(spec));
        if (!IsAllowedUrl(spec.Url)) throw new ModelDownloadException("This model's download address is not an approved source.");

        Directory.CreateDirectory(_folder);
        string final = FinalPath(spec);
        string partial = PartialPath(spec);
        // A file of the right size may still have been swapped; only a matching hash counts as installed.
        // A mismatch is quarantined and the download starts again below.
        if (File.Exists(final) && new FileInfo(final).Length == spec.ExpectedBytes
            && await VerifyInstalledAsync(spec, ct).ConfigureAwait(false))
        {
            return final;
        }

        long have = File.Exists(partial) ? new FileInfo(partial).Length : 0;
        if (have > spec.ExpectedBytes)
        {
            File.Delete(partial);
            have = 0;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, spec.Url);
        if (have > 0) request.Headers.Range = new RangeHeaderValue(have, null);
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

        // Redirects are followed by the client, so check where the bytes really come from.
        string? host = response.RequestMessage?.RequestUri?.Host;
        if (host == null || !IsAllowedHost(host))
        {
            throw new ModelDownloadException("The download was redirected to an address that is not approved.");
        }
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            // The partial file is not usable. Start again on the next attempt.
            File.Delete(partial);
            throw new ModelDownloadException("The partial download was rejected by the server. Press Download again to start over.");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new ModelDownloadException("The server returned HTTP " + (int)response.StatusCode + ". Try again later.");
        }

        bool append = have > 0 && response.StatusCode == HttpStatusCode.PartialContent;
        if (!append) have = 0;

        using (var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        using (var target = new FileStream(partial, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
        {
            var buffer = new byte[1 << 16];
            long done = have;
            progress?.Report(new DownloadProgress(done, spec.ExpectedBytes));
            int n;
            while ((n = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                done += n;
                progress?.Report(new DownloadProgress(done, spec.ExpectedBytes));
            }
        }

        long size = new FileInfo(partial).Length;
        if (size != spec.ExpectedBytes)
        {
            if (size > spec.ExpectedBytes) File.Delete(partial);
            throw new ModelDownloadException("The download is " + size + " bytes but " + spec.ExpectedBytes
                + " were expected. Press Download again to finish it.");
        }

        string actual = await ModelFiles.Sha256HexAsync(partial, ct).ConfigureAwait(false);
        if (!string.Equals(actual, spec.Sha256Hex, StringComparison.OrdinalIgnoreCase))
        {
            string quarantined = Quarantine(partial, spec.FileName);
            throw new IntegrityException(spec.Id, spec.Sha256Hex, actual, quarantined);
        }

        File.Move(partial, final, overwrite: true);
        return final;
    }

    /// <summary>Moves a bad file out of the models folder, so it can never be loaded, and keeps it for diagnosis.</summary>
    public string Quarantine(string path, string fileName)
    {
        Directory.CreateDirectory(QuarantineFolder);
        string target = Path.Combine(QuarantineFolder, fileName + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + ".bad");
        File.Move(path, target, overwrite: true);
        return target;
    }

    /// <summary>Re-hashes an installed file against its pinned checksum. A mismatch moves it to quarantine.</summary>
    public async Task<bool> VerifyInstalledAsync(ModelSpec spec, CancellationToken ct)
    {
        string final = FinalPath(spec);
        if (!File.Exists(final)) return false;
        string actual = await ModelFiles.Sha256HexAsync(final, ct).ConfigureAwait(false);
        if (string.Equals(actual, spec.Sha256Hex, StringComparison.OrdinalIgnoreCase)) return true;
        Quarantine(final, spec.FileName);
        return false;
    }
}
