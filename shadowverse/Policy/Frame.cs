using System.Runtime.InteropServices;

namespace SpireAdvisor.Forestcraft.Policy;

/// <summary>A copy of the public arrays only. No game references cross the worker boundary.</summary>
internal sealed record Frame(int[] Header, int[] TI, float[] TF, int[] CI, float[] CF)
{
    internal const int HeaderSize = 34, Integers = 5, TokenFeatures = 30, ActionFeatures = 20;
    internal int Tokens => Header[2];
    internal int Actions => Header[3];
    internal bool Macro => Header[11] == 0 && Header[1] is not (0 or 1 or 12);
    internal ReadOnlySpan<float> Token(int i) => TF.AsSpan(i * TokenFeatures, TokenFeatures);
    internal ReadOnlySpan<float> Action(int i) => CF.AsSpan(i * ActionFeatures, ActionFeatures);
    internal int Kind(int i) => TI[i * Integers];
    internal int Id(int i) => TI[i * Integers + 1];
    internal int Zone(int i) => TI[i * Integers + 2];
    internal int Owner(int i) => TI[i * Integers + 3];
    internal int Aux(int i) => TI[i * Integers + 4];
    internal int Verb(int i) => CI[i * Integers];
    internal int Source(int i) => CI[i * Integers + 1];
    internal int Target(int i) => CI[i * Integers + 2];
    internal int Key(int i) => CI[i * Integers + 3];
    internal int Purpose(int i) => CI[i * Integers + 4];

    internal void Validate()
    {
        if (Header.Length != HeaderSize || Header[0] != 30 || Header[1] is < 1 or > 11 ||
            Tokens is < 1 or > 16384 || Actions is < 1 or > 4096 ||
            TI.Length != Tokens * Integers || TF.Length != Tokens * TokenFeatures ||
            CI.Length != Actions * Integers || CF.Length != Actions * ActionFeatures || Kind(0) != 1)
            throw new InvalidDataException("Invalid public format-30 observation");
        for (int i = 0; i < Tokens; i++)
            if (Kind(i) is < 1 or > 16 || (Kind(i) == 1 && i != 0) || Zone(i) is < 0 or > 18 ||
                Owner(i) < -1 || Owner(i) >= Tokens)
                throw new InvalidDataException($"Invalid public token {i}");
        for (int i = 0; i < Actions; i++)
            if (Verb(i) is < 1 or > 25 || Source(i) < -1 || Source(i) >= Tokens || Target(i) < -1 || Target(i) >= Tokens)
                throw new InvalidDataException($"Invalid candidate {i}");
        foreach (float x in TF) if (!float.IsFinite(x)) throw new InvalidDataException("Invalid token feature");
        foreach (float x in CF) if (!float.IsFinite(x)) throw new InvalidDataException("Invalid candidate feature");
    }

    internal bool SameAs(Frame other) =>
        Header.AsSpan().SequenceEqual(other.Header) && TI.AsSpan().SequenceEqual(other.TI) &&
        SameBits(TF, other.TF) && CI.AsSpan().SequenceEqual(other.CI) && SameBits(CF, other.CF);

    private static bool SameBits(ReadOnlySpan<float> a, ReadOnlySpan<float> b) =>
        MemoryMarshal.AsBytes(a).SequenceEqual(MemoryMarshal.AsBytes(b));

    // sts2rl.greedy.equivalence_classes: preserve target identity, and actor identity for
    // directed right-click powers. Attachments are a multiset, including repeated powers.
    internal int[] EquivalenceClasses()
    {
        var groups = new int[Actions];
        var children = new Dictionary<int, List<int>>();
        for (int i = 0; i < Tokens; i++)
        {
            int parent = Owner(i);
            if (parent < 0) continue;
            if (!children.TryGetValue(parent, out var list)) children.Add(parent, list = new());
            list.Add(i);
        }
        int CompareChild(int a, int b)
        {
            int k = Kind(a).CompareTo(Kind(b));
            if (k != 0) return k;
            k = Id(a).CompareTo(Id(b));
            return k != 0 ? k : MemoryMarshal.AsBytes(Token(a)).SequenceCompareTo(MemoryMarshal.AsBytes(Token(b)));
        }
        foreach (var list in children.Values) if (list.Count > 1) list.Sort(CompareChild);
        bool EqualSource(int a, int b, int verb)
        {
            if (a == b) return true;
            if (a < 0 || b < 0 || verb == 24 || Kind(a) != Kind(b) || Id(a) != Id(b) ||
                Zone(a) != Zone(b) || Aux(a) != Aux(b) || !SameBits(Token(a), Token(b))) return false;
            children.TryGetValue(a, out var left);
            children.TryGetValue(b, out var right);
            if (left == null || right == null) return left == right;
            if (left.Count != right.Count) return false;
            for (int k = 0; k < left.Count; k++)
                if (CompareChild(left[k], right[k]) != 0) return false;
            return true;
        }
        for (int i = 0; i < Actions; i++)
        {
            groups[i] = i;
            for (int j = 0; j < i; j++)
            {
                if (groups[j] != j || Verb(i) != Verb(j) || Key(i) != Key(j) || Target(i) != Target(j) ||
                    !SameBits(Action(i), Action(j)) || !EqualSource(Source(i), Source(j), Verb(i))) continue;
                groups[i] = j;
                break;
            }
        }
        return groups;
    }
}

internal sealed record Prediction(float[] Logits, float[] Probabilities, int[] Classes, double[] Totals, int Best)
{
    // Present only for a public decision within the clear predictor's training domain.
    internal double? WinProbability { get; init; }

    internal static Prediction Argmax(float[] logits)
    {
        if (logits.Length == 0 || !logits.All(float.IsFinite)) throw new InvalidDataException("Invalid action scores");
        int best = 0;
        for (int i = 1; i < logits.Length; i++) if (logits[i] > logits[best]) best = i;
        float[] probs = (float[])logits.Clone();
        Kernels.Softmax(probs);
        return new(logits, probs, Enumerable.Range(0, logits.Length).ToArray(), Array.ConvertAll(probs, p => (double)p), best);
    }

    internal static Prediction Rank(Frame frame, float[] logits)
    {
        float[] probs = (float[])logits.Clone();
        Kernels.Softmax(probs);
        int[] classes = frame.EquivalenceClasses();
        double[] totals = new double[probs.Length];
        for (int i = 0; i < probs.Length; i++) totals[classes[i]] += probs[i];
        int best = 0;
        for (int i = 1; i < totals.Length; i++) if (totals[i] > totals[best]) best = i;
        return new(logits, probs, classes, totals, best);
    }
}
