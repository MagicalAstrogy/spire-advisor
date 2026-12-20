// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // adaptive.cc
    // v10. Use the displayed Guard/Ambush rules, real damage just before
    // redirection, and the public stock of one-use subjects. Only prior logits
    // change. Source, target, legality, and native outcomes stay with the host.

    internal static partial class FocusRules
    {
        internal sealed class Board
        {
            internal int owner = -1, leader = -1, guards = 0, summons = 0, subjects = 0, reserve = 0;
            internal int minLoss = 0, defense = 0;
            internal bool[] guard = new bool[Planning.MaxEnemies], ambush = new bool[Planning.MaxEnemies];
            internal bool artifact = false, puppet = false, royal = false, canHit = false;
            internal bool scaling = false, draws = false, professor = false;
        }

        internal static Board examine(Planning.Frame f, int n, int m, int[][] ti, float[][] tf,
                             int[][] ci, float[][] cf)
        {
            Board b = new();
            int bestPosition = 100, ma = 0;
            b.minLoss = f.incoming;
            for (int e = 0; e < f.size; e++)
            {
                var foe = f.foe[e];
                if (foe.minion) { b.summons++; continue; }
                b.artifact |= (foe.id == N_DOWNFALL_PORTAL_ARTIFACT || foe.id == N_DOWNFALL_PORTAL_ARTIFACT_ACT_ONE);
                b.puppet |= (foe.id == N_DOWNFALL_PORTAL_PUPPET || foe.id == N_DOWNFALL_PORTAL_DESTRUCTION);
                b.royal |= (foe.id == N_DOWNFALL_ROYAL_ACT_ONE || foe.id == N_DOWNFALL_ROYAL_TREASURE ||
                           foe.id == N_DOWNFALL_ROYAL_ENHANCE || foe.id == N_DOWNFALL_ROYAL_RALLY);
                if (foe.maxHP > ma) { b.leader = e; ma = foe.maxHP; }
            }
            for (int r = 0; r < n; r++)
            {
                var x = tf[r];
                int kind = ti[r][0], id = ti[r][1], z = ti[r][2];
                if (z == Enemy && kind == Power && id == X_DOWNFALL_SOLDIER_RULES_POWER)
                {
                    int j = f.enemy(ti[r][3]);
                    if (j < 0) continue;
                    b.ambush[j] = x[25] > 0;
                    b.guard[j] = x[24] > 0 && !b.ambush[j];
                    if (b.guard[j])
                    {
                        b.guards++;
                        if (x[27] < bestPosition) { b.owner = j; bestPosition = (int)x[27]; }
                    }
                }
                if (kind == Power && z == Ally)
                {
                    b.professor |= (id == X_SPELLBOUND_PROFESSOR_SUPER_POWER);
                    b.draws |= (id == X_ARULUMAYA_MYSTIC_SEER_POWER);
                }
                if (kind == Relic && z == Ally) b.scaling |= (id == L_KUNAI || id == L_SHURIKEN || id == L_KUSARIGAMA);
                if (kind == Card && (z == Hand || z == 4 || z == 5 || z >= 16))
                {
                    if (id == C_OBSESSED_TEST_SUBJECT)
                    {
                        ++b.subjects;
                        if (z == Hand && x[0] > 0) ++b.reserve;
                    }
                }
            }
            for (int i = 0; i < m; i++)
            {
                int k = ci[i][0], s = ci[i][1];
                if (k != Play || s < 0) continue;
                var a = cf[i];
                b.minLoss = Math.Min(b.minLoss, (int)a[10]);
                if (b.leader >= 0 && ci[i][2] == f.foe[b.leader].row && a[6] > 0) b.canHit = true;
                if (a[8] > 0)
                {
                    bool first = true;
                    for (int y = 0; y < i; y++) if (ci[y][0] == Play && ci[y][1] == s) { first = false; break; }
                    if (first) b.defense += (int)a[8];
                }
            }
            return b;
        }
    }

    internal static int adaptive_pass(int n, int m, int[] header, int[][] ti, float[][] tf,
                            int[][] ci, float[][] cf, float[][] meta,
                            float[][] @out, float[][]? info)
    {
        int code = cycle_pass(n, m, header, ti, tf, ci, cf, meta, @out, info);
        if ((code != 0) || header[1] != 1 || m < 2 || m > Planning.MaxActions) return code;
        Planning.Frame f = new();
        if (!Planning.inspect(f, n, m, header, ti, tf, ci, cf, meta)) return 0;
        var b = FocusRules.examine(f, n, m, ti, tf, ci, cf);
        if (f.king && !f.field && f.played >= 14 && f.incoming <= 0)
        {
            var state = Battle.inspect(f, n, m, ti, tf, ci, cf, meta, @out);
            // The visible Vessel budget is depleted. Once the overflow is
            // full, even an endless loop of free attackers cannot chip away
            // at this life. Give the next turn its new damage budget.
            if (state.againstKing && !state.waiting && !state.finish && state.cap == 0 &&
               (state.spill >= 50 || f.played >= 32) && (f.gap <= 0 || f.played >= 80) &&
               (state.block >= 35 || f.played >= 56))
            {
                for (int i = 0; i < m; i++)
                {
                    if (ci[i][0] == End) @out[i][Score] = 66;
                    else @out[i][Score] = Math.Min(@out[i][Score], 8f);
                }
                return 0;
            }
        }
        bool clash = (b.royal || b.puppet || b.artifact) && (b.summons != 0) && b.leader >= 0;
        bool racing = b.artifact || b.puppet;
        bool survives = b.minLoss < f.hp && (f.incoming < 13 || f.incoming <= b.defense || b.minLoss + 15 < f.hp);
        bool builds = b.scaling || (f.shop != 0) || b.draws;
        bool surplus = b.subjects >= 9 || b.reserve >= f.energy + 2 || (b.subjects >= 6 && f.energy <= 1);
        // Cases with 90+ turns used hundreds of hand slots on unplayed tokens.
        // Respect engines which benefit from an extra attack, even at zero mana.
        bool overstock = b.subjects >= 16 && (b.reserve > 0 || f.energy <= 1);
        for (int i = 0; i < m; i++)
        {
            int k = ci[i][0], s = ci[i][1], d = ci[i][2];
            if (s < 0) continue;
            int id = ti[s][1], j = f.enemy(d);
            ref float v = ref @out[i][Score];
            var a = cf[i];
            var x = tf[s];
            if (k == Play && surplus && (a[14] == 0))
            {
                if (id == C_ENAMORED_RESEARCHER && (x[22] == 0) && !f.field)
                {
                    if (overstock && !builds && (f.love == 0)) v = -25;
                    else if (overstock && f.played > 3) v = Math.Min(v, -8f);
                    else if ((f.energy == 0) && !builds) v = -27;
                    else if ((f.love == 0) && (x[3] == 0) && b.reserve >= f.energy) v -= 7;
                }
                if (id == C_OBSESSED_TEST_SUBJECT && a[6] > 0 && f.subject >= 5 && !f.field && v > -12)
                {
                    if ((f.love == 0) || f.energy < 2 || f.space <= 1) v += overstock ? 9f : 2f;
                    if ((x[23] != 0) && j >= 0 && f.foe[j].shield < a[6] && !f.foe[j].minion) v += 3;
                }
                if (id == C_HUMANE_LOVE && (f.held != 0) && (x[3] != 0) && f.space > 0 && !f.field && f.energy > 1) v += 3;
                if (id == C_DEVOTED_RESEARCHER && f.subject >= 5 && f.volunteer < 3 && b.reserve >= 2 &&
                   !b.scaling && (f.shop == 0) && f.turn > 4) v -= 6;
                if (id == C_OBSIDIAN_RAVEN && f.subject >= 5 && b.reserve > 0 && f.energy <= 2 && (f.shop == 0)) v -= 6;
            }
            if (k == Fuse && id == C_ECSTATIC_SCHOLAR && b.subjects >= 10 && f.held >= 2 &&
               f.turn >= 4 && f.hand > 4 && !f.king) v = Math.Max(v, 14f);
            if (k != Play || j < 0) continue;
            if (b.ambush[j] && a[6] > 0) { v = -42; continue; }
            if (j == b.leader && (b.guards != 0) && a[6] > 0 && (meta[id][Attack] != 0))
            {
                // Targeting the leader can exhaust the attack on leader block.
                // Targeting the guard takes it off the board for later attacks.
                v = Math.Min(v, a[10] < f.incoming ? 6f : -3f);
            }
            if (b.guard[j] && a[6] > 0)
            {
                v += (a[7] != 0) ? 9 : 6;
                if (j == b.owner && b.guards > 1) v += 1;
                continue;
            }
            if (!clash || (b.guards != 0) || !b.canHit || j < 0 || f.earth || f.crystal) continue;
            var main = f.foe[b.leader];
            bool leader = j == b.leader;
            bool secondary = f.foe[j].minion;
            bool danger = f.incoming >= f.hp && b.minLoss >= f.hp * .5f;
            bool big = a[6] >= 12 || ((x[23] != 0) && a[6] > 0);
            bool force = racing && survives && (f.turn >= 3 || f.subject >= 4 || f.dex >= 5);
            bool usefulKill = (a[7] != 0) && a[10] < f.incoming;
            if (id == C_LHYNKAL_WANDERING_FOOL || id == C_SCOURGE_OF_THE_OMNISCIENT)
            {
                if (leader && (main.artifact == 0) && main.hp > main.doom) v += 6;
                else if (secondary) v -= 10;
            }
            if ((a[6] == 0)) continue;
            if (secondary && (a[14] == 0))
            {
                // Attacking an unguarded minion may still be the best way to
                // survive, drain HP or prevent a lethal attack from the board.
                if ((x[22] != 0) && f.hp < f.maxHP - 9 && main.shield >= a[6]) continue;
                if (!usefulKill && survives) v -= force ? 16 : big ? 9 : 3;
                else if (!danger && force && (f.incoming < 8 || b.defense >= f.incoming)) v -= 11;
                else if (!danger && (f.incoming == 0) && b.royal && big) v -= 5;
            }
            if (leader && !danger && survives)
            {
                if (force) v += f.turn > 10 ? 10f : 6f;
                if ((x[23] != 0) && (main.artifact == 0) && main.hp > main.doom && main.shield < a[6]) v += 4;
                if (big && b.royal && main.shield < a[6] && f.incoming <= b.defense) v += 5;
                if (id == C_MYSTERIAN_MISSILE && !main.vulnerable && f.energy > 0 && big) v += 3;
            }
            if (!float.IsFinite(v)) return 14;
        }
        return 0;
    }
}
