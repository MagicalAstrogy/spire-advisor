namespace SpireAdvisor.Forestcraft.Policy;

// Corrections are ordered: later heads see earlier logits, including the strategic
// temperature and first-copy adjustments. Only the actor branch is needed for play.
internal sealed partial class RunePolicy
{
    private static void Residual(float[] logits, float[] raw, float bound)
    {
        float mean = raw.Sum() / raw.Length;
        for (int i = 0; i < raw.Length; i++)
            logits[i] += bound * MathF.Tanh((raw[i] - mean) / bound);
    }

    private Mat Gaps(float[] first, float[] second)
    {
        var y = New(first.Length, 4);
        float maxA = first.Max(), maxB = second.Max();
        for (int i = 0; i < first.Length; i++)
        {
            var row = y.Row(i);
            row[0] = first[i]; row[1] = first[i] - maxA;
            row[2] = second[i]; row[3] = second[i] - maxB;
        }
        return y;
    }

    private void Alternatives(Mat global, Mat pointers, Mat quantities, float[] prior, float[] learned, float[] logits)
    {
        var condition = Project("alternatives.condition", global);
        var extra = Log(Cat(quantities, Gaps(prior, learned)));
        var x = Add(Project("alternatives.project", pointers), Linear("alternatives.immediate", extra));
        var y = Norm("alternatives.norm", Block("alternatives.compare", x, condition));
        Residual(logits, Score("alternatives.score", y), 6);
    }

    private void Relations(Frame f, Mat global, Mat source, Mat x, Mat actions, Mat links, Mat numeric,
        float[] prior, float[] logits, int head)
    {
        var low = Norm("relations.input_norm", source);
        var kv = Linear("relations.key_value", Cat(x, low));
        var choice = Cat(Norm("relations.query_norm", actions), links, Gather(f, low));
        var q = Add(Linear("relations.play", choice), Linear("relations.numbers", Log(Cat(numeric, Gaps(prior, logits)))),
            Project("relations.condition", global));
        var board = Linear("relations.project", Attention(q, kv, D, 0));
        var joint = Add(q, board);
        var y = Cat(q, board, Product(q, board), Relative(joint));
        var change = Linear("relations.read.3", Gelu(Project("relations.read", y)));
        Residual(logits, Score("relations.score", Norm("relations.norm", Add(joint, change)), head), 9);
    }

    private Mat Pool(Mat x, int buckets, Func<int, int> bucket, out Mat counts)
    {
        counts = New(1, buckets);
        var y = New(buckets, x.Width);
        for (int i = 0; i < x.Rows; i++)
        {
            int b = bucket(i);
            if (b < 0) continue;
            counts.Data[b]++;
            Kernels.Add(y.Row(b), x.Row(i));
        }
        for (int i = 0; i < buckets; i++)
            Kernels.Scale(y.Row(i), 1f / MathF.Sqrt(Math.Max(1, counts.Data[i])));
        return y.Flat;
    }

    private static int Area(Frame f, int i) => f.Kind(i) == 4 ? f.Zone(i) switch
    { 3 => 0, 4 or 16 or 17 or 18 => 1, 5 => 2, 7 => 3, _ => -1 }
        : f.Zone(i) == 1 && f.Kind(i) is 3 or 5 or 6 ? 4 : -1;

