using System.Runtime.InteropServices;
using SpireAdvisor.Forestcraft.Policy;

internal static class ClearParity
{
    internal static int Run(string folder, string samples, string estimates)
    {
        using var br = new BinaryReader(File.OpenRead(samples));
        using var reference = new BinaryReader(File.OpenRead(estimates));
        var catalog = File.ReadAllText(Path.Combine(folder, "models.json"));
        byte[] ReadWeight(string name) => File.ReadAllBytes(Path.Combine(folder, name));
        var net = (ForestPolicy)ModelProfile.Forest.Load(catalog, ReadWeight);
        if (net.Clear == null || !reference.ReadBytes(4).SequenceEqual("CLR1"u8.ToArray()) ||
            reference.ReadInt32() != net.Clear.Version || reference.ReadInt32() != net.Version ||
            !br.ReadBytes(4).SequenceEqual("R3P1"u8.ToArray()) || br.ReadInt32() != net.Version)
            throw new InvalidDataException("Clear fixture version mismatch");
        var policy = (ForestPolicy)ModelProfile.Forest.Load(catalog,
            name => name == "forestcraft-clear.safetensors" ? null : ReadWeight(name), _ => { });
        T[] Read<T>(int count) where T : unmanaged
        {
            var data = new T[count];
            br.BaseStream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));
            return data;
        }

        int count = reference.ReadInt32(), used = 0, combat = 0, forced = 0;
        double max = 0;
        for (int i = 0; i < count; ++i)
        {
            var h = Read<int>(34);
            int n = h[2], m = h[3];
            var f = new Frame(h, Read<int>(5 * n), Read<float>(30 * n), Read<int>(5 * m), Read<float>(20 * m));
            br.BaseStream.Seek(m * 12 + 4, SeekOrigin.Current);
            var expected = reference.ReadSingle();
            var pred = net.Evaluate(f);
            if (expected == -1)
            {
                if (pred.WinProbability != null || f.Macro && m > 1)
                    throw new InvalidDataException($"Unexpected clear prediction at {i}");
                if (f.Macro) forced++; else combat++;
                continue;
            }
            if (!float.IsFinite(expected) || expected is < 0 or > 1 ||
                pred.WinProbability is not double p || !double.IsFinite(p) || p is < 0 or > 1)
                throw new InvalidDataException($"Missing or invalid clear prediction at {i}");
            max = Math.Max(max, Math.Abs(p - expected));
            used++;
            var original = policy.Evaluate(f);
            if (original.WinProbability != null || pred.Best != original.Best ||
                !pred.Logits.AsSpan().SequenceEqual(original.Logits) ||
                !pred.Probabilities.AsSpan().SequenceEqual(original.Probabilities))
                throw new InvalidDataException($"Clear predictor affected policy at {i}");
        }
        if (reference.BaseStream.Position != reference.BaseStream.Length ||
            br.BaseStream.Position != br.BaseStream.Length) throw new InvalidDataException("Trailing fixture data");
        Console.WriteLine($"Clear v{net.Clear.Version}, policy v{net.Version}: {used} predictions, max |p| error {max:G6}, " +
            $"{combat} combat and {forced} forced frames withheld, policy scores identical.");
        return used > 0 && combat > 0 && forced > 0 && max < 0.0001 ? 0 : 1;
    }
}