namespace Ayn.Agent.Models;

/// <summary>A model the built-in catalogue knows: where it comes from, its exact size, and its pinned SHA-256.</summary>
public sealed record ModelSpec(string Id, string FileName, string Url, long ExpectedBytes, string Sha256Hex);

/// <summary>Progress of one download. <see cref="Total"/> is the expected size from the catalogue.</summary>
public sealed record DownloadProgress(long Received, long Total);

/// <summary>
/// Proof that the user agreed to download one model. Only a button handler, after the user confirmed the size and the
/// source in a dialog, may create one with <see cref="Given"/>. The installer refuses to download without it.
/// </summary>
public sealed class DownloadConsent
{
    private DownloadConsent(string modelId, DateTimeOffset givenAt)
    {
        ModelId = modelId;
        GivenAt = givenAt;
    }

    public string ModelId { get; }

    public DateTimeOffset GivenAt { get; }

    public static DownloadConsent Given(string modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId)) throw new ArgumentException("A model id is required.", nameof(modelId));
        return new DownloadConsent(modelId, DateTimeOffset.UtcNow);
    }
}

/// <summary>The download was attempted without the user's consent for this model.</summary>
public sealed class ConsentRequiredException : Exception
{
    public ConsentRequiredException(string modelId)
        : base("Download " + modelId + " only after you confirm it.")
    {
    }
}

/// <summary>The downloaded (or imported) file does not match its pinned SHA-256. The file was moved to quarantine.</summary>
public sealed class IntegrityException : Exception
{
    public IntegrityException(string modelId, string expectedSha256, string actualSha256, string quarantinedPath)
        : base("The download for " + modelId + " failed its checksum, so it was discarded. Download it again.")
    {
        ModelId = modelId;
        ExpectedSha256 = expectedSha256;
        ActualSha256 = actualSha256;
        QuarantinedPath = quarantinedPath;
    }

    public string ModelId { get; }

    public string ExpectedSha256 { get; }

    public string ActualSha256 { get; }

    public string QuarantinedPath { get; }
}

/// <summary>A download or import failed for a reason the user can act on (network, size, server reply).</summary>
public sealed class ModelDownloadException : Exception
{
    public ModelDownloadException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

/// <summary>The file is not a usable GGUF model.</summary>
public sealed class InvalidModelFileException : Exception
{
    public InvalidModelFileException(string message)
        : base(message)
    {
    }
}
