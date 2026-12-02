using Ayn.Agent.Models;
using Xunit;

namespace Ayn.Agent.Tests;

/// <summary>Importing a local .gguf file: header check, extension check, name safety, no overwrite, catalogue checksum.</summary>
public class ModelImporterTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ayn-import-test-" + Guid.NewGuid().ToString("N"));
    private readonly string _models;

    public ModelImporterTests()
    {
        _models = Path.Combine(_root, "models");
        Directory.CreateDirectory(_models);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string WriteFile(string name, params byte[] bytes)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static byte[] Gguf(int extra = 64)
    {
        var bytes = new byte[4 + extra];
        bytes[0] = (byte)'G';
        bytes[1] = (byte)'G';
        bytes[2] = (byte)'U';
        bytes[3] = (byte)'F';
        for (int i = 4; i < bytes.Length; i++) bytes[i] = (byte)(i * 7);
        return bytes;
    }

    [Fact]
    public async Task ValidGguf_IsCopiedIntoTheModelsFolder_WithItsChecksum()
    {
        var source = WriteFile("my-model.gguf", Gguf());

        var result = await ModelImporter.ImportAsync(source, _models, Array.Empty<ModelSpec>(), CancellationToken.None);

        Assert.Equal(Path.Combine(_models, "my-model.gguf"), result.Path);
        Assert.Equal(Gguf().Length, result.Bytes);
        Assert.Equal(64, result.Sha256Hex.Length);
        Assert.Null(result.KnownModelId);
        Assert.True(File.Exists(source), "The original file is left where it was.");
    }

    [Fact]
    public async Task NameCollision_NeverOverwritesAnExistingModel()
    {
        File.WriteAllBytes(Path.Combine(_models, "same.gguf"), new byte[] { 1, 2, 3 });
        var source = WriteFile("same.gguf", Gguf());

        var result = await ModelImporter.ImportAsync(source, _models, Array.Empty<ModelSpec>(), CancellationToken.None);

        Assert.Equal(Path.Combine(_models, "same (2).gguf"), result.Path);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(_models, "same.gguf")));
    }

    [Fact]
    public async Task WrongExtension_IsRefused()
    {
        var source = WriteFile("model.bin", Gguf());
        await Assert.ThrowsAsync<InvalidModelFileException>(() => ModelImporter.ImportAsync(source, _models, Array.Empty<ModelSpec>(), CancellationToken.None));
    }

    [Fact]
    public async Task WrongHeader_IsRefused()
    {
        var source = WriteFile("fake.gguf", new byte[] { (byte)'P', (byte)'K', 3, 4, 1, 2, 3 });
        await Assert.ThrowsAsync<InvalidModelFileException>(() => ModelImporter.ImportAsync(source, _models, Array.Empty<ModelSpec>(), CancellationToken.None));
        Assert.Empty(Directory.GetFiles(_models));
    }

    [Fact]
    public async Task EmptyFile_IsRefused()
    {
        var source = WriteFile("empty.gguf");
        await Assert.ThrowsAsync<InvalidModelFileException>(() => ModelImporter.ImportAsync(source, _models, Array.Empty<ModelSpec>(), CancellationToken.None));
    }

    [Fact]
    public async Task MissingFile_IsRefused()
    {
        await Assert.ThrowsAsync<InvalidModelFileException>(() =>
            ModelImporter.ImportAsync(Path.Combine(_root, "nope.gguf"), _models, Array.Empty<ModelSpec>(), CancellationToken.None));
    }

    [Fact]
    public async Task CatalogueName_WithTheWrongChecksum_IsRefused_AndNothingIsCopied()
    {
        var known = new ModelSpec("known", "known.gguf", "https://huggingface.co/x", 68, new string('0', 64));
        var source = WriteFile("known.gguf", Gguf());

        await Assert.ThrowsAsync<IntegrityException>(() => ModelImporter.ImportAsync(source, _models, new[] { known }, CancellationToken.None));
        Assert.Empty(Directory.GetFiles(_models));
    }

    [Fact]
    public async Task CatalogueChecksum_IsRecognisedWhenTheContentMatches()
    {
        var bytes = Gguf();
        var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        var known = new ModelSpec("known-model", "renamed.gguf", "https://huggingface.co/x", bytes.Length, sha);
        var source = WriteFile("my copy.gguf", bytes);

        var result = await ModelImporter.ImportAsync(source, _models, new[] { known }, CancellationToken.None);

        Assert.Equal("known-model", result.KnownModelId);
    }

    [Theory]
    [InlineData("a:b*c?.gguf", "a_b_c_.gguf")]
    [InlineData("plain.gguf", "plain.gguf")]
    [InlineData("noext", "noext.gguf")]
    public void SafeFileName_RemovesWindowsInvalidCharacters(string input, string expected)
    {
        Assert.Equal(expected, ModelImporter.SafeFileName(input));
    }
}
