using System.Text.Json;

namespace SpireAdvisor.Forestcraft.Policy;

// The worker accepts detached format-30 data only. Ranking (including whether to
// aggregate equivalent choices) is part of the backend, not a property of the HUD.
internal interface IModelBackend
{
    int Version { get; }
    Prediction Evaluate(Frame frame);
}

internal sealed record ModelProfile(string Key, string Title, string ShortZh, string TitleEn,
    string Character, string Vocabulary, int Size, string VocabHash, bool AutoRewards,
    Func<byte[], string, IModelBackend> Create)
{
    public static readonly ModelProfile Forest = new("alphadefect-r3", "Forestcraft C40 · EMA", "妖精 · C40",
        "Forestcraft · C40", Weights.Character, "Forestcraft.vocab.txt", Weights.VocabularySize,
        Weights.VocabularyHash, true, (bytes, sha) => new ForestPolicy(bytes, sha));
    public static readonly ModelProfile Rune = new("spirenet-v36", "Runecraft v36", "巫师 · v36",
        "Runecraft · v36", "SHADOWVERSEBYDMOD_CHARACTER_RUNECRAFT_CHARACTER", "Runecraft.vocab.txt", 7066,
        "0435A74E768FED7BB7F426F4A841DECAD22AC800DAF2D89846ED496B6C36BFC7", false,
        (bytes, sha) => new RunePolicy(bytes, sha));

    // Manifest data can select a compatible tensor file. It cannot name executable code.
    internal const string ClearKey = "forestcraft-clear";

    internal IModelBackend Load(string manifest, Func<string, byte[]?> read, Action<string>? warn = null)
    {
        using var json = JsonDocument.Parse(manifest);
        var (data, hash) = ReadSlot(json.RootElement, Key, read);
        if (this == Forest && json.RootElement.TryGetProperty(ClearKey, out _))
        {
            ForestClear? clear = null;
            try
            {
                var (bytes, sha) = ReadSlot(json.RootElement, ClearKey, read);
                clear = new ForestClear(bytes, sha);
            }
            catch (Exception ex) when (warn != null)
            {
                // A missing estimate must not prevent policy inference in the game.
                warn("Forestcraft clear estimate unavailable: " + ex.Message);
            }
            return new ForestPolicy(data, hash, clear);
        }
        return Create(data, hash);
    }

    private static (byte[], string) ReadSlot(JsonElement root, string key, Func<string, byte[]?> read)
    {
        var slot = root.GetProperty(key);
        var name = slot.GetProperty("file").GetString();
        var sha = slot.GetProperty("sha256").GetString();
        if (string.IsNullOrEmpty(name) || !name.EndsWith(".safetensors", StringComparison.Ordinal) ||
            name.Split('/').Any(p => p.Length == 0 || p.StartsWith('.') ||
                p.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.'))) ||
            sha is not { Length: 64 } || !sha.All(char.IsAsciiHexDigit))
            throw new InvalidDataException($"Invalid model entry for {key}");
        return (read(name) ?? throw new InvalidDataException($"Missing {name}"), sha);
    }
}
