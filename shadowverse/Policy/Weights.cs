using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace SpireAdvisor.Forestcraft.Policy;

/// <summary>Data only. Accept exactly the named FP32 tensors for the frozen format-30 policy.</summary>
internal sealed class Weights
{
    public const string Character = "SHADOWVERSEBYDMOD_CHARACTER_FORESTCRAFT_CHARACTER";
    public const string VocabularyHash = "3A7C9D5C3D464014FE0E5AB2971F07988B02598D3A817765B3FE70DC0DB46850";
    public const int VocabularySize = 7519;
    public const int Slots = 8192;

    private readonly Dictionary<string, (int[] Shape, int Offset, int Length)> _entries = new(StringComparer.Ordinal);
    private readonly byte[] _bytes;
    internal int Version { get; }
    internal int RuleRows { get; }
    internal const string ForestRevision = "a6c03f04af8ed84218730258c0f10d844c9b0e069175975b31f467773a7fbae1";
    internal int[] EncounterIndices { get; } = new int[Slots];
    internal int EncounterStride { get; }

    internal Weights(byte[] bytes, string expectedSha256, ModelProfile? profile = null, bool clear = false)
    {
        if (!BitConverter.IsLittleEndian || bytes.Length is < 16 or > 128 * 1024 * 1024)
            throw new InvalidDataException("Invalid policy file size or byte order");
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), expectedSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Model SHA-256 mismatch");
        _bytes = bytes;
        long length = BinaryPrimitives.ReadInt64LittleEndian(bytes);
        if (length is < 2 or > 1_048_576 || length + 8 > bytes.Length)
            throw new InvalidDataException("Invalid safetensors header");
        int start = 8 + (int)length;
        using var json = JsonDocument.Parse(bytes.AsMemory(8, (int)length));
        JsonElement meta = json.RootElement.GetProperty("__metadata__");
        string Read(string key) => meta.GetProperty(key).GetString() ?? throw new InvalidDataException(key);
        profile ??= ModelProfile.Forest;
        if (Read("character") != profile.Character || Read("obs_format") != "30" || Read("mode") != "run" ||
            !Read("vocab_sha256").Equals(profile.VocabHash, StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(Read("version"), out int version) || version <= 0)
            throw new InvalidDataException($"Incompatible model for {profile.Key}");
        Version = version;
        if (profile == ModelProfile.Rune)
        {
            if (Read("schema") != "runecraft-spirenet-v36-v1" || Read("game") != "v0.114.0" ||
                Read("weights") != "model" ||
                Read("strategy") != "c4acf816a9cf8b2904ce20ae8407dd4c3dcd14919082b2be6b08709e530a588e" ||
                Read("catalog_sha256") != "f80d858d5686064079a3352117275727cee07cb1f2da2c7440eaad7762c48d0d")
                throw new InvalidDataException("Incompatible Runecraft v36 policy");
        }
        else
        {
            string schema = clear ? "forestcraft-c40-clear-v1" : "forestcraft-c40-policy-v1";
            if (Read("schema") != schema || Read("game") != "v0.115.0" || Read("weights") != (clear ? "learner" : "ema") ||
                (clear && Read("target") != "run_clear_macro_multi") ||
                Read("observation_revision") != ForestRevision || !int.TryParse(Read("rule_rows"), out int count) ||
                count is < 1 or > 4 * Slots)
                throw new InvalidDataException("Incompatible Forestcraft C40 policy");
            RuleRows = count;
            using var ids = JsonDocument.Parse(Read("encounter_ids"));
            int row = 0;
            foreach (var item in ids.RootElement.EnumerateArray())
            {
                int id = item.GetInt32();
                if (id <= 0 || id >= Slots || EncounterIndices[id] != 0)
                    throw new InvalidDataException("Invalid encounter table");
                EncounterIndices[id] = ++row;
            }
            EncounterStride = row + 1;

        }

        int cursor = 0;
        foreach (var entry in json.RootElement.EnumerateObject())
        {
            if (entry.NameEquals("__metadata__")) continue;
            var tensor = entry.Value;
            var shape = tensor.GetProperty("shape").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            var offsets = tensor.GetProperty("data_offsets");
            int size = sizeof(float);
            if (shape.Length is < 1 or > 3 || shape.Any(d => d <= 0))
                throw new InvalidDataException(entry.Name);
            foreach (int dim in shape) size = checked(size * dim);
            if (tensor.GetProperty("dtype").GetString() != "F32" || offsets.GetArrayLength() != 2 ||
                offsets[0].GetInt32() != cursor || offsets[1].GetInt32() != checked(cursor + size) ||
                size > bytes.Length - start - cursor || !_entries.TryAdd(entry.Name, (shape, start + cursor, size)))
                throw new InvalidDataException($"Bad tensor {entry.Name}");
            cursor += size;
        }
        if (cursor != bytes.Length - start) throw new InvalidDataException("Unexpected tensor data");
    }

    internal float[] Take(string name, params int[] shape)
    {
        if (!_entries.Remove(name, out var e) || !e.Shape.AsSpan().SequenceEqual(shape))
            throw new InvalidDataException($"Missing or mismatched tensor {name}");
        var floats = MemoryMarshal.Cast<byte, float>(_bytes.AsSpan(e.Offset, e.Length));
        foreach (float f in floats)
            if (!float.IsFinite(f)) throw new InvalidDataException($"Non-finite tensor {name}");
        return floats.ToArray();
    }

    internal void CheckComplete()
    {
        if (_entries.Count != 0)
            throw new InvalidDataException($"Unexpected tensor {_entries.Keys.First()}");
    }
}
