using static SpireAdvisor.Forestcraft.Policy.RuneTables;

namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RuneMacro
{
    private const string Raven = "OBSIDIAN_RAVEN", Midelo = "MIDELO_SEEKER_OF_TRUTHS", Removal = "SHOP:CARD_REMOVAL";
    private int Sources => Paid + Free;
    private int Starters => Count(Strike, Defend, Blaze);
    private bool Currency => Has(Seal);
    private bool EnergySource => LineupsEnergy.Any(Has) || D(Tutor) + D(BEWITCH) > 0;
    private int Mysteria => cards.Where(p => p.Key.Contains("MYSTERIA") || p.Key == Bell).Sum(p => p.Value);

    private void Offers()
    {
        HashSet<string> offered = [];
        foreach (int i in Actions)
        {
            int s = f.Source(i), verb = f.Verb(i);
            if (s < 0 || verb != (shop ? 14 : 7))
            {
                if (verb == 8) score[i] = 0;
                if (verb == 11 && shop)
                    score[i] = Multiple ? floor < 39 ? 10 : act != 2 ? 7 : 2 : floor < 42 ? 6.12 : 0;
                if (verb == 11 && shop && Multiple && floor < 40) score[i] = Math.Max(score[i], Ready ? 15 : 9);
                if (verb == 4) score[i] = shop && Multiple ? -28 : -8 * 1.23;
                if (verb == 3) score[i] *= 1.23;
                continue;
            }
            int type = f.Kind(s), id = Id(s), u = B(f.Token(s)[3] > 0);
            string name = Name(s);
            int count = D(name);
            double price = shop ? f.Action(i)[0] : 0, left = gold - price;
            if (type == 4)
            {
                offered.Add(name);
                rows[i][11] = count;
                rows[i][12] = size;
            }
            double v = InitialOffer(type, name, u, count, price);
            if (shop && Currency && left < 75) v -= 26;
            v = (float)v * 1.36f;
            if (!proof && seals != 7 && (act != 0 || Sources != 0))
            {
                if (type == 6 && act > 0 && name == "ENERGY_POTION" && Need(2) && !EnergySource) v = Math.Max(v, 20);
                if (type == 4)
                {
                    double gain = -100;
                    if (Need(4) && Count(ADVENT, Doom, POPPY, Maid, Bell) == 0)
                        gain = name switch { POPPY => 9 + 4 * u, Maid => 6 + u, ADVENT when act != 0 => 8 + 3 * u, Bell when act == 2 => 6, _ => gain };
                    if (Need(2) && !EnergySource)
                        gain = name switch { Tutor => 8 + 4 * u, BEWITCH when act != 0 => 7 + 4 * u, _ => gain };
                    if (Need(1) && D(BREW) + D(GREA) == 0)
                        gain = name switch { GREA => 11 + 5 * u, BREW => 12 + 5 * u, _ => gain };
                    if (name == ADVENT && D(TEACHER) > 0 && count == 0) gain = 16;
                    if (name == TEACHER && D(ADVENT) > 0 && count == 0) gain = 15;
                    if (shop && Currency && left < 75) gain -= 25;
                    v = Math.Max(v, gain);
                }
            }
            if (!(shop && Currency && left < 75))
            {
                if (type == 5 && name is "SHURIKEN" or "KUNAI" or "NUNCHAKU" or "KUSARIGAMA" or "PANTOGRAPH") v += 7;
                if (type == 4)
                {
                    bool recovery = ValuationScaling.Any(Has) || Has("BRILLIANT_SCARF");
                    bool draw = D(WARD) + D(SCHOLAR) > 0 || Free >= 2;
                    if (name == GUILD && count == 0) v += 5;
                    else if (name == Wise && count == 0) v += 7;
                    else if (name == BREW && count == 0 && (draw || Paid > 0)) v += 5;
                    else if (name == POPPY && count == 0 && Need(4)) v += 2 + u;
                    else if (name == Doom && count == 0 && act >= 1)
                    {
                        if (D(WARD) > 0 || recovery && draw) v = Math.Max(v, 19 + 4 * u);
                        else if (D(Wise) > 0 && draw && (Paid >= 2 || Free >= 2)) v = Math.Max(v, 16 + 3 * u);
                    }
                    else if (LineupsFree.Contains(name) && Paid >= 3 && Free >= 2 && !recovery) v -= 9;
                }
            }
            if (Multiple)
            {
                v = Hiring(v, type, name, count, u, price);
                v = Valuation(v, type, name, id, count, u, price);
                v = Crystals(v, type, name, count, u, price);
                v = Course(v, type, name, count, u, price);
                v = Growth(v, type, name, count, u, price);
                if (type == 4)
                {
                    v = Trading(v, name, count, u, price);
                    v = Enroll(v, name, count, u, price);
                }
                if (shop) v = Trade(v, type, name, price);
            }
            score[i] = v;
        }
        if (!shop && Multiple)
        {
            bool prized = offered.Any(q => LaurelsKeep.Contains(q) && (D(q) == 0 || q is GUILD or HUMANE && D(q) == 1));
            if (!Ready && offered.Any(q => LineupsFree.Contains(q) || q is Maid or POPPY)) prized = true;
            foreach (int i in Verb(8))
                if (Keys[f.Key(i)] is "ALT:REROLL" or "ALT:SACRIFICE") score[i] = prized ? -41 : Ready ? 57 : 30;
        }
    }

    // The thin-lineup pass replaces earlier card and removal scores. The price,
    // copies and deck-size columns still follow the earlier public offer pass.
    private double InitialOffer(int type, string q, int u, int c, double price)
    {
        int early = B(act == 0 && Sources < 2), absent = B(act == 0 && Sources == 0 && Count(LineupsSupport) == 0);
        int energy = B(Need(2) && !EnergySource), debuff = B(Need(4) && Count(POPPY, ADVENT, Doom) == 0);
        int hits = B(Need(1)), ice = B(Count(GUILD, BREW, WARD) > 0);
        bool scale = BattleScaling.Any(Has);
        int efficient = active - Count(Foresight, "INSIGHT", "FINESSE", "FLASH_OF_STEEL");
        double tax = Math.Max(0, efficient - 9 - B(Free >= 2) - B(D(WARD) > 0)) * 1.4 + 2 * B(Sources >= 2) + 2 * B(Sources >= 3);
        if (type == 4)
        {
            double gain = q switch
            {
                GUILD => 38 + u * 2 - 7 * c,
                HUMANE or ENAMORED => 34 + 1.5 * B(q == HUMANE) + 1.5 * u + 4 * B(Paid == 0) - 2.4 * Math.Max(0, Paid - 2) - 4 * B(Free >= 3 && Paid == 0 && !scale),
                DEVOTED or OBSESSIVE => (q == DEVOTED ? 30 : 29) + 4 * B(scale) + 2.5 * B(Free > 0) - 10 * B(Paid >= 2 && Free == 0 && !scale) - 10 * B(Free >= 4),
                SCHOLAR => c == 0 ? 27 + 2 * u + B(Paid > 0) : 4,
                SEPHIE => 24 + u + Math.Min(4, Paid) - 13 * c,
                WARD => 27 + u - 38 * c,
                BREW => 21 + 4 * u + 3 * B(Free > 0) - 10 * B(c > 0) - 6 * absent - 10 * B(c > 0 && Free == 0),
                Wise => 24 + 6 * debuff - 13 * c,
                Doom => 19 + 4 * u + 4 * debuff - 16 * c - 5 * B(Paid >= 2 && Free == 0),
                Party => 13 + 3 * u - 4 * B(D(GUILD) > 0) + 2 * B(Mysteria >= 2) - 11 * c,
                GREA => 12 + 6 * u + 5 * early + 3 * hits + 2 * Mysteria * B(Mysteria <= 2) - 11 * c - .45 * tax,
                Tutor => 10 + 4 * u + 7 * energy + ice - 13 * c - 5 * early - .4 * tax,
                BEWITCH => 5 + 3 * u + 11 * energy - 5 * early - 11 * c - .55 * tax,
                ADVENT => 4 + 4 * u + 7 * debuff + 3 * B(D(TEACHER) > 0) - 6 * early - 9 * c - .45 * tax,
                TEACHER => 4 + 3 * u + 13 * B(D(ADVENT) > 0) - 10 * c,
                Rite => 8.5 + 2 * u + 3 * debuff - 2 * c - .4 * tax,
                Bell => 8 + 2 * u + 4 * debuff + 2 * absent - 7 * c - .55 * tax,
                Maid => 8 + 2 * u + 4 * debuff + 2 * early + 2 * B(D(GREA) > 0) - 6 * c - tax,
                Bertrand => 11 + 4 * early - 6 * c - tax,
                POPPY => 10 + 5 * u + 6 * debuff + 2 * early - 7 * c - .6 * tax,
                Raven => 8 + 5 * early + 2 * u + 2 * B(Paid > 0) + 2 * hits - 6 * c - tax,
                LastSephie => 2 + 5 * Math.Min(3, Free) + 2 * u - 14 * c - .4 * tax,
                "YUKISHIMA_MASTER_BIOGRAPHER" => 4 + 2 * u + 2 * Free + 2 * B(D(WARD) > 0) - 12 * c,
                Midelo => 8 + u + 2 * ice + 2 * B(Paid > 0) - 11 * c - tax,
                "EIR" => 8 + u + 4 * energy - 9 * c - 15 * B(Has("SOZU")) - tax,
                "MASTER_OF_STRATEGY" or "APOTHEOSIS" => 29 + u,
                _ when BattleCheapDraw.Contains(q) => 20 + u + 4 * ice,
                "SECRET_WEAPON" or "SECRET_TECHNIQUE" => 13 + u + 4 * B(Sources > 0),
                "PANACHE" => 16 + u + 2 * Free - 8 * c,
                "DARK_SHACKLES" => 13 + 3 * u + 2 * B(Need(4)),
                Rain when Has("WITCHS_MIRACLE_HAT") => 12 + 2 * u,
                "GHIOS_SPARKLING_PRISM" or "ADHERENT_OF_ELIMINATION" or "SLICE_OF_DOMESTICITY" or "SAGELIGHT_TEACHINGS" or
                "STAFF_OF_WHIRLWINDS" or "NAHT_VINCE_FORCE_AND_ORDER" or "MS_MIRANDA_ADORED_ACADEMIC" => 3 + 2 * u + 5 * absent - 4 * c - tax,
                _ => -8
            };
            if (!LineupsLoop.Contains(q) && !LineupsFree.Contains(q) && q is not (GUILD or WARD or BREW or Doom or Wise or SCHOLAR or SEPHIE))
                gain -= 4.5 * B(Sources > 0) + 2 * B(Sources >= 2 && u == 0);
            return gain - 10 - (shop ? 1 + price / 40 : 0) - (shop && price > 80 && gain < 19 ? 5 : 0);
        }
        if (q == Removal)
            return (Starters > 0 ? 17 : 5) - 6 * B(Sources == 0 && Count(LineupsSupport) == 0) - 9 * B(D(Strike) + D(Defend) == 0)
                - 18 * B(Has("GHOST_SEED")) + 3 * B(Starters >= 6 && act >= 1);
        return Stock(type, q, price, energy != 0);
    }

    private double Stock(int type, string q, double price, bool wantEnergy)
    {
        bool late = act == 2;
        double left = gold - price, v = 0;
        if (type == 5)
        {
            v = SynergyRelic.GetValueOrDefault(q, StrategyRelics.GetValueOrDefault(q, 1.4f));
            if (q == "LEES_WAFFLE" && Health <= .65) v += 5;
            if (q == "MEMBERSHIP_CARD" && late) v -= 7;
            v -= price / 128;
            if (late && floor >= 44) v += 2.8;
            if (DraftRelics.TryGetValue(q, out var d)) v = d - price / 125;
            if (q == "MEMBERSHIP_CARD") v += act == 0 ? 3 : late ? -6 : 0;
            if (q == "LEES_WAFFLE" && Health < .65) v += 10;
            if (q is "LANTERN" or "VENERABLE_TEA_SET" or "ICE_CREAM" or "HAPPY_FLOWER" && act > 0 && Need(2)) v += 4;
            if (q is "KUNAI" or "SHURIKEN" or "ORNAMENTAL_FAN" or "NUNCHAKU" && Free > 0) v += 2;
        }
        if (type == 6)
        {
            v = BuildPots.GetValueOrDefault(q, .2f);
            if (q is "BLOOD_POTION" or "REGEN_POTION" && Health <= .52) v += 5;
            if (q == "ENERGY_POTION" && act == 1 && (seals & 2) == 0) v += 1.5;
            v -= (act == 0 ? 3.7 : 1.9) + price / 110;
            if (late && floor >= 42) v += 3.4;
            if (q is "FAIRY_IN_A_BOTTLE" or "GHOST_IN_A_JAR" or "POWER_POTION" or "ENERGY_POTION") v += act == 0 ? 1.8 : 3;
            if (late && floor >= 42 && left < 65 && Currency) v -= 10;
            if (q == "ENERGY_POTION" && Need(2)) v += act >= 1 ? 6 : 2;
            if (q is "DEXTERITY_POTION" or "STRENGTH_POTION" or "POWER_POTION" or "GHOST_IN_A_JAR" && act >= 1) v += 3;
            if (q == "FAIRY_IN_A_BOTTLE") v += 5;
        }
        if (Currency && left < (late ? 95 : 70)) v -= floor >= 40 ? 14 : 7;
        if (type == 5 && BattleRelic.TryGetValue(q, out var r))
        {
            v = r - price / 124;
            if (BattleScaling.Contains(q)) v += Math.Min(3, Count(BattleRecur));
            if (q == "GHOST_SEED") v += Math.Min(5, D(Strike) + D(Defend) - 4);
            if (q == "MEMBERSHIP_CARD" && late && gold < 300) v -= 15;
            if (q == "PANTOGRAPH" && late) v += 4;
        }
        if (type == 6)
        {
            if (q == "ENERGY_POTION" && Need(2) && act >= 1) v += 5;
            if (q is "STRENGTH_POTION" or "DEXTERITY_POTION" or "GHOST_IN_A_JAR" or "FAIRY_IN_A_BOTTLE" && floor >= 42) v += 3;
        }
        if (Currency && left < 55) v -= floor >= 40 ? 11 : 5;
        if (type == 5)
        {
            if (q == "GHOST_SEED") v = D(Strike) + D(Defend) >= 4 ? 39 : 19;
            if (q is "SHURIKEN" or "KUNAI" or "PANTOGRAPH" or "NUNCHAKU") v += 7;
            if (q is "BAG_OF_PREPARATION" or "GAMBLING_CHIP" or "ICE_CREAM" or "HAPPY_FLOWER" or "KUSARIGAMA") v += 5;
        }
        if (type == 6)
        {
            if (q == "ENERGY_POTION" && Need(2) && !CyclesEnergy.Any(Has)) v = 14;
            if (floor >= 43 && q is "BLOOD_POTION" or "LIQUID_MEMORIES" or "DUPLICATOR" or "GHOST_IN_A_JAR" or
                "FAIRY_IN_A_BOTTLE" or "DEXTERITY_POTION" or "STRENGTH_POTION") v += 7;
        }
        if (Currency && left < (late ? 110 : 62)) v -= left < 65 ? 20 : 11;
        v *= 1.23;
        if (type == 5)
        {
            v = LineupsInvest.GetValueOrDefault(q, (float)v);
            if (q == "GHOST_SEED" && Starters < 5) v -= 19;
            if (q is "DOLLYS_MIRROR" or "KUNAI" or "SHURIKEN" or "KUSARIGAMA" or "NUNCHAKU" && Sources > 0) v += 4;
            if (q == "PRAYER_WHEEL" && late) v -= 28;
            if (q == "MEMBERSHIP_CARD" && gold < 360 && late) v -= 23;
            if (q == "ORRERY" && Sources == 0) v += 8;
            v -= price / 145;
        }
        if (type == 6)
        {
            if (wantEnergy && q == "ENERGY_POTION") v = act >= 1 ? 12 : 7;
            else if (q is "GHOST_IN_A_JAR" or "FAIRY_IN_A_BOTTLE" or "STRENGTH_POTION" or "DEXTERITY_POTION") v = late ? 15 : 5;
            else if (q == "BLOOD_POTION" && Health < .57) v = 9;
            else v = Math.Min(v, 1.5);
        }
        return v;
    }
}
