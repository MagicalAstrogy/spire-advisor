using static SpireAdvisor.Forestcraft.Policy.RuneCombat;

namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RuneFeatures
{
    private readonly float[][] _meta;
    internal RuneFeatures(float[] descriptors) => _meta = descriptors.Chunk(16).ToArray();

    internal float[] Encode(Frame f)
    {
        int m = f.Actions;
        var ti = f.TI.Chunk(5).ToArray();
        var tf = f.TF.Chunk(30).ToArray();
        var ci = f.CI.Chunk(5).ToArray();
        var cf = f.CF.Chunk(20).ToArray();
        var rows = Rows<float>(m, 17);
        int status = reflection(f.Tokens, m, f.Header, ti, tf, ci, cf, _meta, rows, null);
        if (status != 0) throw new InvalidDataException($"v36 feature error {status}");
        if (f.Header[1] == 1)
        {
            if (m > 1)
            {
                foreach (var r in rows) r[0] *= 1.2f;
                ShopOpening(f, rows);
                Ringing(f, rows);
            }
        }
        else
        {
            Macro(f, rows);
            Protect(f, rows);
            CorrectEventPrior(f, rows);
        }
        var data = new float[m * 17];
        for (int i = 0; i < m; i++) rows[i].CopyTo(data, 17 * i);
        return data;
    }

    // v36 grades: an existing super marker or unchanged tier with the
    // requested enchantment may look like an upgrade to the prior tables.
    // The neural input still includes both card records and all 16 context fields.
    internal static void CorrectEventPrior(Frame f, float[][] rows)
    {
        const int CardSelect = 2, SelectPrompt = 12;
        if (f.Header[11] != 0 || f.Header[1] != CardSelect) return;
        int prompt = -1;
        var supers = new HashSet<int>();
        for (int i = 0; i < f.Tokens; ++i)
        {
            if (f.Kind(i) == Power && f.Id(i) == M_SUPER_EVOLVED) supers.Add(f.Owner(i));
            if (f.Kind(i) != SelectPrompt) continue;
            if (prompt >= 0) return;
            prompt = i;
        }
        if (prompt < 0 || f.Token(prompt)[5] != 1 || f.Token(prompt)[17] != 0) return;
        int enchant = f.Aux(prompt);
        for (int i = 0; i < f.Actions; ++i)
        {
            int from = f.Source(i), to = f.Target(i);
            if (f.Verb(i) != Select || from < 0 || to < 0 ||
                f.Kind(from) != Card || f.Zone(from) != Deck || f.Kind(to) != Card ||
                f.Zone(to) != Preview || f.Id(from) != f.Id(to)) continue;
            bool existing = supers.Contains(from) && supers.Contains(to);
            bool sameTier = enchant > 0 && f.Aux(to) == enchant && f.Token(to)[3] == f.Token(from)[3];
            if (existing || sameTier) rows[i][Score] = 0;
        }
    }

    // v31: Arcane Item Shop on a boss opening.
    private static void ShopOpening(Frame f, float[][] rows)
    {
        if (f.Header[6] != 2 || f.Header[11] == 0 || f.TF[14] != 3 || f.TF[9] > 6) return;
        int end = -1, copies = 0;
        bool free = false, active = false, canPlay = false, evolve = false;
        bool Shop(int i) => f.Source(i) >= 0 && f.Id(f.Source(i)) == C_ARCANE_ITEM_SHOP && f.Zone(f.Source(i)) == Hand;
        bool Free(int i) => f.Verb(i) == Play && f.Token(f.Source(i))[0] <= f.Action(i)[12];
        for (int i = 0; i < f.Actions; i++)
        {
            if (f.Action(i)[14] > 0) return;
            if (f.Verb(i) == End) { if (end >= 0) return; end = i; }
            if (!Shop(i)) continue;
            canPlay |= f.Verb(i) == Play;
            free |= Free(i);
            evolve |= f.Verb(i) == Evolve && f.Token(f.Source(i))[9] > 0;
        }
        if (end < 0) return;
        for (int i = 0; i < f.Tokens; i++)
        {
            if (f.Kind(i) == Power && f.Id(i) == X_ARCANE_ITEM_SHOP_POWER && f.Zone(i) == Ally && f.Token(i)[0] > 0) active = true;
            if (f.Kind(i) == Card && f.Id(i) == C_ARCANE_ITEM_SHOP && f.Zone(i) is 3 or 4 or 5 or 16 or 17 or 18) copies++;
        }
        int hp = f.Header[8], hurt = (int)f.Action(end)[10];
        for (int i = 0; i < f.Actions; i++)
        {
            if (!Shop(i)) continue;
            if (free)
            {
                if (Free(i)) rows[i][0] = Math.Max(rows[i][0], 86);
                continue;
            }
            if (active || hp <= hurt + 3) return;
            var source = f.Token(f.Source(i));
            if (f.TF[9] < 5 && copies == 1 && (hurt > 8 || !canPlay) && source[9] > 0 && f.Verb(i) == (evolve ? Evolve : Super))
                rows[i][0] = Math.Max(rows[i][0], evolve ? 66 : 49);
            if (f.Verb(i) == Play && (hurt <= 8 || f.TF[6] - source[0] + f.Action(i)[12] >= 1 && hurt <= 19 && hp >= hurt + 15))
                rows[i][0] = Math.Max(rows[i][0], 65);
        }
    }

    private static void Ringing(Frame f, float[][] rows)
    {
        const int power = 1469, mark = 23;
        if (f.Actions < 3 || f.Header[11] == 0) return;
        bool active = false;
        var tagged = new HashSet<int>();
        for (int i = 0; i < f.Tokens; i++)
        {
            if (f.Kind(i) != Power) continue;
            if (f.Zone(i) == Enemy && f.Id(i) == B_THORNS_POWER) return;
            if (f.Zone(i) == Ally && f.Id(i) == power) active = true;
            if (f.Zone(i) == Hand && f.Id(i) == mark) tagged.Add(f.Owner(i));
        }
        if (!active) return;
        int end = -1;
        var plays = new List<int>();
        for (int i = 0; i < f.Actions; i++)
        {
            if (f.Verb(i) == End) { if (end >= 0) return; end = i; }
            if (f.Verb(i) != Play) continue;
            if (f.Action(i)[14] != 0 || f.Source(i) < 0 || !tagged.Contains(f.Source(i)) || f.Zone(f.Source(i)) != Hand) return;
            plays.Add(i);
        }
        if (end < 0 || plays.Count < 2) return;
        float Effect(int i)
        {
            var a = f.Action(i);
            return 1.26f * Math.Clamp(f.Action(end)[10] - a[10], -12, 35) + .5f * Math.Clamp(a[6], 0, 75)
                + 7 * Math.Clamp(a[7], 0, 1) - (a[10] >= f.Header[8] ? 18 : 0);
        }
        float top = plays.Max(Effect);
        if (top - plays.Min(Effect) < 4) return;
        float anchor = plays.Max(i => rows[i][0]);
        foreach (int i in plays)
            rows[i][0] = anchor + .28f * Math.Max(-54, rows[i][0] - anchor) + 1.45f * Math.Max(-44, Effect(i) - top);
    }

    private void Protect(Frame f, float[][] rows)
    {
        if (f.Header[1] != 2 || f.Actions < 2 || f.Header[11] == 0 || f.TF[14] >= 2) return;
        int prompts = 0, live = -1;
        for (int i = 0; i < f.Tokens; i++)
        {
            int id = f.Id(i);
            if (f.Kind(i) == 12) { if (id != C_METAMORPHOSIS_OF_THE_DAWNBLOSSOM) return; prompts++; }
            if (f.Kind(i) == Power && f.Zone(i) == Ally &&
                id is B_PANACHE_POWER or X_ARCANE_ITEM_SHOP_POWER or X_YUKISHIMA_MASTER_BIOGRAPHER_POWER) return;
            if (f.Kind(i) != Card || f.Zone(i) is not (3 or 4 or 5 or 16 or 17 or 18) ||
                id == C_MR_BERTRAND_SCHOOL_MAGUS || f.Token(i)[9] != 0 || f.Token(i)[11] != 0) continue;
            if (f.Token(i)[5] > 0 || _meta[id][Attack] != 0 ||
                id is C_HUMANE_LOVE or C_MYSTERIAN_KNOWLEDGE or C_MAGIC_MISSILE or C_ARCANE_ITEM_SHOP)
            {
                if (live >= 0) return;
                live = i;
            }
        }
        if (prompts != 1 || live < 0 || f.Id(live) is not (C_DORO_STRIKE or C_BLAZE_DESTROYER)) return;
        List<int> vulnerable = [], harmless = [];
        for (int i = 0; i < f.Actions; i++)
        {
            int s = f.Source(i);
            if (f.Verb(i) != Select || s < 0 || f.Zone(s) != Hand) continue;
            if (s == live) vulnerable.Add(i);
            else if (_meta[f.Id(s)][Status] != 0 || _meta[f.Id(s)][Curse] != 0) harmless.Add(i);
        }
        if (vulnerable.Count == 0 || harmless.Count == 0) return;
        foreach (int i in vulnerable) rows[i][0] = Math.Min(-52, rows[i][0]);
        foreach (int i in harmless) rows[i][0] = Math.Max(41, rows[i][0]);
    }
}
