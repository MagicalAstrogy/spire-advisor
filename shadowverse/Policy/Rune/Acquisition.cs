using static SpireAdvisor.Forestcraft.Policy.RuneTables;

namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RuneMacro
{
    // Active v35 path: method -> muster -> bazaar -> cadence -> boutique.
    private double Course(double previous, int type, string q, int n, int u, double price)
    {
        if (type != 4 || n != 0) return previous;
        double? x = q switch
        {
            SEPHIE => 92 + 5 * u + 7 * B(Anchor == 0),
            HUMANE => 97 + 6 * u,
            BREW => 81 + 6 * u + 7 * B(Anchor != 0 && D(HUMANE) > 0),
            GUILD => 72 + 6 * u,
            WARD => 71 + 5 * u,
            SCHOLAR => 82 + 4 * u + 4 * B(D(HUMANE) > 0),
            ENAMORED when Anchor == 0 => 87 + 5 * u,
            _ => null
        };
        if (!x.HasValue) return previous;
        if (shop)
        {
            x -= 3 + price / 18;
            if (Currency && gold - price < 100) x -= gold - price < 68 ? 91 : 48;
        }
        return x.Value;
    }

    private double Growth(double previous, int type, string q, int n, int u, double price)
    {
        if (type != 4) return previous;
        bool ready = Anchor + Free + act > 0;
        int companion = Count(Maid, POPPY, Rite, GREA, Bertrand);
        double? v = q switch
        {
            Party when n == 0 && (ready || companion > 0) => D(GUILD) == 0 ? 79 : companion >= 2 ? 43 : 17,
            Rain when n == 0 && (ready || D(WARD) > 0) => D(WARD) + companion + act > 0 ? 66 : 44,
            "RAIO_OMEN_OF_TRUTH" when n == 0 && ready => 45 + 13 * u,
            GUILD => n == 0 ? 116 : 81,
            ENAMORED when n == 0 => 97,
            HUMANE when n == 1 => 85,
            ENAMORED when n == 1 && Anchor <= 2 => 57,
            SEPHIE when n == 1 && D(HUMANE) == 0 => 50,
            WARD when n == 0 => 96,
            BREW when n == 1 && u > 0 => 46,
            DEVOTED or OBSESSIVE when Anchor + Free == 0 => 97,
            Maid when Anchor + Free == 0 => 70,
            _ => null
        };
        if (!v.HasValue) return previous;
        if (shop)
        {
            v -= price / 12 + 2;
            if (Currency && gold - price < 100) v -= 96;
            if (!GrowthPrized.Contains(q) && !ready && gold - price < 94) v -= 36;
        }
        return v.Value;
    }

    private double Trading(double previous, string q, int n, int u, double price)
    {
        double money = gold - price;
        if (shop && Currency && money < 100) return previous;
        if (n == 0 && CadenceRare.TryGetValue(q, out var rare))
            return rare - (shop ? price / 12 + 2 + 27 * B(act == 0 && Anchor + Free == 0) : 0);
        if (n >= 2 || n > 0 && q is not ("PANACHE" or "FINESSE" or "PRODUCTION")) return previous;
        bool engine = TradingEngines.TryGetValue(q, out float value);
        if (!engine && !TradingTools.TryGetValue(q, out value)) return previous;
        bool grow = D(BREW) + D(WARD) > 0 || Anchor + Free >= 2;
        double x = value + 8 * u - 17 * n;
        if (act == 0 && Anchor + Free == 0 && q != "PANACHE") x -= 17;
        if (q == "FLASH_OF_STEEL" && D(BREW) > 0) x -= 12;
        if (q == "FINESSE" && D(BREW) > 0) x += 13;
        if (q == "PRODUCTION" && !grow) x -= 15;
        if (shop)
        {
            x -= price / 11 + 2;
            if (floor < 40 && money < 104)
            {
                if (Anchor + Free == 0) x -= 26;
                if (act == 0 && !engine) x -= 19;
            }
            if (act == 2 && engine) x += 5;
        }
        return x;
    }

    private double Enroll(double previous, string q, int n, int u, double price)
    {
        int supplies = Count(LaurelsSupport);
        bool dense = Count(LaurelsEssential) >= 3 || Anchor >= 2;
        bool scale = LaurelsScales.Any(Has);
        bool early = act == 0 && (!Ready || floor < 8);
        double? v = q switch
        {
            HUMANE when n < 3 => (n == 0 ? 126 : n == 1 ? 106 : 63) + u * 7,
            GUILD => n == 0 ? 138 : 101,
            SEPHIE when n == 0 => 118 + 8 * u,
            WARD when n == 0 => 105 + 4 * u,
            BREW when n == 0 => 107 + 7 * u,
            ENAMORED when n == 0 => Anchor == 0 ? 116 : 95,
            ENAMORED when n == 1 && (scale || D(HUMANE) == 0) => 63 + 4 * u,
            ENAMORED when !scale && Anchor >= 3 => -45,
            SCHOLAR when n == 0 => 85 + 8 * u,
            _ => null
        };
        if (LaurelsAuxiliary.Contains(q) && (Ready || !early) && (q != BEWITCH || D(TEACHER) == 0)) v = -65;
        if (LaurelsSupport.Contains(q) && Ready)
        {
            if (q == GREA && !early) v = -65;
            if (n > 0 && (!scale || supplies >= 4)) v = q == Bertrand && n == 1 && supplies <= 4 ? 24 + 7 * u : -54;
            if (supplies >= 5 && !scale) v = -65;
            if (n == 0 && q == Bertrand && supplies <= 3) v = 34 + 5 * u;
        }
        if (LineupsFree.Contains(q) && Ready && dense)
        {
            if (!scale && (Anchor >= 2 || Anchor > 0 && act > 0)) v = -35;
            if (scale && Free >= 3) v = -23;
        }
        return v.HasValue ? v.Value - (shop ? price / 12 + 3 + 130 * B(Currency && gold - price < 100) : 0) : previous;
    }

    private double Trade(double v, int type, string q, double price)
    {
        bool early = act == 0;
        double left = gold - 100 * B(Currency) - price;
        if (type == 5 && LaurelsWindfall.TryGetValue(q, out float windfall))
        {
            v = windfall;
            if (q == "GHOST_SEED" && D(Strike) + D(Defend) < 4) v = 37;
            if (!early && q is "PRAYER_WHEEL" or "ORRERY" or "THE_COURIER" or "MEMBERSHIP_CARD") v -= 44;
            if (q == "MUMMIFIED_HAND" && D(BREW) == 0) v -= 29;
            if (q == "PANTOGRAPH" && act == 2) v += 21;
        }
        if (floor < 40)
        {
            if (q == Removal && (!Ready || left < 170 || D(Strike) == 0)) v -= early ? 45 : 30;
            else if (type == 6 && hp >= 30) v = Math.Min(v, -25);
            else if (type == 4 && !LaurelsKeep.Contains(q) && Ready && left < 147) v -= 32;
            else if (type == 5 && !LaurelsWindfall.ContainsKey(q) && left < 145) v -= 22;
        }
        else if (type == 6 && LaurelsStock.TryGetValue(q, out float stock)) v = Math.Max(v, stock - price / 16);
        return Currency && left < 0 ? Math.Min(v, -64) : v;
    }
}
