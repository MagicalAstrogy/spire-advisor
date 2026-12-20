// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // tempo.cc
    // Frozen action studies on identical public starting hands. No policy arm
    // can edit an observation, generate actions, or read the underlying host.

    internal static partial class Tempo
    {
        internal const int Rescue = 1, Drain = 2, Shop = 4, Volunteers = 8, Subjects = 16, Vulnerable = 32, Thin = 64, Defend = 128, Royal = 256, Pressure = 512;

        internal sealed class Visible
        {
            internal int guild = 0, party = 0, food = 0, core = 0, damage = 0, stocked = 0, burst = 0, healing = 0;
            internal int live = 0, draw = 0, effects = 0, shock = 0, next = 0, @base = 0, debris = 0;
            internal int maxBlock = 0, freeBlock = 0, loss = 0;
            internal bool shield = false, phoenix = false, grim = false, repeat = false, gain = false;
            internal bool fragment = false, drain = false, wantsCharge = false;
            internal bool monarch = false, halo = false;
        }

        internal static bool core(int id)
        {
            return id == C_ENAMORED_RESEARCHER || id == C_HUMANE_LOVE || id == C_ECSTATIC_SCHOLAR ||
                   id == C_SEPHIE_MAVEN_CONVICT || id == C_OBSESSIVE_SCHOLAR || id == C_DEVOTED_RESEARCHER;
        }

        internal static Visible calculate(Planning.Frame f, int n, int m, int[][] ti, float[][] tf,
                              int[][] ci, float[][] cf, float[][] meta)
        {
            Visible h = new();
            h.loss = f.incoming;
            for (int r = 0; r < n; r++)
            {
                int t = ti[r][0], id = ti[r][1], z = ti[r][2];
                var x = tf[r];
                if (t == Creature && z == Enemy)
                {
                    h.phoenix |= (id == N_DOWNFALL_DRAGON_PHOENIX_BOSS);
                    h.monarch |= (id == N_BEELZEBUB_HL);
                }
                if (t == Power && z == Enemy)
                {
                    h.shield |= (id == X_ENEMY_DRAGON_ZOOEY_PROTECTION_POWER);
                    h.halo |= (id == X_DOWNFALL_MYSTERIAN_LINK_POWER && x[23] > 0);
                }
                if (t == Power && z == Ally)
                {
                    h.grim |= (id == B_DOOM_POWER && x[0] >= f.hp);
                    h.gain |= (id == X_YUKISHIMA_MASTER_BIOGRAPHER_POWER || id == B_PANACHE_POWER);
                }
                if (t == Relic && z == Ally)
                {
                    h.repeat |= (id == L_LETTER_OPENER || id == L_SHURIKEN || id == L_KUNAI || id == L_NUNCHAKU);
                }
                if (t == 15 && z == Ally && x[0] == 5) h.next = (int)(x[17]);
                if (t != Card || !(z == Hand || z == 4 || z == 5 || z >= 16)) continue;
                bool once = (x[11] != 0) || (x[9] != 0) || (meta[id][IsPower] != 0);
                if (!once) ++h.live;
                if (id == C_ECSTATIC_SCHOLAR) ++h.healing;
                if (id == C_GUILD_ASSEMBLY && x[3] < 3) ++h.guild;
                if (id == C_MYSTERIAN_PARTY && f.myst < 10) ++h.party;
                if (core(id)) ++h.core;
                if (id == C_HUMANE_LOVE || id == C_ENAMORED_RESEARCHER || id == C_SEPHIE_MAVEN_CONVICT) ++h.burst;
                if (!once && Rotation.draws(id)) ++h.draw;
                if (id == C_ARCANE_ITEM_SHOP) ++h.effects;
                if (z != Hand)
                {
                    if ((x[12] == 0) && (x[16] > 0 || core(id) || (meta[id][Attack] != 0) || id == C_ARCANE_ITEM_SHOP ||
                         id == C_MYSTERIAN_KNOWLEDGE || id == C_MAGIC_MISSILE || id == C_OBSIDIAN_RAVEN)) ++h.damage;
                    if ((meta[id][Attack] != 0) || (meta[id][Curse] != 0) || (x[24] != 0)) ++h.shock;
                    continue;
                }
                if (id == C_OBSESSED_TEST_SUBJECT && x[0] > 0 && (x[22] == 0) && (x[23] == 0) && (x[10] == 0)) ++h.stocked;
                if (id == C_MYSTERIAN_MISSILE || id == C_GREAS_EMBER || id == C_MYSTERIAN_RITE) h.fragment = true;
                if (id == C_ECSTATIC_SCHOLAR && Planning.flag(n, ti, r, M_SUPER_EVOLVED)) h.drain = true;
                bool basic = id == C_DORO_STRIKE || id == C_DORO_DEFENSE || (id == C_BLAZE_DESTROYER && x[0] >= 2);
                bool weak = (x[12] != 0) || basic || id == F_ENTHRALLED || id == F_DAZED || id == F_BURN ||
                          id == C_BEELZEBUB_CHAOS_MATTER_CARD || id == C_BEELZEBUB_FLY_BROOD_CARD ||
                          id == C_DOWNFALL_ENHANCE_PRESSURE;
                if (weak && (x[9] == 0)) ++h.@base;
                if (weak) ++h.debris;
                if (id == C_DORO_STRIKE || id == C_BLAZE_DESTROYER || x[16] > 0 || core(id)) ++h.food;
            }
            for (int i = 0; i < m; i++)
            {
                int s = ci[i][1];
                if (s < 0) continue;
                int k = ci[i][0], id = ti[s][1];
                if (k == Super && id == C_ECSTATIC_SCHOLAR) h.wantsCharge = true;
                if (k != Play) continue;
                var a = cf[i]; var x = tf[s];
                h.loss = Math.Min(h.loss, (int)a[10]);
                if ((x[22] != 0) && a[6] > 0) h.drain = true;
                if (x[0] <= a[12] && a[8] > 0) h.freeBlock = Math.Max(h.freeBlock, (int)a[8]);
                h.maxBlock = Math.Max(h.maxBlock, (int)a[8]);
            }
            return h;
        }

        internal static float score(int study, Planning.Frame f, Visible h, Battle.Public b,
                           int k, int id, int j, float[] x, float[] a, float[] attr,
                           bool super, bool fused, float v)
        {
            bool boss = f.boss || h.monarch;
            bool hard = boss || f.elite;
            bool urgent = f.incoming >= f.hp;
            bool safe = f.incoming <= Math.Max(0, f.hp - 10);
            bool target = j >= 0;
            int cost = Math.Max(0, (int)x[0]);
            bool free = cost <= a[12];
            bool normal = k == Evolve, se = k == Super, play = k == Play, fuse = k == Fuse;
            bool win = (a[14] != 0) && (!h.monarch || b.finish);
            bool strike = id == C_OBSESSED_TEST_SUBJECT;
            bool guard = id == C_VOLUNTEER_TEST_SUBJECT;
            bool grant = id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR;
            bool paid = id == C_HUMANE_LOVE || id == C_ENAMORED_RESEARCHER;
            bool attack = (attr[Attack] != 0) && (x[24] == 0);
            bool kingEnd = b.waiting || (b.againstKing && !b.finish && !f.field && b.cap <= 0);
            bool threatened = f.incoming > 0 && f.incoming > h.freeBlock;
            bool late = f.turn >= 5 || f.strength < 0;
            int missing = Math.Max(0, f.maxHP - f.hp);
            if (win || b.waiting) return v;
            if (((study & Rescue) != 0))
            {
                // A full hand purge can leave nothing capable of damaging even a small foe.
                if (play && id == C_DARIA_DIMENSIONAL_WITCH && (h.damage == 0) && (f.shop == 0) && !h.gain &&
                   h.food > 0 && !urgent) return -56;
                if (h.shield && f.played >= 28 && (b.block >= 80 || (f.incoming == 0) || (h.grim && f.played >= 64)))
                {
                    // With Zooey active all damage is zero, and more block will not
                    // solve lethal Doom. Prefer a real heal, else leave the loop.
                    if (k == Potion && id == P_BLOOD_POTION && h.grim && !b.noHeal) return 95;
                    return k == End ? 76f : Math.Min(5f, v);
                }
                if (h.phoenix && !b.kill && !urgent)
                {
                    if (id == C_ARCANE_ITEM_SHOP && (f.shop == 0))
                    {
                        if (play && ((x[9] != 0) || (cost == 0) || late || h.next >= 3) && safe) return 66;
                        if ((normal || se) && (x[9] != 0) && f.energy < cost && (normal || (h.guild == 0))) return 49;
                    }
                    // Cards already registered by the Phoenix are safe to play again.
                    if (k == End && h.next >= 3 && (f.incoming == 0) && f.turn >= 2)
                        v = Math.Max(v, h.next == 4 ? 9f : 4f);
                    if (play && (x[27] == 0) && (f.incoming == 0) && h.next >= 3 && (a[7] == 0) &&
                       (x[22] == 0) && (x[23] == 0) && (a[12] == 0) && (f.shop == 0) &&
                       id != C_GUILD_ASSEMBLY && id != C_MYSTERIAN_PARTY && id != C_ARULUMAYA_MYSTIC_SEER &&
                       id != C_SCOURGE_OF_THE_OMNISCIENT && id != C_LHYNKAL_WANDERING_FOOL)
                    {
                        if (a[6] <= 6 && !grant && !paid && !h.repeat && !f.drawEngine) v = Math.Min(v, -16f);
                        else if (h.next == 4 && a[6] < 10 && !f.drawEngine && !grant && !paid) v -= 10;
                    }
                    if (play && (x[27] != 0) && a[6] > 2 && (f.incoming == 0)) v += 5;
                }
            }
            if (kingEnd || b.limit <= 1 || h.shield || h.halo || f.played >= 94 ||
               (b.kill && (!h.monarch || b.finish))) return v;
            if (((study & Royal) != 0) && h.monarch)
            {
                // Reserve enough defence for pre-block counters. The three-card
                // edict reacts even to a non-damaging Attack.
                if (play)
                {
                    bool blockedByEdict = b.left == 1 && ((b.edict == 1 && attack) || (b.edict == 2 && (attr[Skill] != 0) && (x[24] == 0)));
                    int response = blockedByEdict ? b.pursuit : 0;
                    if (f.field && f.gap > 0 && a[6] < f.gap)
                    {
                        if (attack && a[6] > 0) response += 4;
                        if ((x[23] != 0) || Battle.afflict(id) || id == C_CRYSTALSPAWN) response += 8;
                    }
                    if (b.anthem && attack && (a[6] != 0)) response += 6;
                    int before = response - b.block;
                    if (response > 0 && before > 0)
                    {
                        if (a[8] <= 0 && h.freeBlock > 0) v -= 18;
                        else if (a[8] <= 0 && f.energy > cost && h.maxBlock > 0) v -= 8;
                        if (before >= f.hp && (a[8] <= 0 || strike)) return -81;
                    }
                    if (f.field && f.gap > 0 && (x[23] != 0) && a[6] < f.gap && !urgent) v = Math.Min(v, -22f);
                    if (!blockedByEdict && a[8] >= 6 && (a[6] == 0) && b.block < 8 &&
                       (f.field || b.anthem || b.left == 1) && free) v = Math.Max(v, 39f);
                    if (f.gap > 0 && f.need == Hits && (f.shop == 0) && id == C_ARCANE_ITEM_SHOP &&
                       (cost == 0 || (f.energy >= 4 && (h.draw != 0) && f.hand >= 5))) v = Math.Max(v, 43f);
                    if (f.gap > 0 && f.need == Energy && a[12] > 0 && cost > 0 && f.energy > 0 && !blockedByEdict) v += 9;
                    if (f.needBlock > 0 && f.need == DebuffsOrBlock && a[8] >= f.needBlock) v += 10;
                    if (id == C_BEELZEBUB_FLY_BROOD_CARD && !f.canFuse && b.enemyHp > 30 && !urgent)
                        v = Math.Max(v, 33f);
                    if (f.need == Attacks && f.gap > 0 && (id == C_OBSESSIVE_SCHOLAR || id == C_DEVOTED_RESEARCHER)) v += 5;
                    if (f.need == Skills && f.gap > 0 && (attr[Skill] != 0) && (x[24] == 0) && free) v += 8;
                }
                if ((se || normal) && b.edict == 3 && b.left > 0 && !urgent &&
                   (h.guild == 0) && id != C_DORO_STRIKE && id != C_DORO_DEFENSE) v += 7;
            }
            if (b.limit <= 2 || f.field) return v;
            if (((study & Drain) != 0) && !b.noHeal && (h.healing != 0) && !b.anthem)
            {
                // The fused Scholar's drain needs one energy for the scholar and
                // usually another for the subject. Normal evolution would spend the
                // only evolution action this turn.
                bool avoid = urgent && f.incoming > f.hp + 14 && h.loss < f.hp;
                bool first = missing >= 9 || (boss && f.turn >= 2);
                if (!avoid && (h.guild == 0))
                {
                    if (se && id == C_ECSTATIC_SCHOLAR && first && (f.canFuse || fused) &&
                       f.energy >= 2 && f.space >= 1) v = Math.Max(v, 57f);
                    if (normal && id == C_ECSTATIC_SCHOLAR && h.wantsCharge && missing >= 9) v = -30;
                    if (se && id != C_ECSTATIC_SCHOLAR && id != C_GUILD_ASSEMBLY && id != C_SCOURGE_OF_THE_OMNISCIENT &&
                       !urgent && first && f.turn <= 5 && !h.drain) v = Math.Min(v, -21f);
                }
                if (fuse && id == C_ECSTATIC_SCHOLAR && first && !fused &&
                   (((h.@base) != 0) || (h.stocked != 0) || (h.debris != 0) || (super && f.hand >= 3 && f.energy >= 2))) v = Math.Max(v, 50f);
                if (play && id == C_ECSTATIC_SCHOLAR && super && fused && missing >= 6 && f.energy >= 2 &&
                   f.space > 0 && !avoid) v = Math.Max(v, 43f);
                if (play && strike && target && (x[22] != 0) && (b.thorn[j] == 0) && missing >= 4)
                {
                    int heal = Math.Max(0, Math.Min(f.foe[j].hp, Math.Min(missing, (int)a[6] - f.foe[j].shield)));
                    if (heal >= 5 && !h.fragment && (f.love == 0)) v = Math.Max(v, 28f + .36f * heal);
                    if (heal == 0 && (a[7] == 0) && !urgent) v -= 12;
                }
            }
            if (((study & Shop) != 0) && !b.anthem && !urgent && hard)
            {
                bool merchant = id == C_ARCANE_ITEM_SHOP;
                bool seer = id == C_ARULUMAYA_MYSTIC_SEER;
                bool affordable = f.energy > cost || h.freeBlock >= f.incoming || !threatened;
                bool charge = free || f.energy >= 4 || h.shock <= 2 || h.draw >= 2;
                if (play && merchant && (f.shop == 0))
                {
                    if (free || ((x[9] != 0) && (affordable || safe) && (f.incoming <= 18 || h.live <= 11)))
                        v = Math.Max(v, 52f);
                    else if ((affordable || f.incoming <= 6) && charge && f.turn <= 3)
                        v = Math.Max(v, 37f);
                }
                if (normal && merchant && (x[9] != 0) && (f.shop == 0) && (cost > f.energy || !affordable)) v = Math.Max(v, 46f);
                if (se && merchant && (x[9] != 0) && (f.shop == 0) && (h.guild == 0) && f.energy < cost && (h.healing == 0)) v = Math.Max(v, 35f);
                if (play && seer && !f.drawEngine && (safe || (x[9] != 0)) && (affordable || f.incoming <= 12))
                    v = Math.Max(v, 44f);
                if ((se || normal) && seer && (x[9] != 0) && !f.drawEngine && (h.guild == 0) &&
                   (f.energy <= 1 || threatened)) v = Math.Max(v, 49f);
                if (se && id == C_MYSTERIAN_PARTY && f.myst < 8 && (h.guild == 0) && f.turn <= 4)
                    v = Math.Max(v, 45f);
                if (play && id == C_GUILD_ASSEMBLY && x[3] >= 3 && f.space >= 1) v = Math.Max(v, 55f);
                if (play && (id == C_ECSTATIC_SCHOLAR || Rotation.draws(id)) && (f.hive == 0) && (f.shop != 0) &&
                   h.shock < 2 && h.live <= 10 && f.space >= 1 && (f.energy > cost || free))
                    v = Math.Max(v, 32f);
            }
            if (((study & Thin) != 0) && !b.anthem)
            {
                if (fuse && id == C_ECSTATIC_SCHOLAR && (((h.@base) != 0) || (h.debris != 0) || (h.stocked != 0)) && f.hand >= 2)
                    v = Math.Max(v, 56f);
                if (fuse && id == C_SEPHIE_MAVEN_CONVICT && (h.@base >= 2 || ((h.debris != 0) && h.live >= 11)) &&
                   f.energy >= 1 && (!super || f.energy >= 4) && !f.canFuse) v = Math.Max(v, 39f);
                if (fuse && id == C_OBSESSIVE_SCHOLAR && h.stocked > 0 && !fused &&
                   (f.energy != 0) && f.held >= 1 && f.hand >= 3) v = Math.Max(v, 32f);
                if (play && id == C_ECSTATIC_SCHOLAR && f.canFuse && !fused && (h.debris != 0)) v = -12;
                if (play && id == C_METAMORPHOSIS_OF_THE_DAWNBLOSSOM && ((h.@base) != 0) && f.space >= 1 &&
                   (f.energy >= 2 || free) && !urgent) v = Math.Max(v, 26f);
            }
            if (((study & Volunteers) != 0) && !b.anthem && !urgent)
            {
                if (se && grant && (h.guild == 0) && !f.keep && f.energy > 0 && f.space >= 2 && f.turn <= 5)
                    v = Math.Max(v, id == C_OBSESSIVE_SCHOLAR ? 48f : 39f);
                if (play && grant && f.space >= 1 && (f.hive == 0))
                {
                    if (h.repeat || super || f.volunteer >= 3 || (h.burst == 0) || (f.shop != 0)) v += 10;
                    else if (f.turn < 4 && !threatened && f.space > 1) v += 7;
                    if (id == C_OBSESSIVE_SCHOLAR && super && f.space >= 2) v = Math.Max(v, 28f);
                }
                if (play && guard && (cost == 0) && f.space >= 1 && (f.volunteer < 3 || !h.fragment)) v += 6;
            }
            if (((study & Subjects) != 0) && !b.anthem && !urgent)
            {
                if (se && (h.guild == 0) && !f.keep && (h.party == 0) && f.energy > 0 && f.space >= 1 &&
                   (id == C_HUMANE_LOVE || (id == C_ENAMORED_RESEARCHER && (f.love == 0))) && f.turn <= 4)
                    v = Math.Max(v, id == C_HUMANE_LOVE ? 42f : 35f);
                if ((normal || se) && id == C_SEPHIE_MAVEN_CONVICT && f.energy >= 3 && f.space >= 2 &&
                   (normal || (h.guild == 0)) && !b.enhanced) v = Math.Max(v, 48f);
                if (play && id == C_SEPHIE_MAVEN_CONVICT && f.space >= 2 && (super || (x[3] != 0))) v = Math.Max(v, 34f);
                if (play && id == C_HUMANE_LOVE && f.space >= 1 && (free || f.energy >= 2 || (f.held != 0) || f.subject >= 5)) v += 9;
                if (play && id == C_ENAMORED_RESEARCHER && f.space >= 1 && f.energy > 0 &&
                   ((f.love != 0) || f.held < f.energy) && !h.fragment) v += 7;
                if (play && strike && target && (b.thorn[j] == 0) && !h.fragment && !((f.love != 0) && f.energy >= 2))
                {
                    if ((x[23] != 0)) v += 7;
                    if (f.subject >= 5 || free) v += 4;
                }
                if (play && grant && f.subject >= 5 && f.held >= 2 && f.volunteer < 3 && !h.repeat && (f.shop == 0)) v -= 8;
            }
            if (((study & Vulnerable) != 0))
            {
                if ((se || normal) && id == C_POPPY_MYSTERIAN_SECRETARY && (x[3] == 0) && (f.space != 0) &&
                   (normal || ((h.guild == 0) && (h.healing == 0) && (h.party == 0)))) v = Math.Max(v, 32f);
                if (play && id == C_POPPY_MYSTERIAN_SECRETARY && free && f.space >= 1 && !b.anthem) v += 9;
                if (play && (id == C_MYSTERIAN_MISSILE || id == C_MYSTERIAN_RITE) && target && (b.thorn[j] == 0) &&
                   !f.foe[j].minion && !f.foe[j].vulnerable && (f.foe[j].artifact == 0) && !b.anthem &&
                   (free || f.energy >= 2) && (safe || !threatened || f.held > 0)) v = Math.Max(v, 41f);
                if (play && id == C_GREAS_EMBER && target && !f.foe[j].minion && (f.hive == 0) &&
                   (free || f.energy >= 2) && !urgent && !h.monarch) v = Math.Max(v, 32f);
                if (play && strike && (x[23] != 0) && target && !f.foe[j].minion && (f.foe[j].artifact == 0) &&
                   (b.thorn[j] == 0) && a[6] > f.foe[j].shield && !h.fragment && !b.anthem) v += 7;
            }
            if (((study & Defend) != 0) && threatened)
            {
                float improvement = f.incoming - a[10];
                if (play && improvement >= 3 && (a[14] == 0) && !b.anthem)
                {
                    if (free && (a[6] <= 0 || !target || (b.thorn[j] == 0)) && f.incoming >= 7) v += 7;
                    if (a[10] < f.hp && urgent && f.energy <= cost) v += 9;
                    if (a[10] <= 2 && a[8] >= 6 && (guard || strike || id == C_MYSTERIAN_CIRCLE) && !h.fragment) v += 4;
                }
                if (play && !free && !paid && !grant && !strike && !guard && (a[7] == 0) &&
                   a[10] >= f.incoming && (a[8] == 0) && (a[13] == 0) && !h.monarch && h.loss < f.incoming - 4) v -= 6;
                if (play && id == C_BELL_WITCH && (f.energy != 0) && f.space >= 1 && f.incoming >= 5 && !h.monarch) v += 5;
                if (play && id == C_DEVOTED_RESEARCHER && f.energy >= 2 && f.space >= 1 && f.incoming >= 10 && !b.anthem) v += 4;
            }
            if (((study & Pressure) != 0) && boss && !urgent && target && (f.foe[j].artifact == 0) && !b.anthem)
            {
                if (play && a[6] > 0 && !f.foe[j].minion && h.monarch && !f.field && (b.thorn[j] == 0) &&
                   (free || f.incoming <= 4) && !h.fragment && !h.grim) v += 3;
                if (play && a[6] > 0 && !f.foe[j].minion && !f.crystal && !f.earth &&
                   (b.thorn[j] == 0) && !h.monarch && f.incoming <= Math.Max(f.hp / 3, 9)) v += 6;
                if (play && id == C_LHYNKAL_WANDERING_FOOL && !f.foe[j].minion &&
                   f.foe[j].hp > f.foe[j].doom && !f.field) v = Math.Max(v, 27f);
            }
            return v;
        }

        internal static int apply(int study, int n, int m, int[] header, int[][] ti, float[][] tf,
                         int[][] ci, float[][] cf, float[][] meta,
                         float[][] @out, float[][]? info)
        {
            int code = rival_pass(n, m, header, ti, tf, ci, cf, meta, @out, info);
            if ((code != 0) || header[1] != 1 || m < 2 || m > Planning.MaxActions) return code;
            Planning.Frame f = new();
            if (!Planning.inspect(f, n, m, header, ti, tf, ci, cf, meta)) return 0;
            var h = calculate(f, n, m, ti, tf, ci, cf, meta);
            var b = Battle.inspect(f, n, m, ti, tf, ci, cf, meta, @out);
            for (int i = 0; i < m; ++i)
            {
                int s = ci[i][1], r = Math.Max(0, s), id = s < 0 ? 0 : ti[s][1];
                float before = @out[i][Score];
                @out[i][Score] = score(study, f, h, b, ci[i][0], id, f.enemy(ci[i][2]), tf[r], cf[i], meta[id],
                                    s >= 0 && Planning.flag(n, ti, s, M_SUPER_EVOLVED),
                                    s >= 0 && Planning.flag(n, ti, s, M_FUSED), before);
                if (!float.IsFinite(@out[i][Score])) return 17;
                if ((info != null)) info[i][3] = @out[i][Score] - before;
            }
            return 0;
        }
    }
}
