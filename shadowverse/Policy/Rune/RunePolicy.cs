namespace SpireAdvisor.Forestcraft.Policy;

/// <summary>Modified SpireNet v36, batch size one, with unmerged legal-action argmax.</summary>
internal sealed partial class RunePolicy : IModelBackend
{
    private const int V = 7066, D = 64, Facts = 192, Tiers = 5, SuperMarker = 4830;
    private static readonly int[] Columns = [6, 7, 8, 9, 10, 11, 12, 13, 18, 19, 20, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33];
    private readonly Mat _ids, _aux, _kinds, _zones, _decisions, _verbs, _traits, _book;
    private readonly float[] _active, _family;
    private readonly int[] _offset;
    private readonly float _scale;
    private readonly RuneFeatures _features;
    public int Version { get; }

    internal RunePolicy(byte[] bytes, string hash)
    {
        var weights = new Weights(bytes, hash, ModelProfile.Rune);
        Version = weights.Version;
        Mat Table(string key, int rows, int width = D) => new(rows, width, weights.Take(key, rows, width));
        _ids = Table("ids.weight", V);
        _aux = Table("aux_ids.weight", V);
        _kinds = Table("kind.weight", 32);
        _zones = Table("zone.weight", 19);
        _decisions = Table("decision.weight", 13);
        _verbs = Table("verb.weight", 26);
        _traits = Table("traits", V, 16);
        _features = new RuneFeatures(weights.Take("descriptors", V, 16));
        _book = Table("book", 7244, Facts);
        _active = weights.Take("active", V * Tiers);
        _family = weights.Take("families", V);
        _offset = weights.Take("book_index", V * Tiers).Select(i =>
            i >= 0 && i < _book.Rows && i == (int)i ? (int)i : throw new InvalidDataException("Bad rule offset")).ToArray();
        float raw = 4 * weights.Take("prior_scale", 1)[0] - 1.2f;
        _scale = 0.4f + (raw > 20 ? raw : (float)Math.Log(1 + Math.Exp(raw))) / 4;
        ReadLayers(weights);
        weights.CheckComplete();
    }

    private static bool Draw(int zone) => zone is 4 or 16 or 17 or 18;
    private static int Group(Frame f) => f.Header[11] != 0 ? 0 : f.Header[1] switch
    {
        3 or 4 or 8 => 1,
        2 or 7 => 2,
        _ => 3
    };
    private static void Validate(Frame f)
    {
        f.Validate();
        if ((uint)f.Header[16] >= V || (uint)f.Header[17] >= V)
            throw new InvalidDataException("Unknown v36 boss ID");
        for (int i = 0; i < f.Tokens; i++)
            if ((uint)f.Id(i) >= V || f.Aux(i) >= V)
                throw new InvalidDataException($"Bad v36 token ID at {i}");
        for (int i = 0; i < f.Actions; i++)
            if ((uint)f.Key(i) >= V) throw new InvalidDataException($"Bad v36 action ID at {i}");
    }

    internal float[] FeaturesFor(Frame frame)
    {
        Validate(frame);
        return _features.Encode(frame);
    }

    public Prediction Evaluate(Frame frame) => Evaluate(frame, FeaturesFor(frame));