    private void Loadout(Frame f, Mat source, Mat global, Mat pointers, Mat quantities, float[] prior, float[] logits)
    {
        var sums = Pool(Silu(Project("loadout.piece", source)), 5, i => Area(f, i), out var counts);
        var state = Linear("loadout.plan.3", Silu(Project("loadout.plan", Cat(global, sums))));
        var pricing = New(f.Actions, 6);
        var copies = New(f.Actions, 5);
        float best = logits.Max();
        for (int i = 0; i < f.Actions; i++)
        {
            int s = f.Source(i);
            if (s >= 0 && f.Id(s) > 0)
                for (int j = 0; j < f.Tokens; j++)
                {
                    int b = Area(f, j);
                    if (b >= 0 && f.Id(j) == f.Id(s)) copies.Row(i)[b]++;
                }
            float left = f.Header[10] - f.Action(i)[0];
            Span<float> p = pricing.Row(i);
            p[0] = prior[i]; p[1] = logits[i] - best; p[2] = logits[i];
            p[3] = left; p[4] = left - 100; p[5] = (float)f.Header[8] / Math.Max(1, f.Header[9]);
        }
        var data = Log(Cat(quantities, copies, counts, pricing));
        var x = Add(Project("loadout.choice", pointers), Linear("loadout.quantities", data));
        var action = Project("loadout.interact", Cat(x, state, Product(x, state)));
        var y = Norm("loadout.norm", Add(x, Linear("loadout.interact.3", Silu(action))));
        Residual(logits, Score("loadout.score", y, Group(f)), 10);
    }

    private void Encounter(Frame f, Mat global, Mat bosses, Mat combined, Mat pointers, Mat quantities,
        float[] prior, float[] logits, int head)
    {
        var groups = Pool(combined, 6, i => (f.Zone(i), f.Kind(i)) switch
        {
            (2, 2) => 0,
            (2, 10) => 1,
            (2, 3) => 2,
            (2, 4) => 3,
            (1, 3) => 4,
            (1, 5 or 6) => 5,
            _ => -1
        }, out _);
        var state = Linear("encounter.situation.3", Silu(Project("encounter.situation", Cat(global, bosses, groups))));
        float hp = f.Header[8], full = Math.Max(1, f.Header[9]), best = logits.Max(), incoming = 0;
        var info = New(f.Actions, 16);
        for (int i = 0; i < f.Actions; i++)
            if (f.Verb(i) == 1) incoming = Math.Max(incoming, f.Action(i)[10]);
        for (int i = 0; i < f.Actions; i++)
        {
            var p = info.Row(i);
            var cf = f.Action(i);
            if (f.Verb(i) is 2 or 3)
            {
                int t = f.Target(i);
                bool foe = t >= 0 && f.Kind(t) == 2 && f.Zone(t) == 2;
                float after = cf[10], dmg = Math.Max(0, cf[6]);
                float life = foe ? Math.Max(0, f.Token(t)[0]) : 0, block = foe ? Math.Max(0, f.Token(t)[2]) : 0;
                p[0] = incoming - after; p[1] = hp - after; p[2] = after / Math.Max(1, hp) * 8;
                p[3] = foe ? Math.Min(Math.Max(0, dmg - block), life) : dmg;
                p[4] = foe ? dmg - block - life : 0;
                p[5] = cf[12] - quantities.Row(i)[36] + f.Token(0)[6];
                p[6] = foe ? 1 : 0; p[7] = after >= hp ? 1 : 0;
            }
            p[8] = logits[i] - best; p[9] = logits[i]; p[10] = prior[i]; p[11] = f.Header[10] - cf[0];
            p[12] = incoming; p[13] = full; p[14] = hp / full; p[15] = hp;
        }
        var x = Norm("encounter.action_norm", Add(Project("encounter.play", pointers),
            Linear("encounter.effects", Log(Cat(quantities, info)))));
        var effect = New(f.Actions, D);
        for (int i = 0; i < f.Actions; i++)
            for (int j = 0; j < D; j++)
                effect.Row(i)[j] = x.Row(i)[j] * MathF.Tanh(state.Data[j]) + state.Data[j + D];
        var mix = Linear("encounter.mix.2", Silu(Linear("encounter.mix.0", Cat(x, effect, Relative(x)))));
        Residual(logits, Score("encounter.score", Norm("encounter.norm", Add(x, mix)), head), 7);
    }

