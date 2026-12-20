// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // focus.cc
    // Spell and subject loops in compact decks. All counts come from the visible
    // multiset. No ordering of draws, encounter RNG, or sampling state is read.

    internal static partial class Rotation
    {
        internal static bool draws(int id)
        {
            switch (id)
            {
                case C_FORESIGHT:
                case C_INSIGHT:
                case C_MAGIC_MISSILE:
                case C_METAMORPHOSIS_OF_THE_DAWNBLOSSOM:
                case C_STORY_OF_A_LIFETIME:
                case F_FINESSE:
                case F_FLASH_OF_STEEL:
                case C_REAVED_ORDER:
                case C_WOODSONG_HAIKUMASTER:
                case C_FATES_HAND:
                    return true;
            }
            return false;
        }

        internal static bool generator(int id)
        {
            return id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR;
        }

        internal static bool starter(int id)
        {
            return id == C_DORO_STRIKE || id == C_DORO_DEFENSE || id == C_BLAZE_DESTROYER;
        }

        internal sealed class Stock
        {
            internal int spells = 0, ready = 0, outside = 0, attacks = 0, children = 0;
            internal int gen = 0, active = 0, held = 0, offgen = 0;
            internal int strike = 0, bad = 0, bin = 0, burst = 0;
            internal int merchant = 0, usable = 0, handCore = 0, freeDraw = 0;
            internal bool preserve = false, flame = false, freeBody = false, quick = false;
            internal bool motion = false, relentless = false, daze = false, strength = false;
        }

        internal static Stock stock(int n, int m, int[][] ti, float[][] tf,
                                 int[][] ci, float[][] cf, float[][] meta)
        {
            Stock h = new();
            for (int r = 0; r < n; ++r)
            {
                int k = ti[r][0], id = ti[r][1], z = ti[r][2];
                var x = tf[r];
                if (k == Relic && z == Ally)
                {
                    h.preserve |= (id == L_RUNIC_PYRAMID);
                    h.strength |= (id == L_SHURIKEN || id == L_KUNAI || id == L_KUSARIGAMA || id == L_ORNAMENTAL_FAN);
                }
                if (k == Power && z == Enemy)
                {
                    h.daze |= (id == B_PERSONAL_HIVE_POWER || id == B_THORNS_POWER);
                }
                if (k != Card || (z != Hand && z != 4 && z != 5 && z < 16)) continue;
                bool gone = (x[9] != 0) || (x[11] != 0) || (meta[id][IsPower] != 0);
                bool replaces = draws(id) && (x[11] == 0) && x[0] <= 1;
                h.active += (!gone ? 1 : 0);
                h.gen += (generator(id) ? 1 : 0);
                h.spells += (replaces ? 1 : 0);
                h.merchant += (id == C_ARCANE_ITEM_SHOP ? 1 : 0);
                h.burst += (id == C_HUMANE_LOVE || id == C_ENAMORED_RESEARCHER ? 1 : 0);
                h.quick |= (id == C_GUILD_ASSEMBLY && x[3] < 3);
                if (z != Hand)
                {
                    ++h.outside;
                    h.attacks += (int)(((meta[id][Attack] != 0) || (meta[id][Curse] != 0) || (x[24] != 0) ? 1 : 0));
                    h.children += (id == C_VOLUNTEER_TEST_SUBJECT ? 1 : 0);
                    h.offgen += (generator(id) ? 1 : 0);
                    h.bad += (!replaces ? 1 : 0);
                    continue;
                }
                if ((x[9] == 0) && (starter(id) || (x[12] != 0)))
                {
                    ++h.bin;
                    if (id == C_DORO_STRIKE || (id == C_BLAZE_DESTROYER && x[0] >= 2) || (x[12] != 0)) ++h.strike;
                }
                h.ready += (replaces ? 1 : 0);
                h.held += (generator(id) ? 1 : 0);
                h.handCore += (DraftRules.apprentice(id) ? 1 : 0);
                h.freeBody |= (id == C_OBSESSED_TEST_SUBJECT && x[0] == 0);
            }
            for (int i = 0; i < m; i++)
            {
                if (ci[i][0] != Play || ci[i][1] < 0) continue;
                int s = ci[i][1], id = ti[s][1];
                var x = tf[s];
                var a = cf[i];
                if (id == C_ARCANE_ITEM_SHOP) h.usable++;
                if (id == C_VOLUNTEER_TEST_SUBJECT && x[0] == 0) h.motion = true;
                if ((draws(id) || id == C_VOLUNTEER_TEST_SUBJECT) && x[0] == 0) h.freeDraw++;
                if (id == C_ENAMORED_RESEARCHER || id == C_HUMANE_LOVE) h.flame = true;
                if ((id == C_METAMORPHOSIS_OF_THE_DAWNBLOSSOM || id == C_STORY_OF_A_LIFETIME ||
                    id == C_FORESIGHT || id == C_MAGIC_MISSILE || id == C_INSIGHT) && a[13] > 1) h.relentless = true;
            }
            return h;
        }

        internal static float adjust(Planning.Frame f, Stock h, Battle.Public b,
                            int k, int id, float[] attributes, int enemy, float[] x, float[] a,
                            bool fused, bool sup, float value)
        {
            bool hard = f.elite || f.boss;
            bool safe = f.incoming + 3 < f.hp;
            bool punch = (enemy >= 0 || a[6] > 0);
            bool longFight = (f.boss || f.elite || f.king);
            bool crisis = f.incoming >= f.hp && f.incoming > 0;
            bool drained = b.againstKing && !b.finish && !f.field && b.cap == 0;
            bool complete = drained && (b.spill >= 50 || f.played >= 48);
            bool guard = b.block >= 34 || (!f.king && f.incoming == 0);
            int cost = Math.Max(0, (int)x[0]);
            bool limit = f.king && b.limit <= 2;
            bool small = h.active <= 12 || ((f.schol != 0) && h.active < 16);
            bool cycle = h.spells >= 2 || (h.gen != 0) || (f.schol != 0);
            bool clean = h.outside <= 1 || (h.bad == 0);
            bool loop = (f.shop != 0) && (f.hive == 0) && !h.daze && !limit && !(complete && guard) && f.played < 106;
            bool focus = loop && cycle && !complete && (h.outside <= 2 || (h.active <= 12 && h.outside <= 6));
            bool active = f.shop > 0 && (f.hive == 0) && f.played < 100;
            bool useful = !complete || f.incoming > 0;
            bool canRefill = ((h.ready != 0) && (h.outside != 0)) || h.motion || (h.held != 0);
            bool fusion = (f.schol != 0) && (h.bin != 0) && f.canFuse && f.hand > 1;
            bool yield = f.energy > cost || (a[12] != 0) || h.attacks <= 1;
            bool unspent = (f.se > 0 && !f.keep && !h.quick);
            bool super = k == Super, normal = k == Evolve;
            // The first life gives way to an extra attack. Keep all of the
            // original intermission guard and terminal-lethal priorities.
            if (b.waiting || f.size == 0 || (b.kill && (!f.king || b.finish))) return value;
            if (f.played >= 111 && !crisis)
            {
                if (k == End) return 78;
                if (k == Play && a[8] > 0 && f.incoming > 0 && f.played < 125) return 84;
                return Math.Min(value, 9f);
            }
            // At the overflow ceiling, only spend resources that can still improve
            // the next turn, meet a live requirement, or protect the current one.
            if (complete && !crisis && f.incoming == 0 && f.played >= 24 && (guard || f.played >= 68))
            {
                if (k == End) return 73;
                return Math.Min(value, 9f);
            }
            if (k == End || k == Potion || k == Discard) return value;
            float v = value;
            if (k == Fuse)
            {
                if (id == C_ECSTATIC_SCHOLAR && fusion && (h.strike > 0 || f.hand >= 5 || (f.energy == 0) ||
                   f.played < 2 || b.freeBlock >= f.incoming || h.preserve || (f.shop != 0) || (h.merchant != 0)))
                    v = Math.Max(v, (h.strike != 0) ? 41f : 32f);
                if (id == C_SEPHIE_MAVEN_CONVICT && h.bin >= 2 && f.energy >= 1 && !f.field &&
                   (!sup || f.energy >= 4) && (h.usable == 0) && !h.motion)
                    v = Math.Max(v, 35f);
                if (id == C_OBSESSIVE_SCHOLAR && !fused && f.held >= 2 && (f.energy != 0) && f.held > f.energy &&
                   !h.freeBody && h.active >= 9 && !h.daze && !h.preserve) v = Math.Max(v, 19f);
                return v;
            }
            if (super || normal)
            {
                if (id == C_ARCANE_ITEM_SHOP && normal && (x[3] == 0) && (x[9] != 0) && f.turn < 5 && longFight &&
                   (f.shop == 0) && ((h.usable == 0) || (f.energy <= 3 && f.incoming >= 8))) v = Math.Max(v, 23f);
                if (id == C_METAMORPHOSIS_OF_THE_DAWNBLOSSOM && (x[3] == 0) && f.energy >= 1 && (h.bin != 0) && h.outside >= 3
                   && normal && (active || (h.merchant != 0) || (h.handCore == 0))) v = Math.Max(v, 20f);
                if (id == C_STORY_OF_A_LIFETIME && (x[3] == 0) && f.energy >= 1 && h.outside >= 3 && normal && active)
                    v = Math.Max(v, 19f);
                if (id == C_MAGIC_MISSILE && (x[3] == 0) && normal && f.energy >= 1 && (h.handCore == 0) &&
                   (f.energy >= 2 || f.incoming <= 5)) v = Math.Max(v, 13f);
                // The extra draw has to occur before breaking a short chain with an
                // unrelated attack. Save super for a permanent scaling or healing play
                // if the deck cannot yet cycle.
                if (super && active && unspent && small && h.outside >= 2 && !f.field && !limit && !h.relentless &&
                   (id == C_FORESIGHT || id == C_MAGIC_MISSILE || id == C_METAMORPHOSIS_OF_THE_DAWNBLOSSOM ||
                    id == C_STORY_OF_A_LIFETIME) && cost <= f.energy && (h.outside <= 5 || f.energy >= 2))
                    v = Math.Max(v, 44f);
                if (super && id == C_ECSTATIC_SCHOLAR && (f.canFuse || fused) && !b.noHeal &&
                   f.maxHP - f.hp >= 14 && f.energy >= 2 && !f.field && f.subject >= 5 && !f.keep && !h.quick)
                    v = Math.Max(v, 51f);
                return v;
            }
            if (k != Play) return v;
            if (id == C_ARCANE_ITEM_SHOP)
            {
                bool cast = cost == 0 || (cost <= f.energy && ((h.freeDraw != 0) || h.freeBody || h.flame || f.energy >= 4));
                bool smallWorld = small && ((h.spells >= 2 && (h.ready >= 2 || (h.freeDraw != 0) || f.energy >= 4)) ||
                                 ((h.held != 0) && (h.freeDraw != 0) && h.outside <= 1 && (h.attacks == 0)));
                bool late = f.turn >= 4 || ((x[9] != 0) && f.turn > 1);
                if (cost == 0 && !limit) v = Math.Max(v, 38f);
                if (f.shop == 0 && cast && useful && !limit && (safe || f.incoming == 0 || smallWorld))
                {
                    if (cycle && smallWorld && h.outside <= 3 && (f.hive == 0) && (h.freeDraw != 0)) v = Math.Max(v, 56f);
                    else if (small && cycle && (f.incoming <= 7 || ((h.freeDraw != 0) && f.energy >= 4))) v = Math.Max(v, 32f);
                    else if (hard && (late || ((x[3] == 0) && (x[9] != 0))) && f.incoming <= 10 && f.hp >= 30) v = Math.Max(v, 25f);
                    else if (hard && f.hp >= 50 && f.incoming < 20 && ((h.freeDraw != 0) || h.flame) && h.active <= 13)
                        v = Math.Max(v, 16f);
                }
                if ((x[9] == 0) && (f.shop == 0) && !cast && f.turn < 5 && f.incoming >= 8) v = Math.Min(v, -5f);
                return v;
            }
            // The card still occupies a hand slot until the end of the turn. We can
            // give a starter Ethereal and avoid playing it in the meantime.
            if (starter(id) && (x[9] != 0) && ((h.bin != 0) || (f.shop != 0) || (h.merchant != 0) || (f.schol != 0) || (h.burst != 0) || (h.gen != 0)) &&
               (a[7] == 0) && a[10] >= f.incoming && (a[12] == 0) && !crisis) v = Math.Min(v, -15f);
            if (id == C_METAMORPHOSIS_OF_THE_DAWNBLOSSOM && !limit)
            {
                if ((h.bin != 0) && (h.outside >= 2 || h.active >= 9) && f.space >= 1 &&
                   (active || (h.merchant != 0) || (h.burst != 0) || (h.gen != 0) || (f.schol != 0) || h.active >= 13))
                {
                    if (f.energy >= 2 || (a[12] != 0) || f.incoming <= 4 || h.outside <= 3 || crisis)
                        v = Math.Max(v, active ? 30f : (h.strike != 0) ? 19f : 14f);
                }
                else if ((h.bin == 0) && (h.outside == 0) && !active) v = -25;
                else if (h.outside >= 3 && (f.energy >= 2 || a[12] > 0)) v = Math.Max(v, 11f);
            }
            if (id == C_STORY_OF_A_LIFETIME && !limit && h.outside >= 3 &&
               ((h.bin != 0) || f.hand <= 1 || f.energy >= 2) && (f.energy > cost || (a[12] != 0) || (h.handCore == 0)))
                v = Math.Max(v, active ? 24f : 13f);
            if (id == C_ECSTATIC_SCHOLAR && fusion && !fused && !h.motion) v -= 14;
            if (id == C_ECSTATIC_SCHOLAR && !f.field && (fused || !f.canFuse) && !limit && !sup &&
               f.space >= 1 && (h.outside != 0) && (active || f.energy > 1) && (small || h.handCore == 0))
            {
                if (!h.motion && (h.outside <= 3 || h.active >= 11)) v = Math.Max(v, active ? 21f : 13f);
            }
            if (f.shop == 0 || limit || f.played >= 106) return v;
            if (drained && (a[8] == 0) && (a[12] == 0) && (a[13] == 0) && (x[22] == 0) && !h.strength && f.gap <= 0)
                v = Math.Min(v, -12f);
            // A visible short draw/discard cycle can guarantee another draw and
            // another Item Shop refund. Unpowered damage from the shop also counts
            // toward the 8-hit seal. Reserve real block before retaliation.
            if (focus && useful && !h.daze && (!punch || !f.field || b.block >= 8 || (attributes[Attack] == 0)))
            {
                bool fast = draws(id) && (x[11] == 0) && cost <= 1;
                bool defense = id == C_VOLUNTEER_TEST_SUBJECT;
                if (fast && clean && yield && ((b.left == 0) || b.block >= b.pursuit || safe) && !drained)
                {
                    if ((h.spells >= 2 || (h.offgen != 0) || (h.children != 0) || (h.held != 0) || h.motion) &&
                        ((h.outside != 0) || h.ready >= 2 || (h.held != 0) || h.motion))
                    {
                        v = Math.Max(v, id == C_MAGIC_MISSILE ? 61f : cost == 0 ? 58f : 54f);
                        if (enemy >= 0 && f.foe[enemy].minion && (f.main != 0)) v -= 8;
                    }
                }
                else if (fast && h.outside > 0 && ((a[12] != 0) || f.energy > cost || h.attacks <= 1) &&
                          !drained && !(f.field && (a[6] != 0)))
                {
                    if ((id == C_STORY_OF_A_LIFETIME || id == C_METAMORPHOSIS_OF_THE_DAWNBLOSSOM)
                       && h.outside <= 5 && (h.bin != 0) && f.space > 0) v = Math.Max(v, 43f);
                    else if (h.ready >= 2 && h.outside <= 4) v = Math.Max(v, 35f);
                    else if (cost == 0) v = Math.Max(v, 22f);
                }
                if (defense && (cost == 0 || a[12] > 0 || f.incoming > 0) && ((h.outside != 0) || f.incoming > 0))
                {
                    if ((clean || h.outside <= 2) && (h.gen != 0) && (!drained || f.incoming > 0))
                        v = Math.Max(v, 48f + ((a[7] != 0) ? 4 : 0));
                    else if (h.attacks > 0 || (h.held == 0)) v += 6;
                }
                if (generator(id) && h.attacks == 0 && h.outside <= 2 && f.space >= 1 && !drained &&
                   !h.motion && !f.field && !b.anthem && (!crisis || (a[12] != 0) || f.energy > cost))
                    v = Math.Max(v, id == C_OBSESSIVE_SCHOLAR ? 46f : 44f);
                if (starter(id) && !((a[8] != 0) && (drained || crisis || f.incoming > 10)) &&
                   (a[7] == 0) && canRefill && (x[22] == 0)) v = Math.Min(v, -12f);
                if (id == C_ENAMORED_RESEARCHER && (h.held != 0) && h.outside <= 2 && (h.attacks == 0) && f.held >= 2 && !crisis) v -= 8;
            }
            return v;
        }
    }

    internal static int focus_pass(int n, int m, int[] header, int[][] ti, float[][] tf,
                              int[][] ci, float[][] cf, float[][] meta,
                              float[][] @out, float[][]? info)
    {
        int code = adaptive_pass(n, m, header, ti, tf, ci, cf, meta, @out, info);
        if ((code != 0) || header[1] != 1 || m < 2 || m > Planning.MaxActions) return code;
        Planning.Frame f = new();
        if (!Planning.inspect(f, n, m, header, ti, tf, ci, cf, meta)) return 0;
        var h = Rotation.stock(n, m, ti, tf, ci, cf, meta);
        var b = Battle.inspect(f, n, m, ti, tf, ci, cf, meta, @out);
        for (int i = 0; i < m; i++)
        {
            int k = ci[i][0], s = ci[i][1];
            int j = f.enemy(ci[i][2]), r = Math.Max(0, s);
            int id = s < 0 ? 0 : ti[s][1];
            @out[i][Score] = Rotation.adjust(f, h, b, k, id, meta[id], j, tf[r], cf[i],
                                          s >= 0 && Planning.flag(n, ti, s, M_FUSED),
                                          s >= 0 && Planning.flag(n, ti, s, M_SUPER_EVOLVED), @out[i][Score]);
            if (!float.IsFinite(@out[i][Score])) return 15;
        }
        return 0;
    }
}
