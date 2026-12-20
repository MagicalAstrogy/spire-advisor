using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using V = System.Numerics.Vector<float>;

namespace SpireAdvisor.Forestcraft.Policy;

/// <summary>All feature widths here are multiples of Vector&lt;float&gt;.Count.</summary>
internal static class Kernels
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Span<V> Vectors(Span<float> values) => MemoryMarshal.Cast<float, V>(values);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ReadOnlySpan<V> Vectors(ReadOnlySpan<float> values) => MemoryMarshal.Cast<float, V>(values);

    internal static void Add(Span<float> dst, ReadOnlySpan<float> src)
    {
        var a = Vectors(dst);
        var b = Vectors(src);
        for (int j = 0; j < a.Length; ++j) a[j] += b[j];
    }

    internal static void ScaleAdd(Span<float> dst, ReadOnlySpan<float> src, float factor)
    {
        if (factor == 0f) return;
        var a = Vectors(dst);
        var b = Vectors(src);
        V f = new(factor);
        for (int j = 0; j < a.Length; ++j) a[j] = Vector.MultiplyAddEstimate(f, b[j], a[j]);
    }

    internal static void Scale(Span<float> dst, float factor)
    {
        var a = Vectors(dst);
        var f = new V(factor);
        for (int j = 0; j < a.Length; ++j) a[j] *= f;
    }

    internal static void Multiply(Span<float> dst, ReadOnlySpan<float> gate)
    {
        var a = Vectors(dst);
        var b = Vectors(gate);
        for (int j = 0; j < a.Length; ++j) a[j] *= b[j];
    }

    internal static float Dot(ReadOnlySpan<float> x, ReadOnlySpan<float> y)
    {
        var a = Vectors(x);
        var b = Vectors(y);
        var sum = V.Zero;
        for (int i = 0; i < a.Length; i++) sum = Vector.MultiplyAddEstimate(a[i], b[i], sum);
        return Vector.Sum(sum);
    }

    internal static void Relu(Span<float> x)
    {
        var a = Vectors(x);
        for (int j = 0; j < a.Length; ++j) a[j] = Vector.Max(a[j], V.Zero);
    }

    // GELU(x) = x Phi(x). A&S 26.2.17, max absolute error of Phi below 7.5e-8 before FP32 rounding.
    internal static void Gelu(Span<float> values)
    {
        var data = Vectors(values);
        for (int j = 0; j < data.Length; ++j)
        {
            V x = data[j];
            V t = V.One / (V.One + Vector.Abs(x) * 0.2316419f);
            V p = new V(1.330274429f) * t - new V(1.821255978f);
            p = p * t + new V(1.781477937f);
            p = p * t - new V(0.356563782f);
            p = p * t + new V(0.319381530f);
            V tail = p * t * 0.3989422804f * Vector.Exp(x * x * -0.5f);
            data[j] = x * Vector.ConditionalSelect(Vector.LessThan(x, V.Zero), tail, V.One - tail);
        }
    }

    internal static void Softmax(Span<float> x)
    {
        float max = float.NegativeInfinity;
        foreach (float f in x) max = MathF.Max(max, f);
        if (!float.IsFinite(max)) throw new ArithmeticException("Non-finite policy logits");
        double sum = 0;
        for (int i = 0; i < x.Length; i++) sum += x[i] = MathF.Exp(x[i] - max);
        float inv = (float)(1.0 / sum);
        for (int i = 0; i < x.Length; i++) x[i] *= inv;
    }
}

internal sealed class LayerNorm(Weights weights, string name, int width)
{
    private readonly float[] _scale = weights.Take(name + ".weight", width);
    private readonly float[] _bias = weights.Take(name + ".bias", width);
    internal void Apply(ReadOnlySpan<float> x, Span<float> y)
    {
        var scale = Kernels.Vectors(_scale.AsSpan());
        var bias = Kernels.Vectors(_bias.AsSpan());
        for (int off = 0; off < x.Length; off += width)
        {
            var src = Kernels.Vectors(x.Slice(off, width));
            var dst = Kernels.Vectors(y.Slice(off, width));
            // Avoid a hardware-width-dependent reduction here. Small errors in the
            // residual stream otherwise get amplified by the selection head.
            double sum = 0, squares = 0;
            foreach (float v in x.Slice(off, width))
            {
                sum += v;
                squares += (double)v * v;
            }
            double mu = sum / width;
            double variance = Math.Max(0, squares / width - mu * mu);
            V mean = new((float)mu);
            V inv = new((float)(1.0 / Math.Sqrt(variance + 1e-5)));
            for (int i = 0; i < src.Length; i++) dst[i] = (src[i] - mean) * inv * scale[i] + bias[i];
        }
    }
}

/// <summary>Prepack output columns once. Each input scalar fans out to four SIMD vectors.
/// Accumulate three rows together to reuse weights in a single-policy CPU workload.</summary>
internal sealed class Dense
{
    private readonly float[] _packed, _bias;
    private readonly int _input, _output;
    private static int Tile => 4 * V.Count;

