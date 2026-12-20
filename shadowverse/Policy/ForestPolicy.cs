using static SpireAdvisor.Forestcraft.Policy.Kernels;
using static SpireAdvisor.Forestcraft.Policy.Features;

namespace SpireAdvisor.Forestcraft.Policy;

internal sealed class ForestPolicy : ForestEncoder, IModelBackend
{
    private readonly Scorer _combat, _macro;
    private readonly Features.Actions _actions;
    private readonly float[] _none;
    internal ForestClear? Clear { get; }

    internal ForestPolicy(byte[] data, string expectedSha256, ForestClear? clear = null)
        : this(new Weights(data, expectedSha256), clear) { }

    private ForestPolicy(Weights w, ForestClear? clear) : base(w)
    {
        Clear = clear;
        _actions = new Features.Actions(w, _features);
        _none = w.Take("none_ref", D);
        _combat = new Scorer(w, "cand_mlp");
        _macro = new Scorer(w, "cand_mlp_m");
        w.CheckComplete();
    }

    public Prediction Evaluate(Frame frame)
    {
        frame.Validate();
        var mean = Encode(frame);
        for (int a = 0; a < frame.Actions; a++)
        {
            Reference(frame.Source(a), _none).CopyTo(Row(_work, 4 * a));
            Reference(frame.Target(a), _none).CopyTo(Row(_work, 4 * a + 1));
            _actions.Candidate(frame, a, Row(_work, 4 * a + 2), Row(_work, 4 * a), Row(_work, 4 * a + 1));
            mean.CopyTo(Row(_work, 4 * a + 3));
        }
        var head = frame.Macro ? _macro : _combat;
        var result = Prediction.Rank(frame, head.Logits(_work, _hidden, frame.Actions));
        if (Clear == null || !frame.Macro || frame.Actions < 2) return result;
        return result with { WinProbability = Clear.Estimate(frame) };
    }

    private sealed class Scorer(Weights w, string prefix)
    {
        private readonly bool _macro = prefix == "cand_mlp_m";
        private readonly Dense _input = new(w, prefix + ".0", 4 * D, 2 * D);
        private readonly float[] _out = w.Take(prefix + ".2.weight", 1, 2 * D);
        private readonly float _bias = w.Take(prefix + ".2.bias", 1)[0];
        internal float[] Logits(float[] input, float[] hidden, int rows)
        {
            if (_macro) _input.ApplyPrecise(input, hidden, rows);
            else _input.Apply(input, hidden, rows);
            Gelu(hidden.AsSpan(0, rows * 2 * D));
            float[] scores = new float[rows];
            for (int i = 0; i < rows; i++)
                scores[i] = Dot(hidden.AsSpan(i * 2 * D, 2 * D), _out) + _bias;
            return scores;
        }
    }
}
