using static SpireAdvisor.Forestcraft.Policy.RuneTables;

namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RuneMacro
{
    private const string Encroachment = "ENCHANTMENT.SHADOWVERSEBYDMOD_ENCHANTMENT_ELD_CRYSTAL_ENCROACHMENT";

    private void Selection()
    {
        int p = Tokens.FirstOrDefault(j => f.Kind(j) == 12, -1);
        string owner = Name(p), ench = Aux(p);
        var info = p >= 0 ? f.Token(p).ToArray() : new float[30];
        bool fuse = DraftMaterials.Contains(owner);
        bool removal = info[0] != 0 || info[1] != 0 || info[2] != 0 || info[4] != 0;
        bool Upgrade(int i) => f.Target(i) >= 0 && f.Zone(f.Target(i)) == 12;
        bool anyUpgrade = Actions.Any(Upgrade);
        var allies = Tokens.Where(i => f.Kind(i) == 2 && f.Zone(i) == 1 && f.Token(i)[5] > 0);
        float loss = allies.Select(i => f.Token(i)[17]).DefaultIfEmpty().Max();
        float shield = allies.Select(i => f.Token(i)[2]).DefaultIfEmpty().Max();
        int energy = (int)f.TF[6];
        bool super = Tokens.Any(i => f.Kind(i) == 15 && f.Zone(i) == 1 && f.Token(i)[0] == 5 && f.Token(i)[2] >= 1);
        var hand = Tokens.Where(i => f.Kind(i) == 4 && f.Zone(i) == 3).Select(Name).ToHashSet();
        var selected = Tokens.Where(i => f.Kind(i) == 13).Select(Name).ToHashSet();
        bool redraw = owner is "GAMBLING_CHIP" or "GAMBLERS_BREW";
        if (Verb(5).Any())
            foreach (int i in Verb(6))
            {
                if (fuse && !anyUpgrade) score[i] = -4;
                if (combat && fuse) score[i] = info[9] == 0 ? -55 : 6;
                if (combat && redraw) score[i] = 5;
            }
        foreach (int i in Verb(5))
        {
            int s = f.Source(i), t = f.Target(i);
            if (s < 0) continue;
            string q = Name(s);
            var x = f.Token(s);
            float u = x[3], cost = x[0];
            var stats = meta[Id(s)];
            bool boost = Upgrade(i), forever = supers.Contains(t), basic = DraftBasic.Contains(q);
            bool debris = stats[10] != 0 || stats[11] != 0;
            ref double v = ref score[i];
            if (ench == Encroachment)
                v = .5 * stats[0] + 2 * B(cost == 0) + 2 * x[15] - 2 * x[11] - 6 * x[12] + (q == Blaze ? -15 : q == Foresight ? 4 : 0);
            else if (boost)
                v += stats[forever ? 2 : 1] - (q == Strike ? 1.5 : 0) + (forever && q is Foresight or GREA ? 1.8 : 0);
            else if (!anyUpgrade && !removal)
                v = q switch
                {
                    "SAGELIGHT_OPTION_BLOCK" => loss >= 5 ? 4.2 : .5,
                    "SAGELIGHT_OPTION_DAMAGE" => f.Action(i)[6] > 0 ? 4 + .1 * f.Action(i)[6] : -6,
                    "SAGELIGHT_OPTION_SIGIL" => 1,
                    MISSILE => energy >= 1 || loss < 5 ? 2.8 : 1.2,
                    Circle => loss >= 7 && energy < 2 ? 4.2 : 1.7,
                    "GREAS_INFERNO" => energy >= 1 ? 4.2 : -1,
                    "GREAS_EMBER" => 3.2,
                    "SCOURGE_OF_THE_OMNISCIENT" => 6.4,
                    _ => v + (!combat || f.Zone(s) == 8 ? .7 * stats[0] : 0)
                };
            if (p < 0) continue;
            if (boost) v = (forever ? BuildPermanent : BuildUp).GetValueOrDefault(q, (float)v);
            else if (!anyUpgrade && (fuse || removal))
                v = debris ? 10 : q == Strike ? 7 - u : q == Defend ? 5 - 1.5 * u : q == Blaze && fuse && cost >= 3 ? 4
                    : BuildSubjects.Contains(q) || q is Foresight or GUILD || x[22] != 0 ? -8 : Math.Min(2, 1 - .5 * BuildCore.GetValueOrDefault(q)) - u;
            else if (combat && !anyUpgrade)
                v = q switch
                {
                    Circle => loss >= 6 && (energy < 2 || hp <= loss + 10) ? 7.1 : 2.7,
                    MISSILE => energy > 0 ? 5.7 : 4.1,
                    "GREAS_INFERNO" => energy >= 1 ? 6.6 : -2,
                    "GREAS_EMBER" => 4.6,
                    GUILD or HUMANE or ENAMORED or Doom => 6.1,
                    _ => v
                };
            if (ench != Encroachment)
            {
                if (boost) v = (forever ? SynergyPermanent : SynergyUp).GetValueOrDefault(q, (float)v);
                else if (q == "SCOURGE_OF_THE_OMNISCIENT") v = 13;
                else if (removal || fuse)
                {
                    if (q is DEVOTED or OBSESSIVE or Wise or BREW or WARD or Doom) v = -7;
                    if (q == Strike) v += 1.85;
                    if (q == Blaze && info[2] != 0) v = 3.8;
                }
                else if (!combat && (info[14] != 0 || info[15] != 0)) v = SynergyEarly.GetValueOrDefault(q, (float)v) + .6 * u;
                else if (combat && info[13] != 0 && SynergyEarly.TryGetValue(q, out float early)) v = early + 2 * B(cost == 0);
            }
            if (!combat)
            {
                DeckSelection(i, q, u, info, ench, anyUpgrade, boost, forever);
                continue;
            }

            if (q == "GREAS_EMBER") v = energy <= 1 || Tokens.Count(j => f.Kind(j) == 2 && f.Zone(j) == 2) == 1 ? 10 : 7;
            if (q == Circle && loss >= 10 && (energy <= 1 || hp <= loss + 7)) v = 12;
            if (q == MISSILE && hand.Contains("GREAS_INFERNO")) v = 13;
            if (owner == OBSESSIVE && q == Subject) v = x[22] == 0 ? 6 : -14;
            if (fuse)
            {
                v = x[22] != 0 ? -30 : q == "DOWNFALL_DESPAIR_SALVATION" ? 26 : debris ? 21 :
                    q switch
                    {
                        Strike => 18 - u,
                        Defend => 13 - 4 * u - 5 * B(loss >= 6 && energy > 1),
                        "DOWNFALL_WHITE_BLACK_CHAPTER" => 12,
                        Blaze => cost >= 3 ? 9 : .1,
                        Subject => owner is OBSESSIVE or LastSephie && x[23] == 0 ? 16 : 1,
                        _ => DraftGet.TryGetValue(q, out var g) ? -4 - g : -3
                    };
                if (owner == LastSephie && info[9] >= 1 && !basic && (selected.Contains(Subject) || q != Subject)) v -= 5;
            }
            else if (redraw) v = debris ? 19 : q is Defend or Strike or "DOWNFALL_WHITE_BLACK_CHAPTER" ? 13 - u
                : q == Blaze ? cost >= 3 ? 12 : -1 : q == BREW && cost > 0 ? 11 : DraftGet.TryGetValue(q, out var get) ? 1 - get : 6;
            else if (info[13] != 0 && !removal)
            {
                v = DraftGet.GetValueOrDefault(q, (float)v) + u;
                if (q is HUMANE or ENAMORED && energy < 1) v -= 11;
                if (q == Wise && super && f.TF[14] >= 2) v += 12;
                if (q == GREA && super && energy >= 2) v += 8;
                if (q == GUILD && !super) v -= 12;
                if (q == SCHOLAR && super && missing > 9 && energy >= 2) v += 13;
                if (q == SEPHIE && super && energy >= 2) v += 10;
                if (q is DEVOTED or OBSESSIVE && energy >= 1) v += 2;
            }
            else if (owner is "CHOICES_PARADOX" or "POWER_POTION" or "ATTACK_POTION" or "SKILL_POTION" or "COLORLESS_POTION")
            {
                v = DraftGet.GetValueOrDefault(q, (float)v) + .7 * u;
                if (owner != "CHOICES_PARADOX" && q is SEPHIE or "DIMENSION_CLIMB" or BREW or "IMAGINATION_REALIZED"
                    or "EDICT_OF_TRUTH" or WARD or "RAIO_OMEN_OF_TRUTH") v = 21;
            }
            else switch (q)
                {
                    case "MYSTERIAN_RITE":
                        v = hand.Contains(MISSILE) || hand.Contains(Rite) || hand.Contains(Bell) && energy >= 1 || selected.Contains(MISSILE) ? 13 : -5; break;
                    case MISSILE:
                        if (Tokens.Any(j => f.Zone(j) == 2 && Key(j) == "POWER.ARTIFACT_POWER" && f.Token(j)[0] >= 1) &&
                            (hand.Contains("SCOURGE_OF_THE_OMNISCIENT") || hand.Contains(Wise))) v = 24;
                        else if (loss <= 2 && (act > 0 || hand.Contains(GREA))) v += 3;
                        break;
                    case Circle when loss >= 5 && energy == 0: v = 16; break;
                    case Circle when loss >= hp && loss > 0: v = 22; break;
                    case "DOWNFALL_CHAPTER_WHITE_CHOICE": v = shield >= 25 && loss <= 1 ? 14 : -6; break;
                    case "DOWNFALL_CHAPTER_BLACK_CHOICE": v = loss > 1 ? 11 : 1; break;
                    case "SLICE_OF_DOMESTICITY_SELENA_OPTION": v = loss >= 6 && !Actions.Any(j => f.Action(j)[14] > 0) ? 15 : 0; break;
                    case "SLICE_OF_DOMESTICITY_MAISER_OPTION":
                        v = f.Action(i)[14] > 0 ? 21 : loss < 6 || Tokens.Count(j => f.Kind(j) == 2 && f.Zone(j) == 2 && f.Token(j)[3] > 0) > 2 && loss <= 8 ? 10 : 6;
                        break;
                }
            if (fuse || owner == "MIDELO_SEEKER_OF_TRUTHS" && info[13] == 0)
            {
                if (q is "BEELZEBUB_CHAOS_MATTER_CARD" or "BEELZEBUB_FLY_BROOD_CARD") v = 47;
                if (q == "ENTHRALLED") v = 28;
                if (BattleKeep.Contains(q)) v = Math.Min(v, -15);
            }
            if (owner == "KOSHIKARI_NO_ROKUMEIDEN_MANA")
                v = f.Zone(s) == 6 || info[12] != 0 && info[1] == 0 ? q switch
                {
                    GUILD => 29,
                    "SCOURGE_OF_THE_OMNISCIENT" => 25,
                    Party => 19,
                    GREA => 16,
                    Bell => 13,
                    Rite => 12,
                    "MASTER_OF_STRATEGY" => 24,
                    _ => 0
                } : x[12] != 0 ? 28 : basic ? 16 : BattleKeep.Contains(q) ? -12 : 2;
            if (q == "BEWITCHING_ELD_CRYSTALS_NEXT_TURN_OPTION") v = 30;
            if (q == "BEWITCHING_ELD_CRYSTALS_PLATING_OPTION") v = 3;
            if (fuse || redraw || owner == STORY)
            {
                if (CyclesHigh.Contains(q) || x[22] != 0) v = -32;
                else if (q == Subject && x[23] == 0 && cost > 0 && x[10] == 0) v = owner == OBSESSIVE ? 18 : 7;
                else if (q == "CRYSTALSPAWN") v = -9;
                else if (x[12] != 0 && x[9] == 0) v = 31;
                else if (q == Blaze && cost >= 2) v = 15;
                else if (q is Strike or Defend && x[9] == 0) v = q == Strike ? 22 : 15;
                else if (x[9] != 0 && basic) v = -1;
            }
            if (owner is Tutor or "MIDELO_SEEKER_OF_TRUTHS" && info[13] != 0)
            {
                bool teacher = Tokens.Any(j => Name(j) == TEACHER && f.Kind(j) == 4 && f.Zone(j) is 3 or 4 or 5 or 16 or 17 or 18);
                bool enabled = Tokens.Any(j => Name(j).EndsWith("_PROFESSOR_SUPER_POWER") && f.Zone(j) == 1);
                if (q == ADVENT && (enabled || teacher) && u > 0) v = enabled ? 33 : 20;
                if (q == TEACHER && teacher && !enabled && energy > 0) v = 28;
                if (q == WARD && energy >= 2) v = 20;
            }
            if (owner is Rite or Maid or "MS_MIRANDA_ADORED_ACADEMIC")
            {
                if (q == MISSILE && energy >= 1 && loss < hp && f.TF[14] >= 2) v += 4;
                if (q == Circle && energy == 0 && loss >= 4) v = 25;
            }
            bool keep = FocusGrow.Contains(q) || FocusCycle.Contains(q) || FocusDraw.Contains(q);
            if (owner == Transform)
            {
                v = keep || x[22] != 0 ? -38 : 0;
                if (basic) v = (q == Strike ? 37 : q == Defend ? 23 : 31) - 2 * u;
                if (x[12] != 0 || debris) v = 34;
                if (x[9] != 0 || x[11] != 0) v = 13;
            }
            else if (owner == "ENTROPY_POWER") v = basic || x[12] != 0 ? 22 : keep ? -28 : 0;
            else if (fuse || owner == STORY)
            {
                if (keep || x[22] != 0) v = -38;
                if (basic) v = x[9] != 0 ? 2 : (q == Strike ? 31 : q == Defend ? 21 : 25) - u;
                if (q == "BEELZEBUB_CHAOS_MATTER_CARD" && owner != STORY) v = 58;
            }
            if (owner is SCHOLAR or SEPHIE or OBSESSIVE or STORY or Transform)
            {
                if (q == "DOWNFALL_ENHANCE_PRESSURE") v = 69;
                if (q == "BURN" && owner != Transform) v = 42;
                if (q != "FRANTIC_ESCAPE") continue;
                int timer = Tokens.Where(j => Key(j) == "POWER.SANDPIT_POWER").Select(j => (int)f.Token(j)[0]).DefaultIfEmpty().Max();
                if (timer > 0) v = timer <= 2 && cost <= 1 ? -38 : cost >= 2 ? 32 + (int)cost : timer >= 5 ? 16 : 2;
            }
        }
    }

    private void DeckSelection(int i, string q, float u, float[] cue, string ench, bool anyUpgrade, bool boost, bool forever)
    {
        ref double v = ref score[i];
        int s = f.Source(i), t = f.Target(i), id = Id(s);
        bool removal = cue[0] != 0 || cue[2] != 0;
        if (ench == Encroachment)
        {
            if (q == Foresight) v = 31;
            return;
        }
        if (boost)
        {
            v = (forever ? DraftPermanent : DraftUpgrade).GetValueOrDefault(q, (float)v);
            if (q == GUILD && !forever) v += 5 * u;
            if (q == BEWITCH && Need(2)) v = 18;
            if (q == GUILD && u == 2) v = Math.Max(v, 28);
            if (q == "AMETHYSTS_NAPTIME") v = Math.Max(v, 9);
            v = (forever ? CyclesSuper : CyclesCamp).GetValueOrDefault(q, (float)v);
            if (forever)
            {
                if (q == TEACHER && D(ADVENT) > 0) v = 36;
                if (q == SCHOLAR) v = 41;
                if (q == GUILD) v = 38;
            }
            else
            {
                if (q == ADVENT && D(TEACHER) > 0) v = 36;
                if (q == GUILD && u >= 2) v = 30;
                if (q == Foresight && Aux(s).EndsWith("_ELD_CRYSTAL_ENCROACHMENT")) v = 24;
                if (q == Doom) v = 22;
                if (q == ENAMORED) v = 21;
            }
        }
        else if (removal)
        {
            if (meta[id][10] != 0 && q != "ASCENDERS_BANE") v = 22;
            else if (DraftGet.ContainsKey(q)) v = -10;
            else if (q == Blaze) v = 6;
            if (CyclesHigh.Contains(q)) v = -29;
            if (q == Strike) v = 21 - u;
            if (q == Defend) v = 14 - 2 * u;
        }
        else if (!anyUpgrade && (cue[14] != 0 || cue[15] != 0) && cue[3] == 0) v = DraftGet.GetValueOrDefault(q, (float)v) + u;
        if (ench.EndsWith("_UNDYING_LOVE"))
            v = q switch { SCHOLAR => 34, GREA => 28, ENAMORED => 30, POPPY => 21, HUMANE => 29, DEVOTED => 23, Foresight => 25, Doom => 20, _ => 0 };
        if (!boost && ench.EndsWith("_IZUDIA_ANNIHILATION"))
            v = q switch { OBSESSIVE => 41, SCHOLAR => 39, HUMANE => 38, BREW => 32, DEVOTED => 24, Transform => 30, "MAGIC_MISSILE" => 27, STORY => 28, SEPHIE => 23, _ => 0 };
        if (!boost && ench.EndsWith("_IZUDIA_ONSLAUGHT")) v = q switch { Strike => 34, Blaze => 22, Defend => 19, _ => -8 };
        if (!Multiple) return;
        bool regular = boost && !forever && !supers.Contains(s);
        if (regular)
        {
            if (q == GUILD)
            {
                if (u == 2 || u == 1 && floor < 42) v = 64;
                else if (floor < 31) v = 30;
            }
            else if (q == POPPY) v = 56;
            else if (q == BREW) v = act < 2 ? 42 : 35;
            else if (q == WARD) v = 35;
            else if (q is ENAMORED or HUMANE or SEPHIE) v = 36 + 10 * Term(FitUpgrade, id);
            else if (q is Maid or GREA or SCHOLAR or Party or ADVENT) v = Math.Max(v, 17 + 35 * Term(FitUpgrade, id));
        }
        if (ench != Keys[0]) return;
        if (Count(CrystalPolicyGems) > 0)
        {
            if (forever)
            {
                if (q == TEACHER) v = D(ADVENT) > 0 ? 85 : 48;
                if (q == ADVENT) v = 34;
                if (q == SHYMM) v = 30;
            }
            else if (regular)
            {
                if (q == ADVENT) v = D(TEACHER) > 0 ? 84 : Need(4) ? 43 : 22;
                if (q == TEACHER) v = D(ADVENT) > 0 ? 40 : Need(4) ? 48 : 21;
                if (q == BEWITCH && Need(2)) v = 50;
                if (q == SHYMM && D(ADVENT) > 0) v = 34;
            }
            else if (!boost && removal)
            {
                if (CrystalPolicyProtect.Contains(q)) v = -42;
                if (q == Strike) v = 43 - 2 * u;
                if (q == Defend) v = 34 - 2 * u;
            }
        }
        if (boost && !supers.Contains(s) && GrowthCamp.Contains(q))
        {
            if (forever)
            {
                if (q == GUILD && u == 0) v = 97;
                if (q == Party) v = 91;
                if (q == Rain) v = 53;
            }
            else v = q switch
            {
                GUILD => u != 0 ? 108 : floor < 29 ? 62 : 12,
                Party when D(GUILD) == 0 => 59,
                Rain => D(WARD) > 0 ? 68 : 46,
                "EIR" => 44,
                SEPHIE => 78,
                HUMANE => 74,
                BREW when act == 0 || u == 0 => 80,
                ENAMORED => 65,
                POPPY => 61,
                _ => v
            };
        }
        if (regular && f.Kind(s) == 4 && Id(t) == id && f.Token(t)[3] > u &&
            (TradingEngines.ContainsKey(q) || TradingTools.ContainsKey(q) || CadenceRare.ContainsKey(q)) &&
            TradingUpgrades.TryGetValue(q, out var priority)) v = priority;
    }
}
