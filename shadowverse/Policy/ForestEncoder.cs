using static SpireAdvisor.Forestcraft.Policy.Kernels;
using static SpireAdvisor.Forestcraft.Policy.Features;

namespace SpireAdvisor.Forestcraft.Policy;

/// <summary>One inference worker owns one policy and its reusable buffers. No game or Godot calls.</summary>
internal abstract class ForestEncoder
{
    protected const int D = Width;
    private const int Pools = 5, Heads = 8, Head = D / Heads;
    protected readonly Features _features;
    private readonly float[] _poolBias, _poolCount;
    private readonly Binding _moves, _powers, _piles;
    private readonly Block[] _blocks;
    private readonly LayerNorm _final;
    public int Version { get; }

    private readonly List<int> _core = new(), _pw = new(), _mv = new(), _pool = new();
    private int[] _position = [];
    private bool[] _superEvolved = [];
    private float[] _records = [], _context = [], _result = [], _scores = [];
    protected float[] _work = [], _hidden = [];
    private readonly float[] _mean = new float[D];

    protected ForestEncoder(Weights w)
    {
        Version = w.Version;
        _features = new Features(w);
        _poolBias = w.Take("pool_emb", Pools, D);
        _poolCount = w.Take("pool_n", Pools, D);
        _moves = new Binding(w, "move", D);
        _powers = new Binding(w, "bind_pw", 2 * D);
        _piles = new Binding(w, "bind_pool", 2 * D);
        _blocks = Enumerable.Range(0, 4).Select(i => new Block(w, $"encoder.layers.{i}")).ToArray();
        _final = new LayerNorm(w, "norm", D);
    }

    protected ReadOnlySpan<float> Encode(Frame frame)
    {
        _pw.Clear(); _mv.Clear(); _core.Clear(); _pool.Clear();
        Grow(ref _position, frame.Tokens);
        Grow(ref _superEvolved, frame.Tokens);
        Features.MarkSuperEvolved(frame, _superEvolved.AsSpan(0, frame.Tokens));
        Grow(ref _records, frame.Tokens * D);
        for (int i = 0; i < frame.Tokens; i++)
        {
            _position[i] = -1;
            switch (Role(frame, i))
            {
                case -1: _position[i] = _core.Count; _core.Add(i); break;
                case -2: if (frame.Owner(i) >= 0) _pw.Add(i); break;
                case -3: if (frame.Owner(i) >= 0) _mv.Add(i); break;
                case -4: _features.AddEncounter(frame, i, Row(_records, 0)); break;
                default: _pool.Add(i); break;
            }
            _features.Embed(frame, i, _superEvolved[i], Row(_records, i));
        }

        int rows = _core.Count + Pools;
        int capacity = Math.Max(rows, Math.Max(_pool.Count, Math.Max(_pw.Count, _mv.Count)));
        Grow(ref _context, rows * D);
        Grow(ref _work, Math.Max(capacity, frame.Actions * 4) * D);
        Grow(ref _hidden, Math.Max(Math.Max(capacity, frame.Actions) * 2, 3 * rows) * D);
        Grow(ref _result, capacity * D);
        Grow(ref _scores, rows);

        // Power and move embeddings use the pre-aggregation records. Moves only belong
        // to creatures in obs 30. Pool aggregation then sees all card attachments.
        Bind(frame, _pw, _powers, powers: true);
        Bind(frame, _mv, _moves, powers: false);
        for (int i = 0; i < _core.Count; i++) Row(_records, _core[i]).CopyTo(Row(_context, i));
        Pool(frame);
        foreach (var block in _blocks) block.Apply(_context, rows, _work, _hidden, _result, _scores);
        var x = _context.AsSpan(0, rows * D);
        _final.Apply(x, x);
        Array.Clear(_mean);
        for (int r = 0; r < rows; r++) Add(_mean, Row(_context, r));
        Scale(_mean, 1f / rows);
        _features.AddDecision(_mean, frame);
        return _mean;
    }

    private static void Grow<T>(ref T[] array, int size)
    {
        if (array.Length < size) array = new T[Math.Max(size, array.Length * 2)];
    }

    protected ReadOnlySpan<float> Reference(int index, float[] none) =>
        index < 0 ? none : _position[index] < 0 ? Row(_records, index) : Row(_context, _position[index]);

