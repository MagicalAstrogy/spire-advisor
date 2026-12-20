// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // closing.cc
    // Additional experiments using only the current public entities, hand and
    // legal play previews. The learned policy still compares all candidates.

    internal static partial class Closing
    {
        internal const int Loop = 1, Clock = 2, Establish = 4, Open = 8, Engines = 16, Accelerate = 32, Intercept = 64, Rush = 128, Reach = 256, Cover = 512, PotionUse = 1024, Late = 2048;

        internal sealed class Board
        {
            internal int primary = -1, spare = 0, bossHp = 0, active = 0;
            internal int ritual = 0, burn = 0, play = 0, hit = 0, best = 0, first = 0, refill = 0;
            internal int bossBlock = 0, leaders = 0;
            internal int staff = 0, keeper = 0, dangerous = 0;
            internal bool twin = false, earth = false, energy = false;
            internal bool ready = false, powerReady = false, full = false, back = false;
            internal bool trumps = false, damageLoop = false, blockLoop = false;
            internal bool target = false, doubleHit = false, exposed = false;
        }

        internal static Board read(Planning.Frame f, Battle.Public b, Tempo.Visible h,
                          FocusRules.Board u, int n, int m, int[][] ti, float[][] tf,
                          int[][] ci, float[][] cf)
        {
            Board t = new();
            t.primary = u.leader;
            t.damageLoop = b.damagingDraw && (!b.againstKing || b.finish || f.field || b.cap > 0);
            for (int j = 0; j < f.size; ++j)
            {
                var foe = f.foe[j];
                if (!foe.minion) ++t.leaders;
                if (foe.id == N_DOWNFALL_RUNE_EARTH || foe.id == N_DOWNFALL_RUNE_CRYSTAL) t.earth = true;
                if (foe.id == N_DOWNFALL_RUNE_MYSTERIAN || foe.id == N_DOWNFALL_MYSTERIAN_GREA ||
                   foe.id == N_DOWNFALL_RUNE_MYSTERIAN_FUSION) t.twin = true;
                t.dangerous += (foe.id == N_DOWNFALL_ROYAL_ENHANCE || foe.id == N_DOWNFALL_PORTAL_ARTIFACT ||
                             foe.id == N_DOWNFALL_ROYAL_RALLY || foe.id == N_DOWNFALL_NIGHTMARE_MIDRANGE ? 1 : 0);
                if (!foe.minion) t.bossHp += foe.hp;
                if (j == t.primary)
                {
                    t.bossBlock = foe.shield;
                    t.exposed = foe.vulnerable;
                }
            }
            for (int r = 0; r < n; ++r)
            {
                int k = ti[r][0], q = ti[r][1], z = ti[r][2];
                var x = tf[r];
                if (k == Power && z == Enemy)
                {
                    if (q == X_BEELZEBUB_OMEN_POWER && (x[11] == 0) && !b.tower && x[12] == Loss && x[13] == 145)
                        t.ritual = 1;
                }
                if (k == Power && z == Ally)
                {
                    if (q == X_ENEMY_ASTAROTH_JUDGMENT_POWER) t.back = true;
                }
                if (k == Relic && z == Ally)
                {
                    t.trumps |= (q == L_KUNAI || q == L_SHURIKEN || q == L_KUSARIGAMA || q == L_ORNAMENTAL_FAN);
                    t.blockLoop |= (q == L_THE_ABACUS);
                }
                if (k != Card || !(z == Hand || z == 4 || z == 5 || z >= 16)) continue;
                if (q == C_GUILD_ASSEMBLY && x[3] < 3 && !Planning.flag(n, ti, r, M_SUPER_EVOLVED)) ++t.keeper;
                if (z != Hand) continue;
                if (q == C_DORO_STRIKE || q == C_DORO_DEFENSE || (q == C_BLAZE_DESTROYER && x[0] >= 1) ||
                   (x[12] != 0) || q == C_BEELZEBUB_CHAOS_MATTER_CARD || q == C_BEELZEBUB_FLY_BROOD_CARD ||
                   q == C_DOWNFALL_ENHANCE_PRESSURE || q == F_BURN) ++t.spare;
                if (q == C_DOWNFALL_ENHANCE_PRESSURE) ++t.burn;
                if (q == C_ARCANE_ITEM_SHOP) ++t.staff;
                if (q == C_OBSESSED_TEST_SUBJECT && x[0] <= 0) ++t.first;
                if (q == C_HUMANE_LOVE && (x[3] != 0)) t.doubleHit = true;
            }
            t.full = b.againstKing && !f.field && !b.finish && (b.cap == 0);
            for (int i = 0; i < m; i++)
            {
                int s = ci[i][1], k = ci[i][0];
                if (s < 0 || k != Play) continue;
                int q = ti[s][1], j = f.enemy(ci[i][2]);
                var x = tf[s];
                var a = cf[i];
                ++t.play;
                if (q == C_MYSTERIAN_MISSILE || (q == C_MYSTERIAN_RITE && x[0] <= a[12])) t.ready = true;
                if (q == C_ARCANE_ITEM_SHOP) t.powerReady = true;
                t.energy |= (a[12] > x[0]);
                if (q == C_MYSTERIAN_PARTY || q == C_GUILD_ASSEMBLY) ++t.active;
                if (x[0] <= a[12] && (q == C_VOLUNTEER_TEST_SUBJECT || Rotation.draws(q))) ++t.refill;
                if (j < 0 || (b.thorn[j] != 0) || (a[6] == 0)) continue;
                if (j == t.primary)
                {
                    t.target = true;
                    int harm = (int)(a[6]);
                    if ((x[23] != 0) && harm > t.bossBlock && (f.foe[j].artifact == 0))
                        harm += harm - t.bossBlock;
                    t.best = Math.Max(t.best, harm);
                }
                // Only use the hit count of the main target in potion evaluations.
                if (j == t.primary) t.hit += Math.Max(1, (int)a[5]);
            }
            if (h.shield || h.halo) t.damageLoop = false;
            return t;
        }

        internal static float adjust(int mode, Planning.Frame f, Battle.Public b, Tempo.Visible h,
                      FocusRules.Board u, Board t, int k, int q, int j, float[] x, float[] a,
                      float[] attr, bool evolved, bool fused, bool strings, float v)
        {
            bool play = k == Play, super = k == Super, ordinary = k == Evolve, fuse = k == Fuse;
            bool aim = j >= 0, main = aim && j == t.primary;
            bool foe = aim && (!f.foe[j].minion || (t.leaders == 0));
            bool vulnerable = aim && f.foe[j].vulnerable;
            bool open = foe && (f.foe[j].artifact == 0) && (b.thorn[j] == 0);
            bool protectedNow = h.shield || h.halo;
            bool king = b.againstKing;
            bool lethal = f.incoming >= f.hp;
            int price = Math.Max(0, (int)x[0]);
            int damage = (int)a[6];
            bool free = price <= a[12];
            bool hard = f.boss || f.elite || king;
            bool alive = f.hp > f.incoming + 5;
            bool safe = alive && (f.incoming <= 8 || f.hp > f.incoming + 29);
            bool exposed = king && (f.field || b.anthem || (b.edict != 0));
            bool threat = f.incoming > Math.Min(17, f.hp / 3);
            bool tail = (t.ritual != 0) || (king && b.finish) || t.back;
            bool kill = play && (a[14] != 0) && (!king || b.finish) && !protectedNow;
            bool clear = aim && (b.thorn[j] == 0) && !u.ambush[j];
            bool paid = q == C_OBSESSED_TEST_SUBJECT;
            bool gift = q == C_VOLUNTEER_TEST_SUBJECT;
            bool spawner = q == C_ENAMORED_RESEARCHER || q == C_HUMANE_LOVE;
            bool helpers = q == C_OBSESSIVE_SCHOLAR || q == C_DEVOTED_RESEARCHER;
            bool scaling = q == C_MYSTERIAN_PARTY || q == C_GUILD_ASSEMBLY;
            bool dig = Rotation.draws(q) || gift || q == C_ECSTATIC_SCHOLAR;
            bool fragment = q == C_MYSTERIAN_MISSILE || q == C_MYSTERIAN_RITE;
            bool attack = (attr[Attack] != 0) && (x[24] == 0);
            bool recycle = Battle.recycle(q);
            bool absorbed = t.full || (king && b.waiting);
            if (kill && (!aim || b.thorn[j] * Math.Max(1, (int)a[5]) < b.block + f.hp))
                return ((mode & Reach) != 0) ? Math.Max(v, 89f) : v;
            if (((mode & Loop) != 0))
            {
                // When a card only returns another copy of the same cantrip, and
                // the cycle no longer supplies damage, use the rest of the hand.
                if (recycle && play && f.played >= 14 && (f.incoming == 0) && !t.damageLoop &&
                   (b.repeatable || b.cycle <= 1) && (f.gap == 0) && (!t.blockLoop || b.block >= 40))
                    return Math.Min(v, -69f);
                if (play && recycle && f.played >= 55 && !t.damageLoop && (f.incoming == 0))
                    return Math.Min(v, -78f);
                if (f.played >= 115 && !tail && (!lethal || protectedNow || t.full))
                {
                    if (k == End) return 81;
                    if (play && a[10] < f.incoming && f.played < 123 && !recycle && !h.grim) return 101;
                    return Math.Min(v, 4f);
                }
                if (f.played >= 42 && protectedNow && (f.incoming == 0 || b.block >= 65) && !h.grim)
                {
                    if (k == End) return 92;
                    return Math.Min(v, 3f);
                }
                if (king && t.full && b.block >= 34 && (f.incoming == 0) && f.played >= 26 && (f.gap == 0) && !b.noHeal)
                {
                    if (k == End) return 84;
                    if (play && (x[22] != 0) && f.hp + 5 < f.maxHP && f.played < 38) return v;
                    return Math.Min(v, 8f);
                }
                // The fifth new name triggers the Phoenix hand penalty. Preserve a
                // free attack for the next draw when the current window is closed.
                if (h.phoenix && f.turn >= 2 && h.next >= 3 && (f.incoming == 0) && (f.shop == 0) &&
                   !b.kill && !t.trumps && !b.damagingDraw)
                {
                    if (k == End) v = Math.Max(v, h.next == 4 ? 10f : 5f);
                    if (play && (x[27] == 0) && !scaling && !spawner && !helpers && (x[22] == 0) && (x[23] == 0) &&
                       (a[7] == 0) && (attr[IsPower] == 0) && (a[12] == 0) && damage <= 7) v = Math.Min(v, -24f);
                    if (play && (x[27] != 0) && damage > 0) v += 4;
                }
            }
            if ((((mode & Clock)) != 0) && tail && !b.waiting && !protectedNow)
            {
                // King's Religion bypasses block. Its first-life condition and the
                // remaining Tower HP are both visible. Finish before the strike.
                int need = (t.ritual != 0) ? Math.Min(f.gap, b.enemyHp) : b.enemyHp;
                if (k == End && f.played < 116 && ((t.play != 0) || (f.energy != 0))) v = Math.Min(v, -46f);
                if (k == Potion && (q == P_ENERGY_POTION || q == P_SWIFT_POTION || q == P_LIQUID_MEMORIES ||
                                 q == P_POWER_POTION || q == P_GAMBLERS_BREW || q == P_GHOST_IN_A_JAR))
                    v = Math.Max(v, ((f.energy == 0) || t.play <= 1) ? 47f : 18f);
                if (play && main && damage > 0 && (b.thorn[j] == 0) && king && !f.field &&
                   damage >= need + b.enemyBlock && (b.finish || b.cap >= need)) return 96;
                if (open && fragment && !vulnerable && !f.field && (free || f.energy >= price + 1)) v = Math.Max(v, 48f);
                if (play && dig && free && f.space > 0 && (b.cycle != 0) && f.played < 38) v = Math.Max(v, 34f);
                if (play && clear && (damage != 0) && (free || paid || gift || damage >= 13)) v += 6 + Math.Min(15, damage / 4);
                if (play && spawner && f.space > 0 && (price == 0 || f.energy >= price)) v += 10;
                if (play && (damage == 0) && !dig && !spawner && !helpers && (a[12] == 0) && (attr[IsPower] == 0) &&
                   !scaling && !free && a[8] > 0 && !t.back) v -= 24;
            }
            if (b.waiting || protectedNow || (b.kill && (!king || b.finish)) || f.played > 90) return v;
            if ((((mode & Late)) != 0) && !f.boss && !king) return v;
            if ((((mode & Establish)) != 0) && hard && !absorbed && (t.burn == 0))
            {
                if (q == C_ARCANE_ITEM_SHOP && (play || ordinary || super))
                {
                    // An unupgraded ethereal Shop can be lost before turn five.
                    if (!play && (x[9] != 0) && (x[3] == 0) && !t.powerReady && (ordinary || (t.keeper == 0)) &&
                       (f.shop == 0) && !lethal && f.turn < 5) v = Math.Max(v, ordinary ? 51f : 33f);
                    if (play && ((price == 0) || free)) v = Math.Max(v, 61f);
                    if (play && (f.shop == 0) && !lethal && f.turn < 6 &&
                       ((x[9] != 0) || f.energy >= price + 1 || f.incoming <= 7) &&
                       (safe || t.trumps || h.freeBlock >= f.incoming)) v = Math.Max(v, 34f);
                }
                if (q == C_ARULUMAYA_MYSTIC_SEER && !f.drawEngine && (safe || f.energy > price || free))
                {
                    if (super && (t.keeper == 0) && !f.keep && !b.enhanced && f.energy >= price && !lethal && f.turn <= 3 &&
                       ((f.schol == 0) || (h.burst == 0))) v = Math.Max(v, 37f);
                    if (play && (!threat || free || f.energy >= price + 1) && f.turn <= 5) v = Math.Max(v, 31f);
                }
                if (ordinary && q == C_POPPY_MYSTERIAN_SECRETARY && (x[3] == 0) && (f.space != 0) && !lethal) v += 5;
            }
            if ((((mode & Open)) != 0) && !f.field && !absorbed && !b.anthem && (f.hive == 0) && !f.crystal && (t.burn == 0))
            {
                if (play && open && fragment && !vulnerable && (u.guards == 0) && (free || (f.energy > price && !lethal)))
                    v = Math.Max(v, free ? 52f : 32f);
                if (play && q == C_GREAS_EMBER && open && (u.guards == 0) && f.energy >= 1 && !threat && !t.ready)
                    v = Math.Max(v, 31f);
                if (play && q == C_POPPY_MYSTERIAN_SECRETARY && free && (f.space != 0) && !t.ready && !t.exposed)
                    v = Math.Max(v, 26f);
                if (play && open && !fragment && !vulnerable && damage > 0 && t.ready && (a[7] == 0) &&
                   !threat && (x[22] == 0)) v -= 6;
                if (play && paid && clear && (x[23] != 0) && damage > f.foe[j].shield && open &&
                   !t.ready && (u.guards == 0) && f.subject >= 4) v += 6;
            }
            if ((((mode & Engines)) != 0) && hard && !absorbed && !f.field && (t.burn == 0))
            {
                if (scaling)
                {
                    if (super && q == C_GUILD_ASSEMBLY && x[3] < 3) v = Math.Max(v, 70f);
                    if (super && q == C_MYSTERIAN_PARTY && f.myst < 10 && (t.keeper == 0) && !f.keep &&
                       !b.enhanced && (f.shop == 0) && f.turn <= 4) v = Math.Max(v, (x[3] != 0) ? 53f : 35f);
                    if (play && (evolved || (q == C_GUILD_ASSEMBLY && x[3] >= 3) ||
                                (q == C_MYSTERIAN_PARTY && f.myst >= 10))) v = Math.Max(v, 55f);
                }
                if (super && (t.keeper != 0) && q != C_GUILD_ASSEMBLY && !lethal && f.turn <= 5) v = Math.Min(v, -41f);
                if (super && q == C_ECSTATIC_SCHOLAR && (t.keeper == 0) && !b.noHeal && (fused || (t.spare != 0)) &&
                   !f.keep && f.subject >= 2 && f.hp + 9 < f.maxHP && f.energy >= 2) v = Math.Max(v, 41f);
                if (ordinary && q == C_HUMANE_LOVE && (x[3] == 0) && (f.energy != 0) && t.keeper == 0 && (f.held != 0))
                    v = Math.Max(v, 32f);
                if (t.trumps && play && attack && free && (clear || !aim) && !exposed && f.played < 25) v += 5;
            }
            if ((((mode & Accelerate)) != 0) && !absorbed && (f.hive == 0) && !b.anthem && (t.burn == 0) && !h.phoenix)
            {
                if (fuse && q == C_ECSTATIC_SCHOLAR && !fused && (t.spare != 0) && f.hand > 1 && ((f.schol != 0) || (f.shop != 0)))
                    v = Math.Max(v, 38f);
                if (play && dig && free && t.refill > 0 && f.space >= 1 && b.cycle > 0 && !b.repeatable &&
                   f.played < 26 && (!aim || clear) && !lethal && (!exposed || b.block >= 14))
                {
                    if (gift && (damage != 0) && foe && !t.ready) v += 7;
                    if (!gift && f.energy >= 2 && (t.active == 0)) v = Math.Max(v, 30f);
                }
                if (play && q == C_ECSTATIC_SCHOLAR && f.space >= 2 && !threat && f.energy >= 2 &&
                   b.cycle > 0 && (fused || (t.spare == 0)) && (t.active == 0) && !t.ready) v += 6;
                if (play && q == C_HUMANE_LOVE && f.space >= 1 && ((x[3] != 0) || evolved) && (f.held != 0) &&
                   (f.energy >= 2 || (f.shop != 0) || (f.incoming == 0)) && !t.ready) v += 6;
                if (play && q == C_ENAMORED_RESEARCHER && (f.space != 0) && !t.ready && t.doubleHit &&
                   f.energy >= 2 && f.held < 4 && f.played < 30) v += 6;
            }
            if ((((mode & Intercept)) != 0) && !king)
            {
                // Suppress Enhance Pressure using a fusion before playing other
                // cards. Tagged puppet-string cards can spend another card's cost.
                if ((t.burn != 0) && f.turn <= 12)
                {
                    if (fuse && q == C_ECSTATIC_SCHOLAR && !fused) v = Math.Max(v, 83f);
                    if (fuse && q == C_SEPHIE_MAVEN_CONVICT && f.energy >= 1 && !fused &&
                       f.hand >= 3 && !f.canFuse) v = Math.Max(v, 64f);
                    if (play && q == C_DOWNFALL_ENHANCE_PRESSURE && f.energy >= 3 &&
                       !f.canFuse && f.hand >= 3 && !lethal) v = Math.Max(v, 54f);
                }
                if (play && strings && (a[7] == 0) && t.play > 2 && f.energy >= 1 && !lethal && !free) v -= 6;
                if (play && clear && t.earth && !f.field && (a[7] == 0) && !t.trumps && !threat && t.leaders == 1)
                {
                    if (main && ((x[23] != 0) || fragment || damage > 16)) v += 7;
                    if (!main && damage > 15 && t.target && t.best > 15) v -= 5;
                }
                if (t.twin && !h.halo && clear && f.size > 1 && t.leaders >= 2 && damage > 0 && !lethal)
                {
                    if (f.foe[j].hp + f.foe[j].shield <= damage) v += 8;
                    else if (f.foe[j].hp * 3 <= f.foe[j].maxHP) v += 5;
                }
            }
            if ((((mode & Rush)) != 0) && (u.artifact || u.royal || u.puppet) && t.primary >= 0 && (u.guards == 0) &&
               t.target && !u.ambush[t.primary] && !lethal && f.hp > f.incoming + 9 && (t.burn == 0))
            {
                if (play && clear && damage > 0)
                {
                    if (main && (free || a[8] > 0 || !threat)) v += f.turn >= 6 ? 15 : 9;
                    if (!main && (a[7] == 0) && (x[22] == 0)) v -= 9;
                    if (!main && !threat && f.turn >= 6 && damage >= 19 && (x[22] == 0)) v -= 10;
                }
            }
            if ((((mode & Reach)) != 0) && !absorbed && (t.burn == 0) && !b.anthem && !f.field && (f.hive == 0) &&
               !lethal && (t.active == 0) && (!exposed || b.block >= 12 || b.left > 1))
            {
                if (play && clear && damage > 0 && foe && (u.guards == 0) && (free || !threat || a[8] > 0))
                {
                    if (!t.ready || fragment || vulnerable) v += Math.Min(7, damage / 4) + 2;
                }
                if (play && (spawner || helpers) && !t.ready && f.space > 0 && !threat && (t.staff == 0) &&
                   (f.held < f.energy || q == C_HUMANE_LOVE || f.volunteer >= 3)) v += 4;
                if (play && q == C_DORO_DEFENSE && f.incoming < 6 && !free && t.target && f.hp > 23) v -= 5;
            }
            if ((((mode & Cover)) != 0) && (t.burn == 0) && (t.ritual == 0) && !b.finish)
            {
                int cushion = 0;
                if (f.crystal) cushion = 11;
                if ((t.dangerous != 0) || u.royal || u.puppet) cushion = 8;
                if (king && !b.tower && b.enemyHp <= 80) cushion = 34 + b.trance * 2;
                if (king && b.tower) cushion = 12;
                if (t.twin && !h.halo) cushion = 6;
                if (play && a[8] > 0 && (!aim || clear))
                {
                    if (a[10] < f.incoming && (free || a[6] > 0 || f.incoming > f.hp - 10)) v += 4;
                    if (b.block < cushion && !t.ready && (free || paid || gift)) v += 5;
                }
                if (king && !b.tower && (f.energy != 0) && b.enemyHp > 0 && b.enemyHp <= t.best - b.enemyBlock &&
                   b.cap >= b.enemyHp && b.block < 32 && !f.field && (f.incoming == 0) && f.turn < 12)
                {
                    if (play && a[8] + b.block >= 34 && (a[6] == 0)) v = Math.Max(v, 34f);
                    if (play && damage >= b.enemyHp + b.enemyBlock && a[8] < 5 && !free &&
                       b.canBlock > 0 && f.energy > price) v -= 8;
                }
            }
            if ((((mode & PotionUse)) != 0) && k == Potion && !absorbed && !f.field)
            {
                bool attackBoost = q == P_STRENGTH_POTION || q == P_DEXTERITY_POTION || q == P_SOLDIERS_STEW ||
                                 q == P_HEART_OF_IRON || q == P_REGEN_POTION;
                if (f.boss && f.turn <= 2 && attackBoost) v = Math.Max(v, 42f);
                if (foe && (u.guards == 0) && (f.foe[j].artifact == 0) && f.boss && !vulnerable && !t.ready &&
                   q == P_VULNERABLE_POTION && (t.best > 18 || t.hit >= 4)) v = Math.Max(v, 37f);
                if (f.boss && f.energy <= 1 && b.pressure >= 2 && (f.incoming >= 10 || tail || f.hp < 32) &&
                   q == P_ENERGY_POTION && !t.energy) v = Math.Max(v, 39f);
                if (q == P_GHOST_IN_A_JAR && f.incoming >= f.hp && (t.ritual == 0) && (t.first == 0) && h.loss >= f.hp)
                    v = Math.Max(v, 37f);
            }
            return v;
        }

        internal static int eval(int mode, int n, int m, int[] header, int[][] ti, float[][] tf,
                    int[][] ci, float[][] cf, float[][] meta,
                    float[][] @out, float[][]? info)
        {
            int err = Tempo.apply(Tempo.Rescue, n, m, header, ti, tf, ci, cf, meta, @out, info);
            if ((err != 0) || header[1] != 1 || m < 2 || m > Planning.MaxActions) return err;
            Planning.Frame f = new();
            if (!Planning.inspect(f, n, m, header, ti, tf, ci, cf, meta)) return 0;
            var h = Tempo.calculate(f, n, m, ti, tf, ci, cf, meta);
            var b = Battle.inspect(f, n, m, ti, tf, ci, cf, meta, @out);
            var u = FocusRules.examine(f, n, m, ti, tf, ci, cf);
            var t = read(f, b, h, u, n, m, ti, tf, ci, cf);
            for (int i = 0; i < m; ++i)
            {
                int s = ci[i][1], id = s < 0 ? 0 : ti[s][1];
                var before = @out[i][Score];
                float result = adjust(mode, f, b, h, u, t, ci[i][0], id, f.enemy(ci[i][2]), tf[Math.Max(0, s)], cf[i], meta[id],
                              s >= 0 && Planning.flag(n, ti, s, M_SUPER_EVOLVED), s >= 0 && Planning.flag(n, ti, s, M_FUSED),
                              s >= 0 && Planning.flag(n, ti, s, A_DOWNFALL_PUPPET_STRINGS), before);
                if (!float.IsFinite(result)) return 20;
                @out[i][Score] = result;
                if ((info != null)) info[i][3] = result - before;
            }
            return 0;
        }
    }
}
