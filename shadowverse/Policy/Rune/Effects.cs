namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RunePolicy
{
    private void Adjust(Frame f, int[] index, float[] scores)
    {
        int kind = f.Header[1];
        float best = scores.Max();
        if (f.Header[11] == 0 && kind is 3 or 8 or 11)
        {
            float factor = kind switch { 3 => .60f, 8 => .82f, _ => .90f };
            for (int i = 0; i < f.Actions; i++) scores[i] = (scores[i] - best) * factor;
            if (kind == 11) return;
            float threshold = kind == 8 ? 4.75f : 3.3f, width = kind == 8 ? .60f : .42f;
            for (int i = 0; i < f.Actions; i++)
            {
                if (!(kind == 3 && f.Verb(i) == 7 || kind == 8 && f.Verb(i) == 14 && f.Action(i)[0] <= f.Header[10])) continue;
                int s = f.Source(i);
                if (s < 0 || f.Kind(s) != 4 || f.Zone(s) != 8 || _active[index[s]] == 0) continue;
                bool owned = false;
                for (int j = 0; j < f.Tokens; j++)
                    if (f.Zone(j) == 7 && f.Kind(j) == 4 && f.Id(j) == f.Id(s)) { owned = true; break; }
                float excess = -scores[i] - threshold;
                if (!owned && excess > 0) scores[i] = -threshold - width * MathF.Asinh(excess / width);
            }
        }
        if (f.Header[11] == 0 || kind is not (1 or 2) || f.Token(0)[9] is < 1 or > 5) return;
        bool viable = false;
        bool Target(int i) => kind == 2 ? f.Verb(i) == 5 :
            f.Verb(i) is 2 or 19 or 20 or 21 && f.Action(i)[10] < f.Header[8];
        for (int i = 0; i < f.Actions; i++)
        {
            if (kind == 1 && (f.Action(i)[14] > 0 || f.Verb(i) == 1 && f.Action(i)[10] >= f.Header[8])) return;
            viable |= Target(i);
        }
        if (!viable) return;
        for (int i = 0; i < f.Actions; i++)
        {
            scores[i] -= best;
            if (Target(i)) scores[i] += .55f * Math.Clamp(-scores[i] - 3, 0, 12);
        }
    }

    private void Effects(Frame f, int[] index, Mat facts, Mat global, Mat pointers, Mat amounts, float[] logits)
    {
        var piles = Pool(facts, 4, i => f.Kind(i) != 4 ? -1 : f.Zone(i) switch
        {
            7 => 0,
            3 => 1,
            4 or 16 or 17 or 18 => 2,
            5 => 3,
            _ => -1
        }, out _);
        var context = Norm("effects.context", Add(Project("effects.board", global), Linear("effects.piles", piles)));
        var prints = New(f.Actions, Facts * 5);
        for (int i = 0; i < f.Actions; i++)
        {
            int s = f.Source(i), t = f.Target(i);
            int a = s >= 0 ? index[s] : 0, b = t >= 0 ? index[t] : 0, baseRow = a - a % Tiers;
            var p = prints.Row(i);
            _book.Row(_offset[a]).CopyTo(p);
            _book.Row(_offset[b]).CopyTo(p[Facts..]);
            _book.Row(_offset[f.Key(i) * Tiers]).CopyTo(p[(2 * Facts)..]);
            _book.Row(_offset[a == baseRow ? a + 1 : a]).CopyTo(p[(3 * Facts)..]);
            _book.Row(_offset[baseRow + 4]).CopyTo(p[(4 * Facts)..]);
            Kernels.ScaleAdd(p.Slice(3 * Facts, Facts), p[..Facts], -1);
            Kernels.ScaleAdd(p[(4 * Facts)..], p[..Facts], -1);
        }
        var x = Norm("effects.norm", Add(Linear("effects.prints", prints), Project("effects.action", pointers),
            Linear("effects.amounts", amounts)));
        var rel = Relative(x);
        var cross = Silu(Linear("effects.cross.0", Cat(x, rel, Product(rel, context))));
        var y = Norm("effects.cross.3", Linear("effects.cross.2", cross));
        Residual(logits, Score("effects.score", y, Group(f)), 8);
    }
}
