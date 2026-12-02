namespace Ayn.Agent.Models;

/// <summary>
/// Copies a .gguf file the user chose into the models folder. The file must start with the GGUF header. If its name matches a
/// catalogue model, its SHA-256 must match that model's pinned value, so a renamed or damaged copy is refused.
/// </summary>
public static class ModelImporter
{
    public sealed record ImportResult(string Path, string Sha256Hex, long Bytes, string? KnownModelId);

    public static async Task<ImportResult> ImportAsync(string sourcePath, string modelsFolder, IEnumerable<ModelSpec> known, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            throw new InvalidModelFileException("The file to import does not exist.");
        }
        if (!string.Equals(Path.GetExtension(sourcePath), ".gguf", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidModelFileException("Only .gguf model files can be imported.");
        }
        if (new FileInfo(sourcePath).Length == 0)
        {
            throw new InvalidModelFileException("The file is empty.");
        }
        if (!await ModelFiles.HasGgufHeaderAsync(sourcePath, ct).ConfigureAwait(false))
        {
            throw new InvalidModelFileException("The file is not a GGUF model (its header is wrong).");
        }

        Directory.CreateDirectory(modelsFolder);
        string fileName = SafeFileName(Path.GetFileName(sourcePath));
        var catalogue = known.ToList();
        var sameName = catalogue.FirstOrDefault(m => string.Equals(m.FileName, fileName, StringComparison.OrdinalIgnoreCase));
        string target = UniquePath(modelsFolder, fileName);
        string partial = target + ".part";

        try
        {
            await using (var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true))
            await using (var copy = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
            {
                await source.CopyToAsync(copy, 1 << 16, ct).ConfigureAwait(false);
            }

            string sha = await ModelFiles.Sha256HexAsync(partial, ct).ConfigureAwait(false);
            if (sameName != null && !string.Equals(sha, sameName.Sha256Hex, StringComparison.OrdinalIgnoreCase))
            {
                throw new IntegrityException(sameName.Id, sameName.Sha256Hex, sha, "not moved");
            }
            string? knownId = catalogue.FirstOrDefault(m => string.Equals(m.Sha256Hex, sha, StringComparison.OrdinalIgnoreCase))?.Id;

            File.Move(partial, target, overwrite: false);
            return new ImportResult(target, sha, new FileInfo(target).Length, knownId);
        }
        finally
        {
            if (File.Exists(partial)) File.Delete(partial);
        }
    }

    /// <summary>Removes characters Windows does not allow in file names. The result always ends in .gguf.</summary>
    public static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        if (cleaned.Length == 0) cleaned = "imported-model";
        return Path.GetExtension(cleaned).Equals(".gguf", StringComparison.OrdinalIgnoreCase) ? cleaned : cleaned + ".gguf";
    }

    /// <summary>Adds " (2)", " (3)" and so on, so an import never overwrites a model already in the folder.</summary>
    public static string UniquePath(string folder, string fileName)
    {
        string path = Path.Combine(folder, fileName);
        string stem = Path.GetFileNameWithoutExtension(fileName);
        string ext = Path.GetExtension(fileName);
        for (int i = 2; File.Exists(path); i++)
        {
            path = Path.Combine(folder, stem + " (" + i + ")" + ext);
        }
        return path;
    }
}