    // Exposed to offline parity tests so feature and neural errors can be isolated.
    internal Prediction Evaluate(Frame f, float[] features)
    {
        Validate(f);
        int n = f.Tokens, m = f.Actions;
        if (features.Length != m * 17 || !features.All(float.IsFinite))
            throw new InvalidDataException("Invalid v36 action features");
        _next = 0;
        Mat tf = new(n, 30, f.TF), cf = new(m, 20, f.CF);
        var prior = new float[m];
        var context = New(m, 16);
        for (int i = 0; i < m; i++)
        {
            prior[i] = features[17 * i];
            features.AsSpan(i * 17 + 1, 16).CopyTo(context.Row(i));
        }

        var identity = New(n, D);
        var traits = New(n, 16);
        var input = New(n, D);
        var facts = New(n, Facts);
        var index = new int[n];
        for (int i = 0; i < n; i++)
            if (f.Owner(i) >= 0 && f.Id(i) == SuperMarker) index[f.Owner(i)] = 4;
        for (int i = 0; i < n; i++)
        {
            int id = f.Id(i);
            _ids.Row(id).CopyTo(identity.Row(i));
            _traits.Row(id).CopyTo(traits.Row(i));
            var row = input.Row(i);
            identity.Row(i).CopyTo(row);
            Kernels.Add(row, _aux.Row(Math.Max(0, f.Aux(i))));
            Kernels.Add(row, _kinds.Row(f.Kind(i)));
            Kernels.Add(row, _zones.Row(f.Zone(i)));
            int tier = index[i] == 4 ? 4 : Math.Clamp((int)tf.Row(i)[3], 0, 3);
            index[i] = f.Kind(i) is 4 or 13 ? id * Tiers + tier : 0;
            _book.Row(_offset[index[i]]).CopyTo(facts.Row(i));
        }
        var logTf = Log(tf);
        var source = Add(input, Linear("numbers", logTf), Linear("card_traits", traits), Linear("effects.entity", facts));
        var children = Linear("child", source);
        for (int i = 0; i < n; i++)
            if (f.Owner(i) >= 0) Kernels.Add(source.Row(f.Owner(i)), children.Row(i));

        var hdr = New(1, Columns.Length);
        for (int i = 0; i < Columns.Length; i++) hdr.Data[i] = Signed(f.Header[Columns[i]]);
        var bosses = New(1, D * 2);
        var cond = New(1, D);
        _decisions.Row(f.Header[1]).CopyTo(cond.All);
        Kernels.Add(cond.All, Linear("condition", hdr).All);
        for (int i = 0; i < 2; i++)
        {
            var boss = _ids.Row(f.Header[16 + i]);
            boss.CopyTo(bosses.All[(i * D)..]);
            Kernels.Add(cond.All, boss);
        }
        var x = Norm("out_norm", Block("blocks.1", Block("blocks.0", source, cond), cond));
        Mat links = Gather(f, x), direct = Gather(f, tf), symbols = Gather(f, identity);
        var actionInput = New(m, D);
        for (int i = 0; i < m; i++)
        {
            _verbs.Row(f.Verb(i)).CopyTo(actionInput.Row(i));
            Kernels.Add(actionInput.Row(i), _ids.Row(f.Key(i)));
        }
        var actions = Add(actionInput, Linear("candidate", Log(cf)), Linear("act_refs", links),
            Linear("act_ctx", x.First), Linear("action_interactions", Log(context)));
        var learned = Score("act_score.1.2", Gelu(Linear("act_score.1.0", Normalize(actions))));
        float center = learned.Sum() / m;
        var logits = new float[m];
        for (int i = 0; i < m; i++)
        {
            float delta = learned[i] - center;
            learned[i] = f.Header[1] == 1 ? 4 * MathF.Tanh(0.095f * delta) : 3.25f * MathF.Tanh(0.084f * delta);
            logits[i] = learned[i] + _scale * prior[i];
        }

        var pointers = Cat(actions, links);
        var full = Cat(pointers, symbols);
        var global = Cat(x.First, cond);
        var quantities = Cat(cf, context, direct);
        var amounts = Log(quantities);
        int head = f.Header[11] != 0 ? 0 : 1;
        Alternatives(global, pointers, quantities, prior, learned, logits);
        Relations(f, global, source, x, actions, links, Cat(cf, context), prior, logits, head);
        if (f.Header[1] is 3 or 8)
        {
            float width = f.Header[1] == 3 ? 1.65f : 2.70f, best = logits.Max();
            for (int i = 0; i < m; i++) logits[i] = width * MathF.Asinh((logits[i] - best) / width);
        }
        Loadout(f, source, global, pointers, quantities, prior, logits);
        var combined = Add(identity, x);
        Encounter(f, global, bosses, combined, pointers, quantities, prior, logits, head);
        Panel(f, tf, bosses, combined, full, amounts, logits, head);
        Joint(f, identity, source, x, global, logTf, full, quantities, prior, logits, head);
        Adjust(f, index, logits);
        Effects(f, index, facts, global, pointers, amounts, logits);
        return Prediction.Argmax(logits);
    }

    private Mat Gather(Frame f, Mat x)
    {
        var y = New(f.Actions, 2 * x.Width);
        for (int i = 0; i < f.Actions; i++)
        {
            if (f.Source(i) >= 0) x.Row(f.Source(i)).CopyTo(y.Row(i));
            if (f.Target(i) >= 0) x.Row(f.Target(i)).CopyTo(y.Row(i)[x.Width..]);
        }
        return y;
    }
}