    private void Bind(Frame frame, List<int> indices, Binding layer, bool powers)
    {
        if (indices.Count == 0) return;
        for (int j = 0; j < indices.Count; j++) Row(_records, indices[j]).CopyTo(Row(_work, j));
        layer.Apply(_work, _hidden, _result, indices.Count);
        for (int j = 0; j < indices.Count; j++)
        {
            int i = indices[j];
            Span<float> v = Row(_result, j);
            if (powers)
            {
                Add(v, Row(_work, j));
                if (frame.Kind(i) == 3)
                {
                    var f = frame.Token(i);
                    if (f[19] > 0) Multiply(v, _features.ReturnGate);
                    if (f[18] > 0) Multiply(v, _features.BridgeGate);
                    if (f[17] > 0) Multiply(v, _features.ShopGate);
                }
            }
            Add(Row(_records, frame.Owner(i)), v);
        }
    }

    private void Pool(Frame frame)
    {
        Span<int> counts = stackalloc int[Pools];
        counts.Clear();
        _context.AsSpan(_core.Count * D, Pools * D).Clear();
        for (int j = 0; j < _pool.Count; j++) Row(_records, _pool[j]).CopyTo(Row(_work, j));
        _piles.Apply(_work, _hidden, _result, _pool.Count);
        for (int j = 0; j < _pool.Count; j++)
        {
            int pool = Role(frame, _pool[j]);
            counts[pool]++;
            var v = Row(_result, j);
            Add(v, Row(_work, j));
            Add(Row(_context, _core.Count + pool), v);
        }
        for (int k = 0; k < Pools; k++)
        {
            var v = Row(_context, _core.Count + k);
            Scale(v, 1f / Math.Max(counts[k], 1));
            Add(v, Row(_poolBias, k));
            ScaleAdd(v, Row(_poolCount, k), MathF.Log(1 + counts[k]));
        }
    }

    private sealed class Binding(Weights w, string prefix, int width)
    {
        private readonly Dense _input = new(w, prefix + "_in", D, width);
        private readonly Dense _output = new(w, prefix + "_out", width, D);

        internal void Apply(float[] input, float[] hidden, float[] output, int rows)
        {
            _input.Apply(input, hidden, rows);
            Gelu(hidden.AsSpan(0, rows * width));
            _output.Apply(hidden, output, rows);
        }
    }

    private sealed class Block(Weights w, string prefix)
    {
        private readonly LayerNorm _n1 = new(w, prefix + ".norm1", D);
        private readonly Dense _qkv = new(w, prefix + ".self_attn.in_proj", D, 3 * D, "_");
        private readonly Dense _out = new(w, prefix + ".self_attn.out_proj", D, D);
        private readonly LayerNorm _n2 = new(w, prefix + ".norm2", D);
        private readonly Dense _ff1 = new(w, prefix + ".linear1", D, 2 * D);
        private readonly Dense _ff2 = new(w, prefix + ".linear2", 2 * D, D);

        // torch.nn.TransformerEncoderLayer, norm_first=True, dropout=0, default ReLU.
        internal void Apply(float[] context, int rows, float[] work, float[] hidden, float[] result, float[] scores)
        {
            var x = context.AsSpan(0, rows * D);
            var t = work.AsSpan(0, rows * D);
            var y = result.AsSpan(0, rows * D);
            _n1.Apply(x, t);
            _qkv.Apply(t, hidden, rows);
            t.Clear();
            var p = scores.AsSpan(0, rows);
            float scale = 1f / MathF.Sqrt(Head);
            for (int i = 0; i < rows; i++)
            {
                for (int h = 0; h < D; h += Head)
                {
                    var q = hidden.AsSpan(i * 3 * D + h, Head);
                    for (int j = 0; j < rows; j++)
                        p[j] = Dot(q, hidden.AsSpan(j * 3 * D + D + h, Head)) * scale;
                    Softmax(p);
                    var head = t.Slice(i * D + h, Head);
                    for (int j = 0; j < rows; j++)
                        ScaleAdd(head, hidden.AsSpan(j * 3 * D + 2 * D + h, Head), p[j]);
                }
            }
            _out.Apply(t, y, rows);
            Add(x, y);
            _n2.Apply(x, t);
            _ff1.Apply(t, hidden, rows);
            Relu(hidden.AsSpan(0, rows * 2 * D));
            _ff2.Apply(hidden, y, rows);
            Add(x, y);
        }
    }
}
