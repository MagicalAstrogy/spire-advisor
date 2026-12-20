using static SpireAdvisor.Forestcraft.Policy.RuneTables;

namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RuneFeatures
{
    private void Macro(Frame f, float[][] rows) => new RuneMacro(f, _meta, rows).Apply();
}

// v35's out-of-combat prior and the card prompts that interrupt combat. A fresh
// instance holds only one public frame, never a future draw, seed or mutable game object.
internal sealed partial class RuneMacro
{
    private const string Strike = "DORO_STRIKE", Defend = "DORO_DEFENSE", Blaze = "BLAZE_DESTROYER",
        Rite = "MYSTERIAN_KNOWLEDGE", Tutor = "ELIMINATION_UNLEASHED", Wise = "O_LHYNKAL_THE_FOOL",
        Doom = "LHYNKAL_WANDERING_FOOL", Party = "MYSTERIAN_PARTY", Maid = "HANNA_MYSTERIAN_MAID",
        Circle = "MYSTERIAN_CIRCLE", Bell = "BELL_WITCH", Foresight = "FORESIGHT", Rain = "ITS_RAINING_BLADES",
        Bertrand = "MR_BERTRAND_SCHOOL_MAGUS", Transform = "METAMORPHOSIS_OF_THE_DAWNBLOSSOM",
        Subject = "OBSESSED_TEST_SUBJECT", LastSephie = "SEPHIE_DEPRAVED_CONVICT", Seal = "SEAL_OF_GOLD";
    private static readonly string[] Keys = ReadVocab();
    private static readonly string[] Names = Keys.Select(key =>
        key[(key.IndexOf('.') + 1)..].Replace("SHADOWVERSEBYDMOD_CARD_", "").Replace("SHADOWVERSEBYDMOD_RELIC_", "")).ToArray();
    private static string[] ReadVocab()
    {
        using var stream = typeof(RuneMacro).Assembly.GetManifestResourceStream("Runecraft.vocab.txt")
            ?? throw new InvalidDataException("Missing Runecraft vocabulary");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private readonly Frame f;
    private readonly int act, floor, hp, maxHp, gold, kind, missing;
    private readonly bool combat, shop;
    private readonly float[][] meta, rows;
    private readonly double[] score;
    private readonly Dictionary<string, int> cards = new(), items = new();
    private readonly HashSet<int> supers = [];
    private readonly HashSet<string> plain = [];
    private readonly int active, raw, seals, tributes, size;
    private readonly bool proof;
    private double Health => (double)hp / Math.Max(1, maxHp);
    private int Paid => D(HUMANE) + D(ENAMORED);
    private int Free => D(DEVOTED) + D(OBSESSIVE);
    private bool Multiple => !combat && f.Actions > 1;
    private bool Need(int bit) => !proof && (seals & bit) == 0;
    private bool Has(string name) => items.ContainsKey(name);
    private int D(string name) => cards.GetValueOrDefault(name);
    private int Count(IEnumerable<string> group) => group.Sum(D);
    private int Count(params string[] group) => group.Sum(D);
    private int Id(int i) => i < 0 ? 0 : f.Id(i);
    private string Name(int row) => Names[Id(row)];
    private string Key(int row) => Keys[Id(row)];
    private string Aux(int row) => row >= 0 && f.Aux(row) >= 0 ? Keys[f.Aux(row)] : Keys[0];
    private IEnumerable<int> Tokens => Enumerable.Range(0, f.Tokens);
    private IEnumerable<int> Actions => Enumerable.Range(0, f.Actions);
    private IEnumerable<int> Verb(int verb) => Actions.Where(i => f.Verb(i) == verb);
    private static int B(bool x) => x ? 1 : 0;

    internal RuneMacro(Frame frame, float[][] descriptors, float[][] data)
    {
        f = frame; rows = data; meta = descriptors;
        var h = f.Header;
        kind = h[1]; act = h[6]; floor = h[7]; hp = h[8]; maxHp = h[9]; gold = h[10];
        combat = h[11] != 0; shop = kind == 8; missing = maxHp - hp;
        score = data.Select(r => (double)r[0]).ToArray();
        foreach (int i in Tokens)
        {
            if (f.Id(i) == 4830) supers.Add(f.Owner(i));
            if (f.Kind(i) != 5 || f.Zone(i) != 1) continue;
            items[Name(i)] = (int)f.Token(i)[0];
            if (Name(i) == "BEELZEBUB_TRIBUTE_CASKET")
            {
                tributes = (int)f.Token(i)[10];
                seals = (int)f.Token(i)[11];
            }
            if (Name(i) == "BEELZEBUB_TOWER_PROOF") proof = true;
        }
        if (Has("BEELZEBUB_TRIBUTE_CASKET")) proof = false;
        foreach (int i in Tokens)
        {
            if (f.Kind(i) != 4 || f.Zone(i) != 7) continue;
            var name = Name(i); var x = f.Token(i);
            cards[name] = D(name) + 1;
            size++;
            if (x[3] == 0)
            {
                plain.Add(name);
                if (name == ADVENT) raw++;
            }
            if (x[11] != 0 || x[9] != 0 || meta[Id(i)][5] != 0 || Has("GHOST_SEED") && name is Strike or Defend) continue;
            active++;
        }
    }

    internal void Apply()
    {
        foreach (int i in Actions)
        {
            if (f.Verb(i) == 4) score[i] = kind is 3 or 8 or 11 ? -8 : -5.5;
            if (f.Verb(i) == 3)
            {
                if (Name(f.Source(i)) == "BLOOD_POTION") score[i] = hp <= .79 * maxHp ? 14 : -10;
                if (Name(f.Source(i)) == "FRUIT_JUICE") score[i] = 16;
            }
        }
        switch (kind)
        {
            case 2: Selection(); break;
            case 3 or 8: Offers(); break;
            case 5:
                bool board = false;
                foreach (int i in Verb(10))
                {
                    score[i] += 5.2;
                    int s = f.Source(i);
                    board |= s >= 0 && f.Kind(s) == 5 && f.Zone(s) == 8 && Name(s) == "BEELZEBUB_BOARD_PIECE";
                }
                if (board && f.Actions > 1) foreach (int i in Verb(11)) score[i] = -84;
                break;
            case 6 or 7 or 9: Rooms(); break;
            case 11: Route(); break;
        }
        for (int i = 0; i < score.Length; i++) rows[i][0] = (float)score[i];
    }

    private double Term(Dictionary<int, double[]> fit, int id, bool repeated = false, double? weight = null)
    {
        if (!fit.TryGetValue(id, out var data)) return 0;
        int a = Math.Clamp(act, 0, 2);
        double w = weight ?? (a == 0 ? .46 : a == 1 ? .55 : 1);
        return (w * data[1 + a] + (1 - w) * data[3] + (repeated ? data[4] : 0)) *
            Math.Min(1, data[0] / (fit == FitCard ? 1500 : 850));
    }
}
