using static SpireAdvisor.Forestcraft.Policy.Kernels;

namespace SpireAdvisor.Forestcraft.Policy;

/// <summary>Single-observation equivalent of features.collate_ragged and the embedding stages of model.py.</summary>
internal sealed class Features
{
    internal const int Width = 256;
    private const int D = Width;
    private const int Global = 1, Creature = 2, Power = 3, Card = 4, Relic = 5, Orb = 7, MapNode = 8,
        Option = 9, Move = 10, SphereCell = 11, Route = 14, CombatStat = 15, Encounter = 16;
    private readonly float[] _ids, _aux, _kind, _zone, _content, _decisions, _modes;
    private readonly float[] _encounters, _featureBias, _v29Bias, _gain;
    private readonly int[] _encounterIds;
    private readonly int _stride;
    private readonly float[] _tokenColumns, _globalColumns, _public, _rules;
    private readonly int[] _ruleIndex;
    private const int SelectedCard = 13, Enemy = 2, SuperEvolved = 4830;
    internal readonly float[] ReturnGate, BridgeGate, ShopGate;

    internal Features(Weights w)
    {
        _ids = w.Take("id_emb.weight", Weights.Slots, D);
        _aux = w.Take("aux_emb.weight", Weights.Slots, D);
        _content = w.Take("content", Weights.Slots, D);
        _kind = w.Take("kind_emb.weight", 16, D);
        _zone = w.Take("zone_emb.weight", 19, D);
        _decisions = w.Take("dec_emb.weight", 16, D);
        _modes = w.Take("mode_emb.weight", 4, D);
        _encounterIds = w.EncounterIndices;
        _stride = w.EncounterStride;
        _encounters = w.Take("encounters", 7, _stride, D);
        _featureBias = w.Take("feat.bias", D);
        _v29Bias = w.Take("feat_v29.bias", D);
        _gain = w.Take("gain_gate", D);
        ReturnGate = w.Take("ret_gate", D);
        BridgeGate = w.Take("bridge_gate", D);
        ShopGate = w.Take("shop_gate", D);

        _public = Columns(w, "feat_v29", 128);
        _tokenColumns = MakeTokenColumns(w);
        _ruleIndex = Array.ConvertAll(w.Take("rule_indices", Weights.Slots, 4), x =>
            x >= 0 && x < w.RuleRows && x == (int)x ? (int)x : throw new InvalidDataException("Invalid C40 rule index"));
        _rules = ProjectRules(w);
        _globalColumns = [.. Columns(w, "hist_lin", 3), .. Columns(w, "stage_lin", 2),
            .. Columns(w, "draw_lin", 2), .. Columns(w, "shop_lin", 2),
            .. Columns(w, "v18_lin", 2), .. Columns(w, "v19_lin", 2)];
    }

