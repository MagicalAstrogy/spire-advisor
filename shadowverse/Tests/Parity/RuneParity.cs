using SpireAdvisor.Forestcraft.Policy;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Diagnostics;

internal static class RuneParity
{
    // Card upgrades get a distinct synthetic preview token per source. Require
    // identical source, attached states, preview, action data and context. A
    // different enemy, direct-use actor, or actual card state never gets a pass.
    internal static bool SameChoice(Frame f, float[]? features, int a, int b)
    {
        bool SameToken(int i, int j)
        {
            if (i == j) return true;
            if (i < 0 || j < 0 || f.Kind(i) != 4 || f.Kind(j) != 4 ||
                f.Id(i) != f.Id(j) || f.Zone(i) != f.Zone(j) || f.Owner(i) != f.Owner(j) ||
                f.Aux(i) != f.Aux(j) || !f.Token(i).SequenceEqual(f.Token(j))) return false;
            int[] Children(int owner) => Enumerable.Range(0, f.Tokens).Where(k => f.Owner(k) == owner).ToArray();
            var left = Children(i);
            var right = Children(j);
            return left.Length == right.Length && left.Zip(right).All(pair =>
                f.Kind(pair.First) == f.Kind(pair.Second) && f.Id(pair.First) == f.Id(pair.Second) &&
                f.Zone(pair.First) == f.Zone(pair.Second) && f.Aux(pair.First) == f.Aux(pair.Second) &&
                f.Token(pair.First).SequenceEqual(f.Token(pair.Second)));
        }
        return f.Verb(a) == f.Verb(b) && f.Key(a) == f.Key(b) && f.CI[5 * a + 4] == f.CI[5 * b + 4] &&
            f.Action(a).SequenceEqual(f.Action(b)) &&
            (features == null || features.AsSpan(a * 17, 17).SequenceEqual(features.AsSpan(b * 17, 17))) &&
            SameToken(f.Source(a), f.Source(b)) &&
            (f.Target(a) == f.Target(b) || f.Verb(a) is 5 or 20 or 21 && f.Target(a) >= 0 &&
             f.Zone(f.Target(a)) == 12 && SameToken(f.Target(a), f.Target(b)));
    }

    // Separate opt-in diagnostic for repeated, identical gold offers.
    // Do not group rewards during play or accept different amounts, targets or attached records.
    internal static bool SameGold(Frame f, float[] features, int a, int b)
    {
        const int GoldReward = 1866; // REWARD:GoldReward in the pinned Runecraft vocabulary
        int i = f.Source(a), j = f.Source(b);
        if (f.Header[1] != 5 || f.Verb(a) != 10 || f.Verb(b) != 10 ||
            i < 0 || j < 0 || i == j || f.Target(a) != -1 || f.Target(b) != -1 ||
            f.Kind(i) != 9 || f.Id(i) != GoldReward || f.Zone(i) != 8 || f.Owner(i) != -1 ||
            f.Aux(i) != 0 || f.Token(i)[0] <= 0 ||
            !f.TI.AsSpan(5 * i, 5).SequenceEqual(f.TI.AsSpan(5 * j, 5)) ||
            !f.Token(i).SequenceEqual(f.Token(j)) ||
            !f.CI.AsSpan(a * 5 + 2, 3).SequenceEqual(f.CI.AsSpan(b * 5 + 2, 3)) ||
            !f.Action(a).SequenceEqual(f.Action(b)) ||
            !features.AsSpan(a * 17, 17).SequenceEqual(features.AsSpan(b * 17, 17))) return false;
        for (int t = 0; t < f.Tokens; ++t)
            if (f.Owner(t) == i || f.Owner(t) == j) return false;
        return true;
    }

