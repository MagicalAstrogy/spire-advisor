// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // chemistry.cc
    // v19 legal-action features. No choice is removed from the distribution.
    // Use the conditional redraw on the source card, never the hidden draw order.

    internal static partial class Chemistry
    {
        internal sealed class Table
        {
            internal int debuffs = 0, susceptible = 0, distinctNames = 0, freeResearcher = 0;
            internal int ready = 0, handAttacks = 0, tokens = 0;
            internal int freeSubjects = 0, bestHit = 0, basics = 0;
            internal bool strikeHits = false, canPlaySephie = false, hasShuriken = false;
            internal bool hasMadcap = false, setup = false, top = false, madcapRefill = false, drainOrDestroy = false;
            internal bool capped = false, cycleRelic = false, boostable = false, protectedFoe = false;
        }

        internal static Table read(Planning.Frame f, Battle.Public b, Tempo.Visible h,
                          int n, int m, int[][] ti, float[][] tf,
                          int[][] ci, float[][] cf, float[][] meta,
                          float[][] @out)
        {
            Table t = new();
            t.debuffs = ((int)(@out[0][DebuffNeed]));
            t.protectedFoe = h.shield || h.halo || b.waiting;
            t.hasShuriken = b.shuriken;
            t.capped = b.againstKing && !b.finish && (b.cap == 0) && !f.field;
            for (int j = 0; j < f.size; ++j)
            {
                if ((f.foe[j].artifact == 0)) ++t.susceptible;
                if (f.foe[j].id == N_DOWNFALL_DRAGON_PHOENIX_BOSS) t.distinctNames = h.next;
            }
            for (int r = 0; r < n; ++r)
            {
                int kind = ti[r][0], id = ti[r][1], z = ti[r][2];
                var x = tf[r];
                if (kind == Relic && z == Ally)
                {
                    if (id == L_UNCEASING_TOP) t.top = true;
                    if (id == L_THE_ABACUS || id == L_LETTER_OPENER || id == L_KUSARIGAMA) t.cycleRelic = true;
                }
                if (kind != Card || z != Hand) continue;
                if (id == C_MADCAP_CONJURATION)
                {
                    t.hasMadcap = true;
                    t.ready = Math.Max(t.ready, (int)x[29]);
                }
                if ((meta[id][Boost] != 0)) t.boostable = true;
                if ((meta[id][Attack] != 0) && (x[24] == 0)) ++t.handAttacks;
                if ((x[22] != 0) || (x[23] != 0)) t.drainOrDestroy = true;
                if (id == C_OBSESSED_TEST_SUBJECT && (x[0] == 0)) ++t.freeSubjects;
                if (id == C_OBSESSED_TEST_SUBJECT || id == C_VOLUNTEER_TEST_SUBJECT) ++t.tokens;
                if ((id == C_DORO_STRIKE || id == C_DORO_DEFENSE || id == C_BLAZE_DESTROYER) && (x[9] == 0)) ++t.basics;
            }
            for (int i = 0; i < m; ++i)
            {
                int k = ci[i][0], s = ci[i][1];
                if (k != Play || s < 0) continue;
                int id = ti[s][1], j = f.enemy(ci[i][2]);
                var a = cf[i];
                var x = tf[s];
                if (a[6] > 0 && j >= 0 && (b.thorn[j] == 0) && !t.protectedFoe)
                {
                    t.bestHit = Math.Max(t.bestHit, (int)a[6]);
                    t.strikeHits |= (id == C_DORO_STRIKE && a[6] > f.foe[j].shield);
                }
                if (id == C_SEPHIE_MAVEN_CONVICT) t.canPlaySephie = true;
                if (id == C_ARCANE_ITEM_SHOP || id == C_GUILD_ASSEMBLY || id == C_SEPHIE_MAVEN_CONVICT ||
                   id == C_ARULUMAYA_MYSTIC_SEER) t.setup = true;
                if (id == C_MADCAP_CONJURATION && a[13] >= 4) t.madcapRefill = true;
                if (id == C_ENAMORED_RESEARCHER && x[0] <= a[12]) ++t.freeResearcher;
            }
            return t;
        }

        internal static float adjust(Planning.Frame f, Battle.Public b, Tempo.Visible h,
                          Table t, int k, int id, int j, float[] x, float[] a,
                          float[] attr, bool super, bool fused, float score)
        {
            bool play = k == Play;
            bool direct = play && j >= 0 && (b.thorn[j] == 0) && !t.protectedFoe;
            bool attack = (attr[Attack] != 0) && (x[24] == 0);
            bool safe = f.hp >= f.incoming + 9;
            bool critical = f.incoming >= f.hp;
            bool costly = x[0] > a[12];
            bool draw = Battle.recycle(id) || id == C_MAGIC_MISSILE || id == F_FLASH_OF_STEEL;
            bool danger = b.againstKing || (f.hive != 0) || f.field || f.crystal || h.halo || h.grim;
            bool sick = b.anthem || f.field || b.limit < 3 || b.waiting;
            bool kill = play && (a[14] != 0) && (j < 0 || (b.thorn[j] == 0)) && !t.protectedFoe && (!b.againstKing || b.finish);
            bool doubleReady = ((t.ready & 1) != 0);
            // Finish useful attacks before the 192-decision per-turn guard. A spell
            // that deals real damage can continue longer than an empty draw loop.
            if (kill && f.played >= 65) return Math.Max(score, 159f);
            if (f.played >= 112)
            {
                if (f.played < 128 && direct && a[6] > 0 && !t.capped && a[6] > f.foe[j].shield)
                    return 135 + Math.Min(20f, a[6]);
                if (f.played < 122 && play && f.incoming > 0 && a[10] < f.incoming && !h.grim) return 126;
                if (k == Potion && critical && (id == P_GHOST_IN_A_JAR || id == P_BLOOD_POTION)) return 134;
                return k == End ? 99f : Math.Min(2f, score);
            }
            if (play && draw && (a[6] == 0) && (a[8] == 0) && (a[13] == 0) && t.top && b.cycle == 0 &&
               !b.damagingDraw && !t.cycleRelic && f.played >= 10 && (f.gap == 0) &&
               (t.debuffs == 0) && !b.sealEnergy && !f.axe && !t.boostable) return Math.Min(score, -75f);
            if (kill || sick || b.kill || t.protectedFoe || t.capped) return score;
            float v = score;
            if (t.hasMadcap && id == C_MADCAP_CONJURATION)
            {
                if (k == Evolve) return Math.Min(v, -22f);
                if (k == Super && ((x[29] != 0) || f.keep || (f.schol != 0) || b.know)) return Math.Min(v, -21f);
                if (play)
                {
                    int ready = (int)x[29];
                    bool refresh = (((ready & 2)) != 0) && a[13] >= 3;
                    bool curse = (((ready & 1)) != 0) && (t.susceptible != 0);
                    bool enough = curse && (t.debuffs != 0) && t.debuffs <= 2 * t.susceptible;
                    bool budget = !costly || f.energy >= 2;
                    if (!refresh)
                    {
                        // Discarding everything is sometimes a safe way to finish
                        // a seal after blocking. Do not leave the hand empty when
                        // we still need it for defence or to play an engine.
                        if (enough && !critical && !t.setup && !t.drainOrDestroy && f.incoming <= 4 &&
                           f.hp >= 20 && f.energy <= 1) return Math.Max(v, 48f);
                        return Math.Min(v, -40f);
                    }
                    if (curse && !t.drainOrDestroy && budget && f.played < 9 && !h.phoenix)
                    {
                        if (enough && (safe || f.incoming <= 6)) return Math.Max(v, 77f);
                        if ((t.debuffs != 0) && !t.setup && safe) return Math.Max(v, 46f);
                        if (f.size >= 2 && f.incoming >= 7 && !t.setup) return Math.Max(v, 35f);
                    }
                    if (!t.drainOrDestroy && !t.setup && (t.tokens == 0) && t.basics >= 2 && budget && !h.phoenix)
                        v = Math.Max(v, curse ? 29f : 15f);
                    if (t.drainOrDestroy || (t.freeSubjects != 0) || t.setup) v -= 20;
                }
            }
            if (t.hasMadcap && (t.debuffs != 0) && !b.againstKing && !critical && f.turn <= 6 && !h.phoenix)
            {
                if (t.madcapRefill && !doubleReady && t.handAttacks == 1 && (t.freeResearcher != 0) && (f.space != 0) &&
                   play && id == C_ENAMORED_RESEARCHER && !costly) v = Math.Max(v, 39f);
                if (t.madcapRefill && doubleReady && t.handAttacks == 2 && attack && play && (a[7] == 0) &&
                   f.incoming <= 7 && !t.drainOrDestroy && id != C_SEPHIE_MAVEN_CONVICT) v -= 7;
            }
            // A single hostile target has already been fully blocked. Do not
            // spend the last energy on a third basic defence forever. Leave
            // hands with real spellboost, counter damage and other payoffs alone.
            if ((f.incoming == 0) && !danger && !f.boss && !f.elite && (f.shop == 0) && !t.cycleRelic &&
               !f.axe && f.size == 1 && !f.enemyBoost && !t.boostable &&
               t.strikeHits && f.energy == 1 && f.turn >= 5 && !t.setup && !t.drainOrDestroy)
            {
                if (play && id == C_DORO_DEFENSE && costly) v = Math.Min(v, -33f);
                if (direct && id == C_DORO_STRIKE && a[6] >= t.bestHit && (a[8] == 0))
                    v = Math.Max(v, f.turn >= 9 ? 49f : 15f);
            }
            // At four names the next distinct cast costs strength *and* upgrades.
            // With coverage, favour repeat names or an actual hit over a cheap
            // card which cannot reach life behind the enemy's block.
            if (h.phoenix && t.distinctNames == 4 && (f.shop == 0) && !t.hasShuriken && safe &&
               f.strength <= -2 && f.incoming <= 2 && !h.grim)
            {
                if (k == End) v = Math.Max(v, 15f);
                if (direct && (x[27] != 0) && a[6] > 0) v += 8;
                if (play && (x[27] == 0) && (x[22] == 0) && (x[23] == 0) && (a[7] == 0) &&
                   (attr[IsPower] == 0) && id != C_GUILD_ASSEMBLY && id != C_SEPHIE_MAVEN_CONVICT &&
                   id != C_HUMANE_LOVE && id != C_MYSTERIAN_PARTY && id != C_SCOURGE_OF_THE_OMNISCIENT &&
                   id != C_LHYNKAL_WANDERING_FOOL && (!direct || a[6] <= Math.Max(8, f.foe[j].shield)))
                    v = Math.Min(v, -22f);
            }
            // Preserve the three energy for an upgraded Sephie when it can
            // produce three free subjects and the hand has room for all three.
            if (id == C_SEPHIE_MAVEN_CONVICT && !f.field && !h.grim && !b.anthem && t.canPlaySephie && f.space >= 2)
            {
                bool longFight = f.boss || f.elite;
                if (k == Evolve && (x[3] == 0) && !super && f.energy >= 3 && !f.keep && !critical)
                    v = Math.Max(v, longFight ? 43f : 28f);
                if (k == Super && !b.enhanced && f.energy >= 3 && !b.know && !f.keep && (f.schol == 0) &&
                   longFight && f.turn <= 5 && !critical) v = Math.Max(v, 54f);
                if (play && ((x[3] != 0) || super) && f.energy >= 3 && !t.drainOrDestroy && f.turn <= 6 &&
                   f.subject < 5 && (t.freeSubjects == 0) && !critical)
                    v = Math.Max(v, safe ? 31f : 18f);
                if (k == Fuse && !fused && f.energy == 3 && ((x[3] != 0) || super) && !t.drainOrDestroy &&
                   (h.debris == 0) && !critical && f.subject < 5) v = Math.Min(v, -8f);
            }
            return v;
        }
    }

    internal static int chemistry_pass(int n, int m, int[] header, int[][] ti, float[][] tf,
                                int[][] ci, float[][] cf, float[][] meta,
                                float[][] @out, float[][]? info)
    {
        int err = Closing.eval(Closing.Loop, n, m, header, ti, tf, ci, cf, meta, @out, info);
        if ((err != 0) || header[1] != 1 || m < 2 || m > Planning.MaxActions) return err;
        Planning.Frame f = new();
        if (!Planning.inspect(f, n, m, header, ti, tf, ci, cf, meta)) return 0;
        var h = Tempo.calculate(f, n, m, ti, tf, ci, cf, meta);
        var b = Battle.inspect(f, n, m, ti, tf, ci, cf, meta, @out);
        var t = Chemistry.read(f, b, h, n, m, ti, tf, ci, cf, meta, @out);
        for (int i = 0; i < m; ++i)
        {
            int s = ci[i][1], id = s < 0 ? 0 : ti[s][1];
            float old = @out[i][Score];
            float v = Chemistry.adjust(f, b, h, t, ci[i][0], id, f.enemy(ci[i][2]), tf[Math.Max(s, 0)], cf[i], meta[id],
                            s >= 0 && Planning.flag(n, ti, s, M_SUPER_EVOLVED),
                            s >= 0 && Planning.flag(n, ti, s, M_FUSED), old);
            if (!float.IsFinite(v)) return 23;
            @out[i][Score] = v;
            if ((info != null)) info[i][3] = v - old;
        }
        return 0;
    }
}
