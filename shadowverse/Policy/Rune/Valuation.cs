using static SpireAdvisor.Forestcraft.Policy.RuneTables;

namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RuneMacro
{
    // Retain the order of the v35 profile's "hiring", "reserve" and "glyph" passes.
    private double Hiring(double value, int type, string q, int c, int u, double price)
    {
        bool live = Sources > 0, ready = act > 0;
        int many = B(active >= 14 && live);
        bool boosters = ValuationScaling.Any(Has) || Has("BRILLIANT_SCARF");
        int wanted = B(Need(4) && Count(POPPY, Rite, Bell, Maid) < 2);
        if (type == 4)
        {
            double? x = q switch
            {
                GUILD => 65 - 16 * Math.Min(c, 2) + u * 4,
                HUMANE => 51 + 4 * u + 6 * B(Paid == 0) - 8 * Math.Max(0, Paid - 2),
                ENAMORED => 44 + 5 * u + 8 * B(Paid == 0) - 8 * Math.Max(0, Paid - 2),
                SEPHIE => 53 + 6 * u - 44 * c + 3 * B(Paid > 0),
                WARD => 48 + 5 * u - 76 * c - 12 * B(act == 0 && !live),
                BREW => c == 0 ? 40 + 6 * u - 7 * B(act == 0 && !live) : c >= 2 ? -20 : 6 + 6 * u + 6 * B(Free >= 2) - 8 * many,
                SCHOLAR => c == 0 ? 43 + 4 * u : 8 + 3 * u - 6 * many - 25 * B(c > 1),
                POPPY when ready || c == 0 && live => c == 0 ? 29 + 6 * u + 7 * wanted : 1 + 4 * u + 4 * B(Need(4)) - 12 * B(c >= 2),
                Party when ready || live => c == 0 ? 30 + 6 * u - 6 * B(D(GUILD) > 0) : 7 + 4 * u - 12 * B(c >= 2),
                Rite when ready => 12 + 4 * wanted + 3 * u - 7 * c,
                DEVOTED when ready => !live ? 36 + 7 * B(boosters) : Math.Max(boosters && Free < 2 ? 22 : -1000, 19 + 9 * B(boosters) - 12 * c - 14 * B(Paid >= 2) - 9 * B(act == 2)),
                OBSESSIVE when ready => !live ? 36 + 6 * B(boosters) : 22 + 8 * B(boosters) + 3 * u - 10 * c - 6 * many,
                Doom when ready => -22,
                Wise when ready => 14 + 3 * B(Need(4)) - 25 * c,
                BEWITCH when ready => 6 + 8 * B(Need(2)) + 4 * u - 20 * c,
                Tutor when ready => 3 + 9 * B(Need(2)) + 6 * u - 20 * c,
                _ => null
            };
            if (ready && DeckStudyExtras.Contains(q))
            {
                x = q switch
                {
                    Maid => 8 + 6 * wanted + 5 * u - 12 * c,
                    Bertrand => 8 + 2 * u - 9 * c,
                    GREA => 10 + 6 * u + 5 * B((seals & 1) == 0) - 17 * c,
                    Bell => 6 + 8 * wanted + 4 * B(boosters) - 11 * c,
                    _ => 5 + 3 * u - 12 * c
                };
                x += 5 * B(!live) - 4 * many - 5 * B(act == 2);
            }
            if (x.HasValue) value = x.Value - (shop ? 3 + price / 20 : 0);
        }
        else if (q == Removal && ready && !Has("GHOST_SEED") && live && D(Defend) + D(Strike) > 0) value = many > 0 ? 24 : 18;
        else if (shop && type == 5 && q is "KUNAI" or "SHURIKEN" or "NUNCHAKU" or "PANTOGRAPH" or "KUSARIGAMA")
            value = Math.Max(value, q is "KUNAI" or "SHURIKEN" ? 72 : 59);
        if (shop && Currency && gold - price < 80) value = Math.Min(value, gold - price < 55 ? -14 : 6);
        return value;
    }

    private double Valuation(double value, int type, string q, int id, int c, int u, double price)
    {
        bool early = act == 0, late = act == 2, need = Anchor + Free == 0, scaling = ValuationScaling.Any(Has);
        bool live = Anchor > 0 || Free >= 2, thin = live && (Paid >= 1 || act > 0 || Free >= 2);
        bool want = Need(4) && Count(Maid, POPPY, Rite) == 0;
        double budget = gold - price;
        double? x = null;
        if (type == 4)
        {
            if (FitCard.TryGetValue(id, out var fit) && fit[0] >= 1300)
            {
                double v = Term(FitCard, id, c > 0, thin && early ? .33 : null);
                if (c == 0 && q is GUILD or WARD or BREW) v = Math.Max(v, fit[3]);
                double promo = floor >= 43 ? 0 : q is POPPY or GREA or BREW ? .6 : .27;
                v += Term(FitUpgrade, id) * (u > 0 ? 1 : promo);
                double extra = (thin ? .03 : 0) + .026 * Math.Clamp(active - 11, 0, 4);
                x = 70 * (v - .075 - extra * B(!ValuationCapstone.Contains(q) && !ValuationShort.Contains(q)));
                if (c > 0 && fit[4] == 0) x -= 22;
                x = Math.Clamp(x.Value, -30, 51);
            }
            if (ValuationShort.Contains(q)) x = q is "PANACHE" or "APOTHEOSIS" ? 39 : q == "MASTER_OF_STRATEGY" ? 27 : 14;
            x = q switch
            {
                GUILD => c == 0 ? 73 : c == 1 ? 36 : 9,
                WARD => c > 0 ? -36 * c : 61,
                BREW => c == 0 ? 59 : (active <= 12 ? 22 : u > 0 ? 6 : 0) - 32 * B(c > 1),
                SCHOLAR => c == 0 ? Math.Max(thin ? 39 : 33, x ?? 0) : 4 + 4 * u - 25 * B(c >= 2) - 11 * B(thin),
                SEPHIE => c == 0 ? 55 : 13 + 3 * u - 18 * B(c >= 2),
                HUMANE => c == 0 ? 57 : 31 + 6 * u - 9 * Math.Max(0, Paid - 2) - 10 * B(thin && Paid >= 3),
                ENAMORED => c == 0 ? 48 + 9 * u : 36 + 5 * u - 8 * Math.Max(0, Paid - 2) - 11 * B(thin && Paid >= 3),
                Party => (c == 0 ? 29 + 8 * u : 5 + 6 * u) - 12 * B(c >= 2),
                Wise => 13 + 10 * B(want) - 25 * c - 7 * B(thin),
                Doom => -25,
                "EIR" when Has("SOZU") => -40,
                POPPY => u == 0 && floor >= 45 && !want ? -6 : c == 0 ? 32 + 13 * u + 7 * B(want) : -8 + 15 * u - 19 * B(c >= 2),
                _ => x
            };
            if (LineupsFree.Contains(q))
                x = need || early && Anchor + Free == 1 && Paid == 0 ? 41 + 6 * B(scaling) :
                    scaling ? 24 + 3 * u - 5 * Free : thin || late && Paid > 0 ? -22 : (Paid == 0 ? 13 : 5) + 5 * B(Free == 1) - 8 * Math.Max(0, Anchor + Free - 2);
            if (ValuationCostly.Contains(q))
            {
                if (need && early && c == 0 && q is GREA or Bertrand or Maid or Bell or Raven) x = Math.Max(18, x ?? 0);
                if (thin && !LineupsFree.Contains(q))
                {
                    x = -24;
                    if (q == Rite && c == 0) x = 11 + 4 * u + 6 * B(Need(4));
                    if (q == Maid && c == 0 && want) x = 13 + 3 * u;
                    if (q == Bertrand && c == 0 && D(POPPY) > 0 && D(BREW) + D(WARD) == 0) x = 10;
                    if (q == GREA && c == 0 && early && u > 0) x = 12;
                }
                else if (q == Rite && c == 0 && want) x = Math.Max(15, x ?? 0);
                else if (q == Maid && c == 0 && Need(4)) x = Math.Max(18, x ?? 0);
            }
            if (x.HasValue && shop)
            {
                x -= price / 13 + 2;
                if (!need && floor < 37 && budget < 165 && !ValuationCapstone.Contains(q)) x -= 8;
            }
        }
        if (type == 5)
        {
            x = Math.Max(value * .55, 67 * Term(FitRelic, id));
            if (ValuationRelics.TryGetValue(q, out float r)) x = r;
            if (q == "GHOST_SEED" && D(Strike) + D(Defend) < 3) x = 7;
            if (q == "PRAYER_WHEEL" && late) x -= 40;
            if (q is "ORRERY" or "MEMBERSHIP_CARD" or "THE_COURIER") x = late ? 4 : 35;
            if (q == "DOLLYS_MIRROR") x = D(GUILD) + Paid > 0 ? 48 : 15;
            if (q.StartsWith("FAKE_", StringComparison.Ordinal)) x = -35;
            if (!ValuationScaling.Contains(q)) x -= price / 23;
        }
        if (q == Removal)
        {
            bool basic = D(Strike) + D(Defend) > 0;
            x = (basic && !Has("GHOST_SEED") ? 27 : 2) - 15 * B(need) + 8 * B(thin && basic) - 12 * B(budget < 155 && act < 2);
        }
        if (x.HasValue)
        {
            if (shop && Currency && budget < 100) x -= budget < 64 ? 46 : 17;
            if (shop && type != 5 && budget < 145 && floor < 32 && live) x -= 5;
            value = x.Value;
        }
        return shop && floor < 40 && type == 6 ? Math.Min(value, 5) : value;
    }

    private double Crystals(double v, int type, string q, int c, int u, double price)
    {
        if (type != 4) return v;
        int a = D(ADVENT), p = D(TEACHER);
        bool taken = a + p > 0, pair = p > 0 && a > 0, full = p > 0 && (a > 0 || D(BEWITCH) + D(SHYMM) >= 2);
        bool urgent = Count(POPPY, Maid, Rite) == 0, critical = Need(4) && (urgent || act >= 1);
        bool core = Anchor + Free + D(SCHOLAR) > 0 || pair || act != 0;
        double? x = q switch
        {
            ADVENT => c != 0 ? -24 : p == 0 && !Need(4) && act == 2 ? -12 : (p > 0 ? 67 : core ? 17 : -5) + 10 * B(critical) + 9 * u,
            TEACHER => c != 0 ? -22 : a == 0 && !Need(4) && act == 2 ? -9 : (a > 0 ? 73 : core ? 18 : 5) + 9 * B(Need(4)) + 5 * u + 12 * B(a == 0 && D(BEWITCH) + D(SHYMM) > 0),
            BEWITCH when c == 0 && (Need(2) || p > 0) => !Need(2) && pair && u == 0 ? 6 : 22 * B(Need(2)) + 10 * p + 7 * u + 6 * B(act > 0) - 13 * B(!core && act == 0),
            SHYMM when c == 0 && taken => (pair ? 51 : p > 0 ? 20 : 13) + 11 * u,
            Tutor when c == 0 && act > 0 && Need(2) => 22 + 8 * u + 8 * B(taken),
            SCHOLAR when c == 0 && taken => 56 + 7 * u,
            SEPHIE when c == 0 && taken => 70 + 3 * u,
            GUILD => 76 + 6 * u - 25 * Math.Min(3, c),
            BREW when p > 0 && c == 0 => 65 + 5 * u,
            POPPY when c == 0 => 43 + 8 * u + 5 * B(urgent && Need(4)),
            Rite when c == 0 && Need(4) && !full => 19 + 7 * u,
            _ => null
        };
        if (x == null) return v;
        if (shop)
        {
            x -= 3 + price / 14;
            if (CrystalPolicyGems.Contains(q) && !taken && !core) x -= 12;
            if (Currency && gold - price < 98) x -= gold - price < 68 ? 69 : 37;
        }
        return x.Value;
    }
}
