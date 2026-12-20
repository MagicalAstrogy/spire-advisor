// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // rivals.cc
    // Visible late combat rules. The host alone executes, schedules and masks choices.

    internal static partial class Rivals
    {
        internal sealed class Markers
        {
            internal int spiders = 0, leader = -1, earth = -1, escapes = 0, bestEscape = 100;
            internal int pressure = 0, scorch = 0, stock = 0;
            internal int[] captive = new int[Planning.MaxEnemies];
            internal bool judgment = false, protectedFusion = false, fusion = false, wall = false;
            internal bool web = false, enhance = false, quick = false, saving = false;
            internal bool easyDigger = false, late = false;
            internal bool armor = false;
        }

        internal static int importance(int id)
        {
            switch (id)
            {
                case C_ARCANE_ITEM_SHOP:
                case C_GUILD_ASSEMBLY:
                case C_ARULUMAYA_MYSTIC_SEER:
                case C_O_LHYNKAL_THE_FOOL:
                case C_SEPHIE_MAVEN_CONVICT: return 3;
                case C_OBSESSIVE_SCHOLAR:
                case C_ECSTATIC_SCHOLAR:
                case C_DEVOTED_RESEARCHER:
                case C_ENAMORED_RESEARCHER:
                case C_HUMANE_LOVE:
                case C_LHYNKAL_WANDERING_FOOL:
                case C_MYSTERIAN_PARTY:
                case C_GREA_MYSTERIAN_DRAGONESS: return 2;
                case C_VOLUNTEER_TEST_SUBJECT:
                case C_OBSESSED_TEST_SUBJECT:
                case C_DORO_STRIKE:
                case C_DORO_DEFENSE:
                case F_ENTHRALLED:
                case F_BURN:
                case F_DAZED: return 0;
            }
            return 1;
        }

        internal static Markers observe(Planning.Frame f, int n, int m, int[][] ti, float[][] tf,
                                int[][] ci, float[][] cf, float[][] meta)
        {
            Markers h = new();
            int biggest = 0;
            for (int j = 0; j < f.size; j++)
            {
                var e = f.foe[j];
                if (!e.minion && e.maxHP > biggest) { h.leader = j; biggest = e.maxHP; }
                if (e.id == N_DOWNFALL_RUNE_MINION && f.earth) h.earth = j;
                h.web |= (e.id == N_DOWNFALL_NIGHTMARE_ENTWINING);
                h.enhance |= (e.id == N_DOWNFALL_ROYAL_ENHANCE);
                h.fusion |= (e.id == N_DOWNFALL_RUNE_MYSTERIAN_FUSION);
                h.wall |= (e.id == N_DOWNFALL_HAVEN_WARD_BOSS);
                h.late |= (e.id == N_DOWNFALL_NIGHTMARE_MIDRANGE || e.id == N_DOWNFALL_RUNE_MYSTERIAN ||
                        e.id == N_DOWNFALL_MYSTERIAN_GREA || e.id == N_DOWNFALL_ROYAL_RALLY);
            }
            for (int r = 0; r < n; r++)
            {
                int kind = ti[r][0], id = ti[r][1], z = ti[r][2];
                var x = tf[r];
                if (kind == Power && z == Ally) h.judgment |= (id == X_ENEMY_ASTAROTH_JUDGMENT_POWER);
                if (kind == Power && z == Enemy)
                {
                    if (id == X_DOWNFALL_NIGHTMARE_SPIDER_POWER)
                    {
                        int j = f.enemy(ti[r][3]);
                        if (j >= 0 && ti[r][4] > 1)
                        {
                            ++h.spiders;
                            h.captive[j] = importance(ti[r][4]);
                        }
                    }
                    if (id == X_DOWNFALL_MYSTERIAN_LINK_POWER && x[23] > 0) h.protectedFusion = true;
                }
                if (kind == Relic && z == Ally)
                {
                    h.armor |= (id == L_KUNAI || id == L_ORNAMENTAL_FAN);
                }
                if (kind != Card || !(z == Hand || z == 4 || z == 5 || z >= 16)) continue;
                if (id == C_OBSESSED_TEST_SUBJECT && x[0] > 0) ++h.stock;
                if (z != Hand) continue;
                if (id == F_BURN) ++h.scorch;
                if (id == C_DOWNFALL_ENHANCE_PRESSURE) ++h.pressure;
                if (id == F_FRANTIC_ESCAPE)
                {
                    ++h.escapes;
                    h.bestEscape = Math.Min(h.bestEscape, (int)x[0]);
                }
            }
            for (int i = 0; i < m; ++i)
            {
                int k = ci[i][0], s = ci[i][1], j = f.enemy(ci[i][2]);
                if (s < 0 || k != Play) continue;
                int id = ti[s][1];
                var x = tf[s];
                var a = cf[i];
                if (h.earth >= 0 && j == h.earth && a[6] > f.foe[j].shield &&
                   (x[0] == 0 || (a[6] <= 10 && f.energy >= 2)) && (x[22] == 0) && (x[23] == 0) &&
                   id != C_MYSTERIAN_MISSILE && id != C_MYSTERIAN_RITE) h.easyDigger = true;
                if ((meta[id][Attack] != 0) && x[0] == 0 && a[6] >= 6) h.quick = true;
                if (a[10] < f.hp && a[10] < f.incoming) h.saving = true;
            }
            return h;
        }

        internal static float adjust(Planning.Frame f, Battle.Public b, Markers h,
                            int k, int id, int j, float[] x, float[] a,
                            bool boosted, bool fused, float v)
        {
            int cost = Math.Max(0, (int)x[0]);
            bool urgent = f.incoming >= f.hp;
            bool victory = (a[14] != 0) && !b.againstKing;
            bool boss = f.boss || f.king;
            bool enemy = j >= 0;
            bool passive = !f.field && !b.anthem && (f.hive == 0);
            bool avoidLock = b.againstKing && (b.waiting || b.limit <= 2 || (!b.finish && b.cap <= 0 && !f.field));
            bool body = id == C_OBSESSED_TEST_SUBJECT;
            bool freeBody = id == C_VOLUNTEER_TEST_SUBJECT;
            bool paid = id == C_HUMANE_LOVE || id == C_ENAMORED_RESEARCHER;
            bool grant = id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR;
            bool handSpell = id == C_MYSTERIAN_MISSILE || id == C_MYSTERIAN_RITE;
            bool draw = id == C_ECSTATIC_SCHOLAR || Rotation.draws(id) || freeBody;
            bool endanger = (x[22] != 0) || (x[23] != 0);
            if (f.played >= 108 || avoidLock || b.waiting) return v;
            if (k == End)
            {
                if (h.judgment && urgent) v = Math.Min(v, -38f);
                return v;
            }
            if (k == Potion)
            {
                if (enemy && (h.web || f.earth) && (id == P_WEAK_POTION || id == P_VULNERABLE_POTION ||
                   id == P_SHACKLING_POTION || id == P_POWDERED_DEMISE))
                {
                    if (j != h.leader && (a[7] == 0)) v -= 25;
                    if (j == h.leader && (f.foe[j].artifact == 0)) v += 4;
                }
                if ((h.judgment || h.fusion) && urgent &&
                   (id == P_GHOST_IN_A_JAR || id == P_ENERGY_POTION || id == P_SWIFT_POTION || id == P_CURE_ALL ||
                    id == P_LIQUID_MEMORIES || id == P_GAMBLERS_BREW) && f.space >= 1) v = Math.Max(v, 23f);
                return v;
            }
            if (victory && !h.protectedFusion) return v;
            if (k == Fuse)
            {
                if ((h.pressure != 0) && id == C_ECSTATIC_SCHOLAR) v = Math.Max(v, 54f);
                if ((h.pressure != 0) && id == C_SEPHIE_MAVEN_CONVICT && (f.energy != 0)) v = Math.Max(v, 38f);
                if (h.fusion && h.scorch > 0 && id == C_ECSTATIC_SCHOLAR) v = Math.Max(v, 44f);
                if (f.earth && (h.escapes != 0) && h.bestEscape >= 2 && f.sand >= 4 && id == C_ECSTATIC_SCHOLAR)
                    v = Math.Max(v, 28f);
                return v;
            }
            if (k != Play) return v;
            if (h.judgment && urgent)
            {
                if (a[10] < f.hp && (a[14] == 0)) v += 12;
                if (draw && (a[13] != 0) && (cost == 0 || f.energy > cost) && (f.space != 0)) v += 6;
            }
            if (h.protectedFusion)
            {
                // The fusion shield prevents loss of HP. Armour to cover Satan and
                // buffs still matter. Keep a retained attacker for the next round.
                if (body && (x[10] != 0) && cost > 0 && (f.incoming == 0) && (x[22] == 0) && (x[23] == 0)) v -= 17;
                if (enemy && a[6] > 0 && (a[8] == 0) && (a[13] == 0) && !handSpell && !grant &&
                   cost > 0 && (f.shop == 0) && !h.armor) v -= 14;
                if ((id == C_ARCANE_ITEM_SHOP || id == C_ARULUMAYA_MYSTIC_SEER) && f.energy >= cost &&
                   (f.energy > cost || f.incoming <= 5)) v = Math.Max(v, 28f);
            }
            if ((h.pressure != 0) && id == C_DOWNFALL_ENHANCE_PRESSURE && !b.kill)
            {
                // The status penalizes every other card played while it is held.
                // Paying the enhanced cost refunds two energy, but funds the enemy.
                if (f.energy >= 3 && !f.canFuse && f.hand >= 3 && (h.quick || (f.held != 0) || b.attacks >= 2) &&
                   !h.protectedFusion && (!urgent || b.freeBlock >= f.incoming / 2))
                    v = Math.Max(v, h.pressure > 1 ? 31f : 21f);
                if (f.energy < 3 && (f.incoming > 0 || f.turn <= 3)) v = Math.Min(v, -10f);
            }
            if (f.earth && !b.kill)
            {
                if (id == F_FRANTIC_ESCAPE)
                {
                    if (cost > h.bestEscape) v = Math.Min(v, -23f);
                    else if (f.sand <= 1) v = Math.Max(v, 52f);
                    else if (f.digger && cost <= 1) v = Math.Max(v, 28f);
                    else if (!f.digger && h.easyDigger && f.energy >= cost + 1 && f.sand > 1) v = Math.Min(v, -2f);
                    else if ((f.sand >= 4 || (cost > 1 && f.sand >= 3)) && !f.digger && (f.shop == 0))
                        v = Math.Min(v, -22f);
                    else if (cost > 1 && f.digger && f.sand >= 4 && f.incoming > 9 && f.energy <= cost + 1 && (f.shop == 0))
                        v = Math.Min(v, -9f);
                }
                if (enemy && h.earth >= 0 && a[6] > 0)
                {
                    bool drop = j == h.earth;
                    bool refill = !f.digger && (h.escapes != 0) && h.bestEscape <= 1 && (f.energy >= cost + 1 || (a[12] != 0));
                    bool small = (a[6] <= 10 && !endanger && !handSpell) || (a[5] >= 2 && a[6] <= 20);
                    bool urgentDig = !f.digger && f.sand <= 2 && (h.escapes != 0);
                    if (drop && a[6] > f.foe[j].shield && refill && small) v += 9;
                    if (drop && !urgentDig && !h.saving && urgent && a[10] >= f.hp && (a[13] == 0)) v -= 4;
                    if (drop && !urgentDig && (a[14] == 0) && (endanger || handSpell || a[6] >= 13 ||
                       (f.sand >= 4 && (!refill || f.digger))))
                    {
                        if (!refill || h.easyDigger || a[6] >= 15 || handSpell) v -= f.sand >= 4 ? 24 : 12;
                    }
                    if (!drop && !urgentDig && !f.foe[j].minion && (endanger || handSpell || a[6] >= 13))
                    {
                        v += handSpell && !f.foe[j].vulnerable ? 9 : 4;
                    }
                }
                if ((id == C_LHYNKAL_WANDERING_FOOL || id == C_SCOURGE_OF_THE_OMNISCIENT) && enemy && j == h.earth) v = -34;
            }
            if (h.web && (h.spiders != 0) && enemy && !b.kill)
            {
                bool canRace = h.leader >= 0 && (f.foe[h.leader].hp < 115 || f.subject >= 5 ||
                             f.volunteer >= 5 || (f.shop != 0) || f.turn > 5);
                if (f.foe[j].id == N_DOWNFALL_NIGHTMARE_SPIDER)
                {
                    int gain = h.captive[j];
                    if (handSpell || id == C_SCOURGE_OF_THE_OMNISCIENT ||
                       id == C_LHYNKAL_WANDERING_FOOL || (x[23] != 0)) v -= 17;
                    if (a[6] > 0 && (x[22] == 0))
                    {
                        if (gain < 2 || (canRace && gain < 3)) v -= canRace ? 20 : 13;
                        else if (gain == 3 && f.turn <= 4 && !handSpell && !endanger) v += (a[7] != 0) ? 13 : 4;
                        else if (gain == 2 && f.turn < 4 && (a[7] == 0)) v -= 4;
                    }
                }
                else if (j == h.leader && canRace && a[6] > 0 && !urgent) v += 4;
            }
            // A single useful Peril/Status removal through fusion is worth more than
            // consuming an entire turn on clutter. Recycle free Body hits before paying
            // for another weak generator, especially under a crowded hand.
            if (boss && passive && !b.kill && !urgent && !h.protectedFusion)
            {
                bool hard = h.earth >= 0 || h.enhance || h.web || h.late || h.wall || h.fusion;
                if (id == C_ECSTATIC_SCHOLAR && fused && boosted && !b.noHeal && f.maxHP - f.hp >= 8 &&
                   f.energy >= 2 && f.space >= 2 && (f.held == 0)) v += 5;
                if (body && (x[22] != 0) && !b.noHeal && f.maxHP - f.hp >= 10 && enemy &&
                   a[6] > f.foe[j].shield && f.foe[j].hp >= 10 && (b.thorn[j] == 0)) v += 6;
                if (body && f.held >= 2 && f.subject >= 5 && cost == 1 && (f.love == 0) && enemy && !f.foe[j].minion &&
                   h.stock >= 7 && (f.energy <= 2 || (f.space == 0)) && !b.againstKing) v += 3;
                if (hard && h.pressure > 0 && (body || freeBody) && a[6] >= 9 && !f.canFuse) v += 3;
                if (hard && id == C_ENAMORED_RESEARCHER && h.stock >= 9 && f.held >= 2 && (x[22] == 0) &&
                   !h.armor && (f.shop == 0) && f.space <= 2) v -= 6;
                if (hard && (f.shop != 0) && (h.pressure == 0) && (grant || paid) && f.energy >= cost &&
                   f.space >= 1 && (f.energy >= 2 || cost == 0) && h.stock < 6 && f.hand < 7) v += 1.7f;
            }
            return v;
        }
    } // namespace rivals

    internal static int rival_pass(int n, int m, int[] header, int[][] ti, float[][] tf,
                             int[][] ci, float[][] cf, float[][] meta,
                             float[][] @out, float[][]? info)
    {
        int e = focus_pass(n, m, header, ti, tf, ci, cf, meta, @out, info);
        if ((e != 0) || header[1] != 1 || m < 2 || m > Planning.MaxActions) return e;
        Planning.Frame f = new();
        if (!Planning.inspect(f, n, m, header, ti, tf, ci, cf, meta)) return 0;
        if (!f.boss && !f.earth && !f.king) return 0;
        var b = Battle.inspect(f, n, m, ti, tf, ci, cf, meta, @out);
        var h = Rivals.observe(f, n, m, ti, tf, ci, cf, meta);
        for (int i = 0; i < m; i++)
        {
            int s = ci[i][1], r = Math.Max(0, s), id = s >= 0 ? ti[s][1] : 0;
            @out[i][Score] = Rivals.adjust(f, b, h, ci[i][0], id, f.enemy(ci[i][2]), tf[r], cf[i],
                                         s >= 0 && Planning.flag(n, ti, s, M_SUPER_EVOLVED),
                                         s >= 0 && Planning.flag(n, ti, s, M_FUSED), @out[i][Score]);
            if (!float.IsFinite(@out[i][Score])) return 16;
        }
        return 0;
    }
}
