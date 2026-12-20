namespace SpireAdvisor.Forestcraft.Policy;

// Single unpadded observation. Scratch storage belongs to this policy's worker.
// All row indices are local to the frame. No game objects or code from the model.
internal sealed partial class RunePolicy
{
    private readonly record struct Mat(int Rows, int Width, float[] Data)
    {
        internal Span<float> All => Data.AsSpan(0, Rows * Width);
        internal Span<float> Row(int i) => All.Slice(i * Width, Width);
        internal Span<float> At(int i) => Row(Rows == 1 ? 0 : i);
        internal Mat Flat => new(1, Rows * Width, Data);
        internal Mat First => new(1, Width, Data);
    }

    private readonly List<float[]> _scratch = [];
    private int _next;
    private Mat New(int rows, int width)
    {
        int count = checked(rows * width);
        if (_next == _scratch.Count) _scratch.Add(new float[count]);
        var data = _scratch[_next];
        if (data.Length < count) _scratch[_next] = data = new float[count + count / 4];
        else data.AsSpan(0, count).Clear();
        _next++;
        return new(rows, width, data);
    }

    private readonly Dictionary<string, (Dense Dense, int Input, int Output)> _layers = new();
    private readonly Dictionary<string, (LayerNorm Layer, int Size)> _norms = new();
    private readonly Dictionary<string, (float[] Weight, float[] Bias, int Width)> _scores = new();

    private Mat Linear(string key, Mat x)
    {
        var (dense, input, output) = _layers[key];
        if (x.Width != input) throw new InvalidDataException($"Invalid width for {key}");
        var y = New(x.Rows, output);
        dense.Apply(x.All, y.All, x.Rows);
        return y;
    }

    private Mat Norm(string key, Mat x)
    {
        var (layer, size) = _norms[key];
        if (x.Width != size) throw new InvalidDataException($"Invalid width for {key}");
        var y = New(x.Rows, size);
        layer.Apply(x.All, y.All);
        return y;
    }

    private Mat Project(string key, Mat x) => Linear(key + ".1", Norm(key + ".0", x));

    private float[] Score(string key, Mat x, int head = 0)
    {
        var (weight, bias, width) = _scores[key];
        if (width != x.Width) throw new InvalidDataException(key);
        float[] scores = new float[x.Rows];
        var w = weight.AsSpan(width * head, width);
        for (int i = 0; i < x.Rows; i++) scores[i] = Kernels.Dot(w, x.Row(i)) + bias[head];
        return scores;
    }

    private Mat Cat(params Mat[] cols)
    {
        int n = cols.Max(c => c.Rows);
        var y = New(n, cols.Sum(c => c.Width));
        int offset = 0;
        foreach (var x in cols)
        {
            if (x.Rows != 1 && x.Rows != n) throw new InvalidDataException("Mismatched row counts");
            for (int i = 0; i < n; i++) x.At(i).CopyTo(y.Row(i)[offset..]);
            offset += x.Width;
        }
        return y;
    }

    private Mat Add(params Mat[] inputs)
    {
        var y = New(inputs.Max(c => c.Rows), inputs[0].Width);
        foreach (var x in inputs)
        {
            if (x.Width != y.Width || x.Width % System.Numerics.Vector<float>.Count != 0)
                throw new InvalidDataException("Invalid vector width");
            for (int i = 0; i < y.Rows; i++) Kernels.Add(y.Row(i), x.At(i));
        }
        return y;
    }

    private Mat Product(Mat a, Mat b)
    {
        var y = New(a.Rows, a.Width);
        a.All.CopyTo(y.All);
        for (int i = 0; i < y.Rows; i++) Kernels.Multiply(y.Row(i), b.At(i));
        return y;
    }

    private Mat Relative(Mat x)
    {
        var mean = New(1, x.Width);
        for (int i = 0; i < x.Rows; i++) Kernels.ScaleAdd(mean.All, x.Row(i), -1f / x.Rows);
        return Add(x, mean);
    }

    private static float Signed(float x) => MathF.CopySign((float)Math.Log(1d + MathF.Abs(x)), x);
    private Mat Log(Mat x)
    {
        var y = New(x.Rows, x.Width);
        for (int i = 0; i < x.All.Length; i++) y.Data[i] = Signed(x.Data[i]);
        return y;
    }

    // Only called on fresh linear outputs.
    private static Mat Silu(Mat x)
    {
        foreach (ref float v in x.All) v /= 1f + MathF.Exp(-v);
        return x;
    }
    private static Mat Gelu(Mat x)
    {
        foreach (ref float v in x.All)
            v *= 0.5f * (1 + MathF.Tanh(0.7978845608f * (v + 0.044715f * v * v * v)));
        return x;
    }

    private Mat Normalize(Mat x, Mat film = default, int offset = 0)
    {
        var y = New(x.Rows, x.Width);
        for (int i = 0; i < x.Rows; i++)
        {
            var input = x.Row(i);
            var output = y.Row(i);
            double sum = 0, sum2 = 0;
            foreach (float v in input) { sum += v; sum2 += (double)v * v; }
            double mean = sum / x.Width;
            float inv = (float)(1 / Math.Sqrt(Math.Max(0, sum2 / x.Width - mean * mean) + 1e-5));
            for (int j = 0; j < x.Width; j++)
            {
                float v = (input[j] - (float)mean) * inv;
                output[j] = film.Width == 0 ? v : v * (1 + film.Data[offset + j]) + film.Data[offset + j + x.Width];
            }
        }
        return y;
    }

    private Mat Attention(Mat q, Mat kv, int width, int start)
    {
        const int heads = 4;
        int d = width / heads;
        var y = New(q.Rows, width);
        var scores = New(1, kv.Rows).All;
        float scale = 1 / MathF.Sqrt(d);
        for (int i = 0; i < q.Rows; i++)
            for (int col = 0; col < width; col += d)
            {
                var src = q.Row(i).Slice(col, d);
                var dst = y.Row(i).Slice(col, d);
                for (int j = 0; j < kv.Rows; j++)
                    scores[j] = Kernels.Dot(src, kv.Row(j).Slice(start + col, d)) * scale;
                Kernels.Softmax(scores);
                for (int j = 0; j < kv.Rows; j++)
                    Kernels.ScaleAdd(dst, kv.Row(j).Slice(start + width + col, d), scores[j]);
            }
        return y;
    }

    private Mat Block(string name, Mat x, Mat cond)
    {
        var film = Linear(name + ".film", cond);
        var qkv = Linear(name + ".qkv", Normalize(x, film));
        var residual = Add(x, Linear(name + ".proj", Attention(qkv, qkv, x.Width, x.Width)));
        var hidden = Gelu(Linear(name + ".ff1", Normalize(residual, film, x.Width * 2)));
        return Add(residual, Linear(name + ".ff2", hidden));
    }
}