    private void Panel(Frame f, Mat tf, Mat bosses, Mat combined, Mat full, Mat amounts, float[] logits, int head)
    {
        int Role(int i)
        {
            int family = (int)_family[f.Id(i)], parent = f.Owner(i);
            return (f.Zone(i), f.Kind(i)) switch
            {
                (2, 2) => 0,
                (2, 3) when family == 2 => 1,
                (2, 3) when family is 1 or 3 && parent >= 0 => f.Kind(parent) switch { 2 => 2, 4 => 3, _ => -1 },
                (2, 4) => tf.Row(i)[4] > 0 ? 4 : 5,
                (2, 9) => tf.Row(i)[0] < 0 ? 6 : 7,
                (2, 5 or 7) => 8,
                (1, 3) when family == 2 => 9,
                (3, 4) when family == 3 => 10,
                (_, 4) when family == 3 && Draw(f.Zone(i)) => 11,
                _ => -1
            };
        }
        var board = Pool(combined, 12, Role, out var counts);
        var values = New(1, 27);
        for (int i = 0; i < f.Tokens; i++)
        {
            var t = tf.Row(i);
            switch (Role(i))
            {
                case 0:
                    for (int j = 0; j < 7; j++) values.Data[j] += t[j < 5 ? j : j + 2];
                    break;
                case 7:
                    for (int j = 0; j < 13; j++) values.Data[7 + j] += t[j];
                    break;
                case 4 or 5 or 6:
                    for (int j = 0; j < 7; j++) values.Data[20 + j] += t[7 + j];
                    break;
            }
        }
        var state = Project("panel.state", Cat(board, bosses));
        var status = Linear("panel.public", Log(Cat(counts, values, tf.First)));
        var condition = Silu(Project("panel.condition", Add(state, status)));
        var x = Norm("panel.norm", Add(Project("panel.play", full), Linear("panel.numbers", amounts)));
        var relative = Relative(x);
        var scaled = New(x.Rows, D);
        for (int i = 0; i < x.Rows; i++)
            for (int j = 0; j < D; j++)
                scaled.Row(i)[j] = relative.Row(i)[j] * condition.Data[j] + condition.Data[D + j];
        var y = Norm("panel.merge.2", Silu(Linear("panel.merge.0", Cat(x, relative, scaled))));
        Residual(logits, Score("panel.score", y, head), 6);
    }

    private void Joint(Frame f, Mat identity, Mat raw, Mat x, Mat global, Mat logTf, Mat full, Mat quantities,
        float[] prior, float[] logits, int head)
    {
        var counters = New(1, 26);
        for (int i = 0; i < f.Tokens; i++)
            if (f.Kind(i) == 15 && f.Zone(i) == 1 && f.Token(i)[0] == 5)
                for (int j = 0; j < 18; j++) counters.Data[j] += f.Token(i)[j];
        var c = counters.Data;
        float[] cut = [c[9] - 5, c[10] - 3, c[10] - 5, c[11] - 10];
        for (int j = 0; j < 18; j++) c[j] = Signed(c[j]);
        for (int j = 0; j < 4; j++)
        {
            c[18 + j] = Math.Clamp(cut[j], -3, 2);
            c[22 + j] = cut[j] >= 0 ? 1 : 0;
        }
        var cond = Norm("joint.condition.2", Project("joint.condition", Cat(global, counters, logTf.First)));
        var opts = Add(Project("joint.options", full), Linear("joint.amounts", Log(Cat(quantities, Gaps(logits, prior)))));
        var cards = Add(Project("joint.entity", Cat(identity, raw, x)), Linear("joint.visible", logTf));
        var all = New(f.Tokens + f.Actions, 128);
        cards.All.CopyTo(all.All);
        opts.All.CopyTo(all.All[cards.All.Length..]);
        for (int b = 0; b < 2; b++) all = Block($"joint.blocks.{b}", all, cond);
        var moves = New(f.Actions, 128);
        all.All[cards.All.Length..].CopyTo(moves.All);
        Residual(logits, Score("joint.score", Norm("joint.norm", moves), head), 8);
    }
}