    internal Dense(Weights weights, string name, int input, int output, string separator = ".", bool bias = true)
    {
        _input = input;
        _output = output;
        if (output % Tile != 0) throw new ArgumentOutOfRangeException(nameof(output));
        var w = weights.Take(name + separator + "weight", output, input);
        _bias = bias ? weights.Take(name + separator + "bias", output) : new float[output];
        _packed = new float[w.Length];
        int pos = 0;
        for (int col = 0; col < output; col += Tile)
            for (int k = 0; k < input; k++)
                for (int q = 0; q < Tile; q++) _packed[pos++] = w[(col + q) * input + k];
    }

    // The macro head can have logits in the thousands and cancellation near
    // zero. Accumulate its wide projection in double precision before GELU.
    internal void ApplyPrecise(ReadOnlySpan<float> x, Span<float> y, int rows)
    {
        var weights = Kernels.Vectors(_packed.AsSpan());
        var bias = Kernels.Vectors(_bias.AsSpan());
        var output = Kernels.Vectors(y);
        int stride = _output / V.Count;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < stride; c++)
            {
                int index = (c & ~3) * _input + (c & 3);
                Vector<double> lo = Vector.WidenLower(bias[c]), hi = Vector.WidenUpper(bias[c]);
                for (int i = 0; i < _input; i++, index += 4)
                {
                    Vector<double> value = new(x[r * _input + i]);
                    var w = weights[index];
                    lo = Vector.MultiplyAddEstimate(value, Vector.WidenLower(w), lo);
                    hi = Vector.MultiplyAddEstimate(value, Vector.WidenUpper(w), hi);
                }
                output[r * stride + c] = Vector.Narrow(lo, hi);
            }
    }

    internal void Apply(ReadOnlySpan<float> x, Span<float> y, int rows)
    {
        int n = _input, m = _output;
        var w = Kernels.Vectors(_packed.AsSpan());
        var b = Kernels.Vectors(_bias.AsSpan());
        var o = Kernels.Vectors(y);
        int stride = m / V.Count;
        for (int c = 0; c < stride; c += 4)
        {
            int r = 0;
            for (; r + 2 < rows; r += 3)
            {
                V a0 = V.Zero, a1 = V.Zero, a2 = V.Zero, a3 = V.Zero;
                V b0 = V.Zero, b1 = V.Zero, b2 = V.Zero, b3 = V.Zero;
                V d0 = V.Zero, d1 = V.Zero, d2 = V.Zero, d3 = V.Zero;
                int p = c * n;
                for (int i = r * n, end = i + n; i < end; i++, p += 4)
                {
                    V a = new(x[i]), h = new(x[i + n]), d = new(x[i + 2 * n]);
                    V v = w[p];
                    a0 = Vector.MultiplyAddEstimate(a, v, a0);
                    b0 = Vector.MultiplyAddEstimate(h, v, b0);
                    d0 = Vector.MultiplyAddEstimate(d, v, d0);
                    v = w[p + 1];
                    a1 = Vector.MultiplyAddEstimate(a, v, a1);
                    b1 = Vector.MultiplyAddEstimate(h, v, b1);
                    d1 = Vector.MultiplyAddEstimate(d, v, d1);
                    v = w[p + 2];
                    a2 = Vector.MultiplyAddEstimate(a, v, a2);
                    b2 = Vector.MultiplyAddEstimate(h, v, b2);
                    d2 = Vector.MultiplyAddEstimate(d, v, d2);
                    v = w[p + 3];
                    a3 = Vector.MultiplyAddEstimate(a, v, a3);
                    b3 = Vector.MultiplyAddEstimate(h, v, b3);
                    d3 = Vector.MultiplyAddEstimate(d, v, d3);
                }
                int t = r * stride + c;
                o[t] = a0 + b[c]; o[t + 1] = a1 + b[c + 1]; o[t + 2] = a2 + b[c + 2]; o[t + 3] = a3 + b[c + 3];
                t += stride;
                o[t] = b0 + b[c]; o[t + 1] = b1 + b[c + 1]; o[t + 2] = b2 + b[c + 2]; o[t + 3] = b3 + b[c + 3];
                t += stride;
                o[t] = d0 + b[c]; o[t + 1] = d1 + b[c + 1]; o[t + 2] = d2 + b[c + 2]; o[t + 3] = d3 + b[c + 3];
            }
            for (; r < rows; r++)
            {
                V a0 = V.Zero, a1 = V.Zero, a2 = V.Zero, a3 = V.Zero;
                int p = c * n;
                for (int i = r * n, end = i + n; i < end; i++, p += 4)
                {
                    V v = new(x[i]);
                    a0 = Vector.MultiplyAddEstimate(v, w[p], a0);
                    a1 = Vector.MultiplyAddEstimate(v, w[p + 1], a1);
                    a2 = Vector.MultiplyAddEstimate(v, w[p + 2], a2);
                    a3 = Vector.MultiplyAddEstimate(v, w[p + 3], a3);
                }
                int t = r * stride + c;
                o[t] = a0 + b[c]; o[t + 1] = a1 + b[c + 1]; o[t + 2] = a2 + b[c + 2]; o[t + 3] = a3 + b[c + 3];
            }
        }
    }
}