    internal static int Run(string[] args)
    {
        var bytes = File.ReadAllBytes(args[1]);
        var model = new RunePolicy(bytes, Convert.ToHexString(SHA256.HashData(bytes)));
        bool allowGold = args[^1] == "--equivalent-gold";
        if (allowGold) args = args[..^1];
        int equivalent = 0, gold = 0;
        int n = 0, bad = 0, actions = 0, deltas = 0;
        double max = 0, worstProbability = 0;
        var timings = new List<double>();
        foreach (var filename in args.Skip(2))
        {
            using var br = new BinaryReader(File.OpenRead(filename));
            T[] Read<T>(int count) where T : unmanaged
            {
                T[] data = new T[count];
                br.BaseStream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));
                return data;
            }
            int row = 0;
            while (br.BaseStream.Position < br.BaseStream.Length)
            {
                var h = Read<int>(34);
                int t = h[2], a = h[3];
                if (h[0] != 30 || t is < 1 or > 16384 || a is < 1 or > 4096)
                    throw new InvalidDataException($"Invalid v36 fixture at {filename}:{row}");
                var f = new Frame(h, Read<int>(5 * t), Read<float>(30 * t), Read<int>(5 * a), Read<float>(20 * a));
                var prior = Read<float>(a);
                var context = Read<float>(16 * a);
                var scores = Read<float>(a);
                int expected = br.ReadInt32();
                var features = new float[a * 17];
                for (int i = 0; i < a; i++)
                {
                    features[i * 17] = prior[i];
                    context.AsSpan(i * 16, 16).CopyTo(features.AsSpan(i * 17 + 1));
                }
                if (args[0] == "rune-combat" && h[1] != 1) { row++; continue; }
                var start = Stopwatch.GetTimestamp();
                if (args[0] != "rune-net")
                {
                    var actual = model.FeaturesFor(f);
                    for (int i = 0; i < actual.Length; i++)
                        if (!float.IsFinite(actual[i]) || Math.Abs(actual[i] - features[i]) > 0.0005)
                        {
                            if (deltas++ < 20)
                                Console.WriteLine($"{filename} #{row} kind {h[1]} col {i % 17} action {i / 17} {features[i]} -> {actual[i]}");
                            break;
                        }
                    features = actual;
                }
                if (args[0] is not ("rune-features" or "rune-combat"))
                {
                    var result = model.Evaluate(f, features);
                    timings.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                    if (result.Best != expected)
                    {
                        // Report even a one-ULP reversal. Never aggregate these probabilities in play.
                        int got = result.Best;
                        bool same = SameChoice(f, features, expected, got) &&
                            Math.Abs(scores[expected] - scores[got]) < .0001 &&
                            Math.Abs(result.Logits[expected] - result.Logits[got]) < .0001;
                        if (same) equivalent++;
                        else if (SameGold(f, features, expected, got) &&
                            Math.Abs(scores[expected] - scores[got]) < .0001 &&
                            Math.Abs(result.Logits[expected] - result.Logits[got]) < .0001)
                        {
                            gold++;
                            Console.WriteLine($"{filename} #{row} equivalent gold {f.Token(f.Source(got))[0]}, expected {expected}, got {got}");
                        }
                        else if (bad++ < 12)
                            Console.WriteLine($"{filename} #{row} kind {h[1]} expected {expected} got {got}, verb {f.Verb(got)}, source {f.Source(expected)}->{f.Source(got)}, target {f.Target(expected)}->{f.Target(got)} gap {scores[expected] - scores[got]}");
                    }
                    for (int i = 0; i < a; i++) max = Math.Max(max, Math.Abs(result.Logits[i] - scores[i]));
                    Kernels.Softmax(scores);
                    for (int i = 0; i < a; i++) worstProbability = Math.Max(worstProbability, Math.Abs(result.Probabilities[i] - scores[i]));
                }
                n++; row++; actions += a;
            }
        }
        timings.Sort();
        if (timings.Count > 0) Console.WriteLine($"Median {timings[n / 2]:F3} ms, p95 {timings[n * 95 / 100]:F3} ms");
        Console.WriteLine($"Rune v36/{model.Version}: {n} frames, {actions} actions, {bad + equivalent + gold} raw top1 differences ({equivalent} equivalent near-ties, {gold} identical gold offers, {bad} other), {deltas} input differences. max |logit| error {max:G6}, probability error {worstProbability:G6}");
        return n > 0 && bad == 0 && (allowGold || gold == 0) && deltas == 0 && max < .001 && worstProbability < .0001 ? 0 : 1;
    }
}