    private static float[] Columns(Weights w, string name, int n)
    {
        var weights = w.Take(name + ".weight", D, n);
        var columns = new float[n * D];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < D; j++) columns[i * D + j] = weights[j * n + i];
        return columns;
    }

    // The split_v* functions are disjoint linear projections. Resolve each input column
    // at load time. Row 17 is the player-specific creature projection (flag in column 5).
    private static float[] MakeTokenColumns(Weights w)
    {
        float[] main = Columns(w, "feat", 16), tail = Columns(w, "feat_x", 4), creature = Columns(w, "feat_c", 4);
        float[] f11 = Columns(w, "feat_v11", 20), f13 = Columns(w, "feat_v13", 20), f14 = Columns(w, "feat_v14", 20),
            f15 = Columns(w, "feat_v15", 20), f16 = Columns(w, "feat_v16", 3), order = Columns(w, "pw_order", 1),
            f18 = Columns(w, "map_v18", 3), f19 = Columns(w, "feat_v19", 8), f27 = Columns(w, "feat_v27", 2);
        var result = new float[18 * Frame.TokenFeatures * D];
        for (int row = 0; row < 18; row++)
        {
            int k = row == 17 ? Creature : row;
            for (int i = 0; i < Frame.TokenFeatures; i++)
            {
                (float[]? src, int col) = (k, i) switch
                {
                    (_, >= 22) => (null, 0),
                    (_, >= 20) => (f27, i - 20),
                    (Orb, 3) or (SphereCell, >= 16) or (Power, >= 4 and <= 6) => (f15, i),
                    (Option, >= 12 and <= 14) => (f16, i - 12),
                    (Option, 15) => (null, 0),
                    (Power, 7) => (order, 0),
                    (MapNode, >= 16 and <= 18) => (f18, i - 16),
                    (Option, >= 8 and <= 11) => (f19, i - 8),
                    (Option, >= 16) => (f19, i - 12),
                    (Relic, >= 3 and <= 7) or (CombatStat, 19) => (f14, i),
                    (CombatStat, >= 13) or (Route, >= 16) or (Power, 3) => (f13, i),
                    (Power, 2) or (Move, >= 14 and <= 17) or (CombatStat, _) => (f11, i),
                    (Creature, >= 18) when row == 17 => (f11, i),
                    (Creature, >= 16) => (creature, i - 16),
                    (_, >= 16) => (tail, i - 16),
                    _ => (main, i)
                };
                if (src != null) Row(src, col).CopyTo(Row(result, row * Frame.TokenFeatures + i));
            }
        }
        return result;
    }

    internal static Span<float> Row(float[] data, int index) => data.AsSpan(index * D, D);
    private static int Clamp(int id) => Math.Clamp(id, 0, Weights.Slots - 1);
    private static float Squash(float f) => MathF.CopySign((float)Math.Log(1.0 + Math.Min(1e4, Math.Abs((double)f))), f);

    // -1 core, -2 attached power/stat, -3 move, -4 encounter. Other rows pool by pile.
    internal static int Role(Frame f, int i) => (f.Kind(i), f.Zone(i)) switch
    {
        (Card, >= 4 and <= 7) => f.Zone(i) - 4,
        (Relic, 1) => 4,
        (Power or CombatStat, _) => -2,
        (Move, _) => -3,
        (Encounter, _) => -4,
        _ => -1
    };

    // The 50 static features are signed rule changes, not log-scaled counts.
    // Only the four states of each card are needed. Project unique patterns once.
    private float[] ProjectRules(Weights w)
    {
        var table = w.Take("rule_facts", w.RuleRows, 50);
        var output = new float[w.RuleRows * D];
        for (int r = 0; r < w.RuleRows; r++)
        {
            for (int j = 0; j < 50; j++)
            {
                int col = j switch { < 2 => 6 + j, < 10 => 48 + j - 2, < 18 => 64 + j - 10,
                    < 34 => 88 + j - 18, _ => 112 + j - 34 };
                float fact = table[r * 50 + j];
                if (fact != 0) ScaleAdd(Row(output, r), Row(_public, col), fact);
            }
        }
        return output;
    }

    internal static void MarkSuperEvolved(Frame f, Span<bool> flags)
    {
        flags.Clear();
        for (int i = 0; i < f.Tokens; i++)
            if (f.Kind(i) == Power && f.Id(i) == SuperEvolved && f.Owner(i) >= 0)
                flags[f.Owner(i)] = true;
    }

    // Equivalent to model._public31. Enemy cards keep their own block. Only
    // player card tokens can consume the signed tag and per-copy upgrade state.
    private void PublicFeatures(Frame f, int i, bool super, Span<float> dst)
    {
        var tf = f.Token(i);
        var tail = tf[22..];
        int kind = f.Kind(i);
        if (kind is Card or SelectedCard && f.Zone(i) != Enemy)
        {
            int state = (tf[3] > 0 ? 1 : 0) + (super ? 2 : 0);
            Add(dst, Row(_rules, _ruleIndex[4 * Clamp(f.Id(i)) + state]));
            float tag = Squash(tail[0]);
            if (tag < -.90f)
            {
                Project(dst, _public, tail[1..], 41);
                if (tag < -1.24f) Project(dst, _public, tail[6..], 110);
            }
            else if (tag < 0)
            {
                Project(dst, _public, tail[..6]);
                Project(dst, _public, tail[6..], 110);
            }
            else Project(dst, _public, tail, 104);
        }
        else if (kind is >= 1 and <= 5 or 7 or 9 or 10 or 13)
            Project(dst, _public, tail, kind * 8);
    }

    internal void Embed(Frame f, int i, bool super, Span<float> dst)
    {
        int kind = f.Kind(i), id = Clamp(f.Id(i)), aux = Clamp(f.Aux(i));
        var features = f.Token(i);
        if (kind == CombatStat)
            Row(_kind, kind).CopyTo(dst);
        else
        {
            Row(_ids, id).CopyTo(dst);
            Add(dst, Row(_aux, aux));
            Add(dst, Row(_kind, Math.Min(15, kind)));
            Add(dst, Row(_zone, f.Zone(i)));
            Add(dst, _featureBias);
            Span<float> prior = stackalloc float[D];
            Row(_content, id).CopyTo(prior);
            Add(prior, Row(_content, aux));
            Add(dst, prior);
        }
        int row = kind == Creature && features[5] > 0 ? 17 : kind;
        Project(dst, _tokenColumns, features[..22], row * Frame.TokenFeatures);
        PublicFeatures(f, i, super, dst);
        Add(dst, _v29Bias);
        if (kind == Option && features[15] > 0)
        {
            var gain = Row(_aux, Clamp((int)MathF.Round(features[15])));
            for (int j = 0; j < D; j++) dst[j] += gain[j] * _gain[j];
        }
        if (kind == Global) AddGlobal(f.Header, dst);
    }

    private Span<float> EncounterRow(int table, int id) => Row(_encounters, table * _stride + _encounterIds[Clamp(id)]);

    private void AddGlobal(int[] h, Span<float> dst)
    {
        Span<float> extra = stackalloc float[D];
        EncounterRow(0, h[16]).CopyTo(extra);
        Add(extra, EncounterRow(0, h[17]));
        Add(extra, EncounterRow(1, h[17]));
        for (int i = 0; i < 3; i++) ScaleAdd(extra, Row(_globalColumns, i), Squash(h[18 + i]));
        Add(extra, EncounterRow(2, h[21]));
        Add(extra, EncounterRow(3, h[22]));
        ReadOnlySpan<float> values = [h[24], h[25], h[26], h[11] > 0 ? h[27] / 10f : 0,
            h[28] / 5f, h[29] / 300f, h[30] / 3f, h[31] / 10f, h[32] / 10f, h[33] / 10f];
        for (int i = 0; i < values.Length; i++) ScaleAdd(extra, Row(_globalColumns, i + 3), values[i]);
        Add(dst, extra);
    }

    internal void AddEncounter(Frame f, int i, Span<float> global)
    {
        var tf = f.Token(i);
        Span<float> extra = stackalloc float[D];
        extra.Clear();
        for (int j = 0; j < 3; j++) ScaleAdd(extra, EncounterRow(4 + j, f.Id(i)), Squash(tf[5 - j]));
        Add(global, extra);
    }

    internal void AddDecision(Span<float> mean, Frame f)
    {
        Add(mean, Row(_decisions, f.Header[1]));
        Add(mean, Row(_modes, 1)); // MODE_RUN even inside combat
    }

    private static void Project(Span<float> dst, float[] cols, ReadOnlySpan<float> values, int first = 0)
    {
        for (int j = 0; j < values.Length; j++)
            if (values[j] != 0) ScaleAdd(dst, Row(cols, first + j), Squash(values[j]));
    }

    internal sealed class Actions
    {
        private readonly float[] _actions, _keys, _candBias, _cand29Bias, _public;
        private readonly float[] _basic, _tail, _buy, _dig, _v19, _v26, _v29, _selection;

        internal Actions(Weights w, Features encoder)
        {
            _public = encoder._public;
            _actions = w.Take("act_emb.weight", 32, D);
            _keys = w.Take("cand_id_emb.weight", Weights.Slots, D);
            _candBias = w.Take("cand_feat.bias", D);
            _cand29Bias = w.Take("cand_v29.bias", D);
            _basic = Columns(w, "cand_feat", 4);
            _tail = Columns(w, "cand_feat_x", 4);
            _buy = Columns(w, "cand_feat_v16", 4);
            _dig = Columns(w, "cand_feat_v15", 4);
            _v19 = Columns(w, "cand_v19", 4);
            _v26 = Columns(w, "cand_v26", 2);
            _v29 = Columns(w, "cand_v29", 12);
            _selection = Columns(w, "selection35", 18);
        }

        internal void Candidate(Frame f, int i, Span<float> dst, ReadOnlySpan<float> ha, ReadOnlySpan<float> hb)
        {
            var cf = f.Action(i);
            int verb = f.Verb(i);
            Row(_actions, verb).CopyTo(dst);
            Add(dst, Row(_keys, Clamp(f.Key(i))));
            Add(dst, _candBias);
            int tag = verb == 5 ? f.Purpose(i) : 0;
            bool selection = tag is >= 1 and <= 3;
            if (!selection)
            {
                // _cost_boost32 uses feat_v29 columns 83..85 for play/select.
                if (verb is 2 or 5) Project(dst, _public, cf[..3], 83);
                else Project(dst, _basic, cf[..4]);
                Project(dst, verb switch { 14 => _buy, 18 => _dig, _ => _tail }, cf[4..8]);
                Project(dst, _v19, cf[8..12]);
                Project(dst, _v26, cf[12..14]);
            }
            Add(dst, _cand29Bias);
            Project(dst, _v29, cf[14..], f.Macro ? 6 : 0);
            if (!selection) return;

            // _selection35 uses the raw one-hot purpose and squashed comparison
            // columns. Only enchantments have a preview to compare with the source.
            Span<float> signal = stackalloc float[D];
            Row(_selection, tag - 1).CopyTo(signal);
            if (tag == 1) Project(signal, _selection, cf[..14], 3);
            var interaction = Row(_selection, 17);
            for (int j = 0; j < D; j++)
            {
                float target = MathF.Tanh(ha[j]);
                float extra = signal[j] * (1 + target);
                if (tag == 1) extra += target * MathF.Tanh(hb[j] - ha[j]) * interaction[j];
                dst[j] += extra;
            }
        }
    }
}
