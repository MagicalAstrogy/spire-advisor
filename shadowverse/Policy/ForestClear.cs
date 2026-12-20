using static SpireAdvisor.Forestcraft.Policy.Kernels;

namespace SpireAdvisor.Forestcraft.Policy;

// R36 run_auxiliary.clear uses the learner's public g, including decision and
// run-mode embeddings. It never consumes oracle features or candidate scores.
internal sealed class ForestClear : ForestEncoder
{
    private const int Hidden = 64;
    private readonly Dense _input;
    private readonly float[] _output;
    private readonly float _bias;

    internal ForestClear(byte[] data, string sha) : this(new Weights(data, sha, clear: true)) { }

    private ForestClear(Weights w) : base(w)
    {
        _input = new Dense(w, "clear.0", D, Hidden);
        _output = w.Take("clear.2.weight", 1, Hidden);
        _bias = w.Take("clear.2.bias", 1)[0];
        w.CheckComplete();
    }

    internal double? Estimate(Frame frame)
    {
        if (!frame.Macro || frame.Actions < 2) return null;
        var g = Encode(frame);
        double sum = 0, squares = 0;
        foreach (float v in g) { sum += v; squares += (double)v * v; }
        double mean = sum / D;
        double scale = 1 / Math.Sqrt(Math.Max(0, squares / D - mean * mean) + 1e-5);
        Span<float> x = stackalloc float[D];
        for (int i = 0; i < D; ++i) x[i] = (float)((g[i] - mean) * scale);
        Span<float> hidden = stackalloc float[Hidden];
        _input.Apply(x, hidden, 1);
        Gelu(hidden);
        float logit = Dot(hidden, _output) + _bias;
        return float.IsFinite(logit) ? 1 / (1 + Math.Exp(-logit)) : null;
    }
}
