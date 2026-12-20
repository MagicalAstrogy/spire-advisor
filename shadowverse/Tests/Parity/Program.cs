using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using SpireAdvisor.Forestcraft.Policy;

if (args is ["clear", var dir, var samples, var estimates]) return ClearParity.Run(dir, samples, estimates);
if (args is ["backends", var package]) return BackendTests.Run(package);
if (args.Length >= 3 && args[0] is "rune" or "rune-net" or "rune-features" or "rune-combat") return RuneParity.Run(args);
bool allowCopies = args.LastOrDefault() == "--equivalent-previews";
if (allowCopies) args = args[..^1];
if (args.Length is < 2 or > 3) throw new ArgumentException("Parity <safetensors> <reference.bin> [max-frames] [--equivalent-previews]");
var timer = Stopwatch.StartNew();
byte[] bytes = File.ReadAllBytes(args[0]);
string hash = Convert.ToHexString(SHA256.HashData(bytes));
var policy = new ForestPolicy(bytes, hash);
Console.WriteLine($"C40 v{policy.Version}, {hash}, {timer.ElapsedMilliseconds} ms load, SIMD {System.Numerics.Vector<float>.Count}");
BoundaryTests.Run(bytes);
using var br = new BinaryReader(File.OpenRead(args[1]));
if (!br.ReadBytes(4).SequenceEqual("R3P1"u8.ToArray()) || br.ReadInt32() != policy.Version)
    throw new InvalidDataException("Fixture version mismatch");

T[] Read<T>(int count) where T : unmanaged
{
    var a = new T[count];
    br.BaseStream.ReadExactly(MemoryMarshal.AsBytes(a.AsSpan()));
    return a;
}

int n = 0, actions = 0, mismatches = 0, merged = 0, copies = 0;
int limit = args.Length == 3 ? int.Parse(args[2]) : int.MaxValue;
float maxLogit = 0, maxProb = 0, largestReference = 0, maxScaled = 0;
var times = new List<double>();
var kinds = new SortedDictionary<int, int>();
while (n < limit && br.BaseStream.Position != br.BaseStream.Length)
{
    var h = Read<int>(34);
    int s = h[2], m = h[3];
    var frame = new Frame(h, Read<int>(5 * s), Read<float>(30 * s), Read<int>(5 * m), Read<float>(20 * m));
    var logits = Read<float>(m);
    var probs = Read<float>(m);
    var classes = Read<int>(m);
    int best = br.ReadInt32();
    long start = Stopwatch.GetTimestamp();
    var pred = policy.Evaluate(frame);
    times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    if (!pred.Classes.SequenceEqual(classes)) throw new InvalidDataException($"Wrong equivalence classes at {n}");
    if (Math.Abs(pred.Totals.Sum() - 1) > 1e-6) throw new InvalidDataException($"Unnormalized policy at {n}");
    if (classes.Distinct().Count() < m) merged++;
    for (int a = 0; a < m; a++)
    {
        float diff = Math.Abs(pred.Logits[a] - logits[a]);
        if (!float.IsFinite(diff)) throw new InvalidDataException($"Bad score at {n}");
        if (diff > maxLogit) { maxLogit = diff; largestReference = logits[a]; }
        // Some selection logits exceed 8,000. At that magnitude a single FP32 ULP is
        // 0.000488. Use a mixed tolerance, with a separate absolute probability check.
        float scaled = diff / (0.001f + 0.00001f * Math.Abs(logits[a]));
        if (scaled > Math.Max(1f, maxScaled))
            Console.WriteLine($"Outlier frame {n}, action {a}, kind {h[1]}, score {logits[a]:G9} vs {pred.Logits[a]:G9}, p {probs[a]:G9}, top logit {logits.Max():G9}");
        maxScaled = Math.Max(maxScaled, scaled);
        float probDiff = Math.Abs(pred.Probabilities[a] - probs[a]);
        if (probDiff >= 0.0001f)
            Console.WriteLine($"Probability error at {n}, kind {h[1]}, action {a}, p {probs[a]:G9} vs {pred.Probabilities[a]:G9}, logits [{string.Join(", ", logits)}] vs [{string.Join(", ", pred.Logits)}]");
        maxProb = Math.Max(maxProb, probDiff);
    }
    if (pred.Best != best)
    {
        // Never change equivalence classes or the policy itself. Report ties
        // only for distinct synthetic previews of identical physical cards.
        int got = pred.Best;
        if (frame.Verb(best) is 20 or 21 && frame.Source(best) != frame.Source(got) &&
            frame.Target(best) != frame.Target(got) && RuneParity.SameChoice(frame, null, best, got) &&
            classes.Count(x => x == best) == 1 && classes.Count(x => x == got) == 1 &&
            Math.Abs(logits[best] - logits[got]) < 0.0001f && Math.Abs(pred.Logits[best] - pred.Logits[got]) < 0.0001f)
            copies++;
        if (++mismatches <= 5)
            Console.Error.WriteLine($"Mismatch at {n} kind {h[1]}, expected #{best} got #{pred.Best}, logits [{string.Join(", ", logits)}] vs [{string.Join(", ", pred.Logits)}]");
    }
    kinds[h[1]] = kinds.GetValueOrDefault(h[1]) + 1;
    n++;
    actions += m;
}
if (n == 0) throw new InvalidDataException("No observations");
times.Sort();
Console.WriteLine($"{n} frames, {actions} candidates, {merged} with duplicates, {mismatches} top-1 flips ({copies} equivalent preview near-ties)");
Console.WriteLine($"max abs logits {maxLogit:G5}, probability {maxProb:G5}, median {times[n/2]:F3} ms, p95 {times[n*95/100]:F3} ms");
Console.WriteLine($"Decision counts {string.Join(", ", kinds)}");
Console.WriteLine($"Largest abs error at logit {largestReference:G9}, max fraction of mixed tolerance {maxScaled:F4}");
return mismatches == (allowCopies ? copies : 0) && maxScaled < 1f && maxProb < 0.0001f ? 0 : 1;
