namespace Ayn.Agent.Inference;

/// <summary>
/// A model file may be loaded only if it is a .gguf file that exists inside one of the allowed folders. The runtime
/// never loads a path from anywhere else, so a stray or hostile path cannot be opened through the chat.
/// </summary>
public sealed class ModelPathRules
{
    private readonly string[] _roots;

    public ModelPathRules(IEnumerable<string> allowedRoots)
    {
        _roots = allowedRoots
            .Select(r => Path.GetFullPath(r).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar)
            .ToArray();
    }

    /// <summary>Returns the full path if it is allowed, otherwise throws with a message the user can act on.</summary>
    public string Validate(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InferenceException(InferenceErrorKind.ModelMissing, "No chat model is selected.");
        }
        string full = Path.GetFullPath(path);
        if (!string.Equals(Path.GetExtension(full), ".gguf", StringComparison.OrdinalIgnoreCase))
        {
            throw new InferenceException(InferenceErrorKind.InvalidModel, "The chat model must be a .gguf file.");
        }
        if (!_roots.Any(root => full.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InferenceException(InferenceErrorKind.InvalidModel,
                "The chat model must be inside Ayn's models folder.");
        }
        if (!File.Exists(full))
        {
            throw new InferenceException(InferenceErrorKind.ModelMissing, "The chat model file is missing. Download it again from AI Models.");
        }
        return full;
    }
}
