using System.IO.Compression;
using Ayn.Agent.Models;

namespace Ayn.Agent.Inference;

/// <summary>
/// Installs a GPU runtime on demand. The download uses the model installer's consent, resume and checksum rules. The archives
/// are extracted on a background thread into a staging folder. Only a complete install replaces the backend folder, and the
/// downloaded archives are deleted once the install has succeeded. Archives that fail the checksum stay in quarantine.
/// </summary>
public static class RuntimePackageInstaller
{
    /// <summary>The consent a user gives for one backend. It is created from the confirmation dialog, not from code.</summary>
    public static string ConsentId(RuntimeBackend backend) => "runtime:" + backend.ToString().ToLowerInvariant();

    public static Task<string> InstallAsync(
        RuntimeBackend backend,
        DownloadConsent consent,
        string packagesFolder,
        string backendFolder,
        IProgress<DownloadProgress>? progress,
        CancellationToken ct,
        HttpMessageHandler? handler = null)
    {
        if (backend == RuntimeBackend.Cpu) throw new ArgumentException("The CPU runtime ships with Ayn and is not downloaded.", nameof(backend));
        return InstallPackagesAsync(backend, RuntimePackages.For(backend), consent, packagesFolder, backendFolder, progress, ct, handler);
    }

    /// <summary>The install itself, for a given list of packages. Tests use it with small archives of their own.</summary>
    public static async Task<string> InstallPackagesAsync(
        RuntimeBackend backend,
        IReadOnlyList<RuntimePackage> packages,
        DownloadConsent consent,
        string packagesFolder,
        string backendFolder,
        IProgress<DownloadProgress>? progress,
        CancellationToken ct,
        HttpMessageHandler? handler = null)
    {
        if (consent == null || consent.ModelId != ConsentId(backend))
        {
            throw new ConsentRequiredException(ConsentId(backend));
        }

        var installer = new ModelInstaller(packagesFolder, handler);
        var archives = new List<string>();
        foreach (var package in packages)
        {
            var spec = new ModelSpec(package.Id, package.FileName, package.Url, package.ExpectedBytes, package.Sha256Hex);
            // The user consented to the whole backend. Each archive is checked against its own pinned checksum.
            // A failed checksum throws here, and the bad archive is already in quarantine.
            archives.Add(await installer.DownloadAsync(spec, DownloadConsent.Given(package.Id), progress, ct).ConfigureAwait(false));
        }

        string staging = backendFolder.TrimEnd(Path.DirectorySeparatorChar) + ".staging-" + Guid.NewGuid().ToString("N");
        try
        {
            // Extraction is disk-heavy, so it runs off the UI thread.
            await Task.Run(() =>
            {
                Directory.CreateDirectory(staging);
                foreach (var archive in archives)
                {
                    ct.ThrowIfCancellationRequested();
                    ZipSafety.ExtractSafely(archive, staging);
                }
            }, ct).ConfigureAwait(false);

            if (!File.Exists(Path.Combine(staging, InferenceRuntimeManager.ServerExecutable)))
            {
                throw new ModelDownloadException("The " + backend + " download does not contain " + InferenceRuntimeManager.ServerExecutable + ".");
            }
            if (Directory.Exists(backendFolder)) Directory.Delete(backendFolder, recursive: true);
            Directory.Move(staging, backendFolder);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }

        // The install is complete and every archive passed its checksum, so the archives are no longer needed.
        foreach (var archive in archives)
        {
            try { File.Delete(archive); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return backendFolder;
    }

    /// <summary>True when the backend folder holds a complete server.</summary>
    public static bool IsInstalled(string backendFolder) =>
        File.Exists(Path.Combine(backendFolder, InferenceRuntimeManager.ServerExecutable));

    /// <summary>Removes an installed backend. The CPU build is never removed.</summary>
    public static void Remove(RuntimeBackend backend, string backendFolder)
    {
        if (backend == RuntimeBackend.Cpu) throw new ArgumentException("The bundled CPU build cannot be removed.", nameof(backend));
        if (Directory.Exists(backendFolder)) Directory.Delete(backendFolder, recursive: true);
    }
}

/// <summary>Extracts an archive only when every entry stays inside the destination folder.</summary>
public static class ZipSafety
{
    public static void ExtractSafely(string archivePath, string destination)
    {
        string root = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using var zip = ZipFile.OpenRead(archivePath);
        foreach (var entry in zip.Entries)
        {
            string target = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new ModelDownloadException("The archive contains a file outside its folder (" + entry.FullName + "). It was not extracted.");
            }
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(target);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
        }
    }
}
