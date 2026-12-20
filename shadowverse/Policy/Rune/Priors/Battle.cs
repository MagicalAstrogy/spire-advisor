// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // battle.cc
    // v8: account for retaliation, announced Beelzebub thresholds, and draw cycles.
    // Additive offsets only. The legal mask, specific source/target and observation
    // remain untouched. Every constant is bound to the vocabulary on the host.

    internal static partial class Battle
    {
        internal sealed class Public
        {
            internal int[] thorn = new int[Planning.MaxEnemies];
            internal int block = 0, triggers = 0, pressure = 0, attacks = 0, skills = 0, debuffs = 0;
            internal int strike = 0, cycle = 0, returners = 0;
            internal int curse = 0, disposable = 0;
            internal int edict = 0, left = 0, pursuit = 0, trance = 0, cap = 0, spill = 0, limit = 100;
            internal int enemyHp = 0, enemyBlock = 0, enemyMax = 0, strength = 0;
            internal int needEnergy = 0, freeBlock = 0, canBlock = 0;
            internal bool shuriken = false, kunai = false;
            internal bool waiting = false, tower = false, againstKing = false, finish = false, anthem = false;
            internal bool damagingDraw = false, repeatable = true, ghost = false, guarding = false;
            internal bool noHeal = false, sealEnergy = false;
            internal bool enhanced = false, brood = false, charged = false;
            internal bool ecstasy = false, fused = false, know = false, kill = false, rocks = false;
        }

        internal static bool recycle(int id)
        {
            return id == F_FINESSE || id == C_FORESIGHT || id == C_INSIGHT;
        }
        internal static bool gift(int id)
        {
            return id == C_OBSESSED_TEST_SUBJECT || id == C_VOLUNTEER_TEST_SUBJECT;
        }
        internal static bool afflict(int id)
        {
            return id == C_MYSTERIAN_RITE || id == C_MYSTERIAN_MISSILE ||
                   id == C_LHYNKAL_WANDERING_FOOL || id == C_SCOURGE_OF_THE_OMNISCIENT;
        }
        internal static bool scale(int id)
        {
            return id == C_GUILD_ASSEMBLY || id == C_MYSTERIAN_PARTY || id == C_ARCANE_ITEM_SHOP ||
                   id == C_ARULUMAYA_MYSTIC_SEER || id == C_ITS_RAINING_BLADES;
        }
        internal static Public inspect(Planning.Frame f, int n, int m, int[][] ti, float[][] tf,
                              int[][] ci, float[][] cf, float[][] meta, float[][] @out)
        {
            Public h = new();
            for (int i = 0; i < n; ++i)
            {
                int kind = ti[i][0], id = ti[i][1], z = ti[i][2];
                var x = tf[i];
                if (z == Ally)
                {
                    if (kind == Creature && (x[5] != 0)) h.block = (int)(x[2]);
                    if (kind == Power)
                    {
                        if (id == X_BEELZEBUB_SEALED_PATH_POWER)
                        {
                            h.edict = (int)(x[20]); h.left = (int)(x[21]); h.pursuit = (int)(x[22]);
                        }
                        h.noHeal |= (id == X_BEELZEBUB_BLACK_CAGE_POWER);
                        if (id == X_BEELZEBUB_PANDEMONIUM_POWER) h.limit = (int)(x[2]);
                        h.damagingDraw |= (id == B_PANACHE_POWER || id == X_YUKISHIMA_MASTER_BIOGRAPHER_POWER);
                        h.enhanced |= (id == X_SEPHIE_MAVEN_CONVICT_POWER);
                    }
                    if (kind == Relic)
                    {
                        h.shuriken |= (id == L_SHURIKEN);
                        h.kunai |= (id == L_KUNAI);
                        h.damagingDraw |= (id == L_LETTER_OPENER);
                        h.ghost |= (id == L_GHOST_SEED);
                        h.rocks |= (id == L_KUSARIGAMA);
                        h.charged |= (id == L_NUNCHAKU);
                    }
                }
                if (z == Enemy)
                {
                    if (kind == Creature && id == N_BEELZEBUB_HL)
                    {
                        h.againstKing = true;
                        h.waiting = x[0] <= 0;
                        h.enemyHp = (int)(x[0]); h.enemyMax = (int)(x[1]); h.enemyBlock = (int)(x[2]);
                    }
                    if (kind == Power)
                    {
                        if (id == B_THORNS_POWER)
                        {
                            int j = f.enemy(ti[i][3]); if (j >= 0) h.thorn[j] = (int)(x[0]);
                        }
                        if (id == X_BEELZEBUB_ASTRAL_VESSEL_POWER)
                        {
                            h.cap = (int)(x[2]); h.spill = (int)(x[20]); h.tower = (x[21] != 0);
                        }
                        h.finish |= (id == X_BEELZEBUB_PARADISE_LOST_POWER);
                        if (id == X_BEELZEBUB_TRANCE_POWER) h.trance = (int)(x[2]);
                        h.anthem |= (id == X_BEELZEBUB_ANTHEM_POWER);
                        if (id == B_STRENGTH_POWER) h.strength = (int)(x[0]);
                    }
                }
                if (kind != Card || !(z == Hand || z == 4 || z == 5 || z >= 16)) continue;
                if (DraftRules.apprentice(id) || id == C_ECSTATIC_SCHOLAR || id == C_OBSIDIAN_RAVEN) ++h.returners;
                if (id == C_GUILD_ASSEMBLY && x[3] < 3) h.know = true;
                if (z != Hand)
                {
                    h.repeatable &= (recycle(id));
                    ++h.cycle;
                    if ((meta[id][Attack] != 0) || (meta[id][Curse] != 0) || (x[24] != 0)) ++h.strike;
                    continue;
                }
                h.ecstasy |= (id == C_ECSTATIC_SCHOLAR);
                h.brood |= (id == C_BEELZEBUB_FLY_BROOD_CARD);
                if (id == C_BEELZEBUB_CHAOS_MATTER_CARD || id == C_BEELZEBUB_FLY_BROOD_CARD) h.disposable++;
                if (id == C_ECSTATIC_SCHOLAR && Planning.flag(n, ti, i, M_FUSED)) h.fused = true;
                if ((meta[id][Curse] != 0) || (meta[id][Status] != 0)) h.curse++;
            }
            h.repeatable = h.repeatable && h.cycle > 0;
            h.damagingDraw |= (f.shop > 0);
            h.needEnergy = (int)(@out[0][EnergyNeed]);
            h.sealEnergy = h.needEnergy > 0;
            if (f.need == Energy) h.needEnergy = f.gap;
            for (int i = 0; i < m; ++i)
            {
                if (ci[i][0] != Play || ci[i][1] < 0) continue;
                int s = ci[i][1], id = ti[s][1], cost = (int)tf[s][0];
                var a = cf[i];
                bool fresh = true;
                for (int j = 0; j < i; ++j) if (ci[j][0] == Play && ci[j][1] == s) { fresh = false; break; }
                if ((a[7] != 0) && (a[14] != 0)) h.kill = true;
                if (!fresh) continue;
                if (a[8] > 0 && a[6] == 0)
                {
                    h.canBlock = Math.Max(h.canBlock, (int)a[8]);
                    if (cost == 0) h.freeBlock = (int)(h.freeBlock + a[8]);
                }
                h.pressure += Math.Max(0, cost);
                h.triggers += (int)((a[6] > 0 ? 1 : 0)) * Math.Max(1, (int)a[5]);
                h.skills += ((meta[id][Skill] != 0) && (tf[s][24] == 0) ? 1 : 0);
                h.attacks += ((meta[id][Attack] != 0) && (tf[s][24] == 0) ? 1 : 0);
                h.debuffs += (afflict(id) || (tf[s][23] != 0) ? 1 : 0);
                h.guarding |= (id == C_HUMANE_LOVE || id == C_ENAMORED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR ||
                            id == C_DEVOTED_RESEARCHER);
            }
            return h;
        }

        // A first-life lethal does not end combat. Ascending deals Legion damage
        // first. During the intermission there may be no target row for plan.inspect.
        internal static float coronation(Planning.Frame f, Public h, int k, int id, int cost, float[] a, float @base)
        {
            int need = Math.Max(0, ((int)(RoundAway(36 * (1 + .06f * h.trance)))) + h.strength - h.block);
            if (k == End) return (need != 0) ? -5f : 1f;
            if (k == Discard) return -20;
            if (k == Potion)
            {
                if (id == P_BLOCK_POTION && need >= 6) return 17;
                if (id == P_GHOST_IN_A_JAR && need >= 13) return 27;
                if (id == P_BLOOD_POTION && f.hp < .8f * f.maxHP) return 19;
                if (id == P_ENERGY_POTION && need >= 8 && f.energy <= 1) return 11;
                return -11;
            }
            if (k == Play)
            {
                if (id == C_BEELZEBUB_FLY_BROOD_CARD || id == C_BEELZEBUB_CHAOS_MATTER_CARD) return 12;
                if (a[8] > 0 && need > 0) return 14 + .32f * Math.Min((float)(need), a[8]);
                if (id == C_DEVOTED_RESEARCHER || id == C_BELL_WITCH || id == C_MYSTERIAN_KNOWLEDGE ||
                   id == C_MR_BERTRAND_SCHOOL_MAGUS) return (need != 0) ? 11 : -2;
                if (scale(id) && cost <= 1) return 12;
                if ((a[13] != 0) && cost <= a[12] && need > 0) return 9;
                return -3;
            }
            if (k == Fuse && h.disposable > 0 && id == C_ECSTATIC_SCHOLAR) return 21;
            return Math.Min(@base, -2f);
        }

        internal static float king(Planning.Frame f, Public h, int k, int id, bool sup, float[] x,
                          float[] a, float[] meta, int cost, bool target, bool ep, float @base)
        {
            if (h.waiting) return coronation(f, h, k, id, cost, a, @base);
            float v = @base;
            int hits = a[6] > 0 ? Math.Max(1, (int)a[5]) : 0;
            int loss = Math.Max(0, (int)a[6] - h.enemyBlock);
            bool kills = loss >= h.enemyHp && (h.finish || (h.cap >= h.enemyHp && !h.tower && !f.field));
            bool skill = (meta[Skill] != 0) && (x[24] == 0), atk = (meta[Attack] != 0) && (x[24] == 0);
            bool negative = (afflict(id) || ((x[23] != 0) && a[6] > h.enemyBlock) || (id == C_CRYSTALSPAWN && target));
            bool urgent = f.incoming >= f.hp;
            if (k == Potion)
            {
                if (id == P_GHOST_IN_A_JAR && (h.finish || f.incoming >= f.hp || f.incoming > 30)) v = 31;
                if (id == P_ENERGY_POTION && f.need == Energy && f.gap <= f.energy + 2 && f.gap > f.energy && h.pressure >= f.gap) v = 30;
                if ((id == P_STRENGTH_POTION || id == P_DEXTERITY_POTION || id == P_HEART_OF_IRON ||
                    id == P_REGEN_POTION || id == P_POWER_POTION || id == P_SOLDIERS_STEW) && f.turn == 1) v += 6;
                if (id == P_BLOCK_POTION && f.incoming >= 10 && f.energy <= 1) v = 21;
                if (id == P_BLOOD_POTION && h.noHeal) v = -28;
                if (id == P_WEAK_POTION && !f.field && f.turn == 1 && h.trance == 0) v = 19;
                if (f.field && (id == P_WEAK_POTION || id == P_VULNERABLE_POTION || id == P_SHACKLING_POTION)) v = -32;
                return v;
            }
            if (k == End)
            {
                if (h.edict == 3 && (h.left != 0) && f.se > 0 && !h.kill) v -= 9;
                if (f.need == Energy && f.gap > 0 && f.gap <= f.energy && h.pressure >= f.gap) v -= 10;
                if (f.incoming > 0 && h.canBlock > 0) v -= 7;
                return v;
            }
            if (k == Fuse)
            {
                if (id == C_ECSTATIC_SCHOLAR && (h.disposable != 0) && f.hand > 1) v = 35;
                return v;
            }
            if (k == Super || k == Evolve)
            {
                if (h.edict == 3 && (h.left != 0) && ep) v += 10;
                if (id == C_SCOURGE_OF_THE_OMNISCIENT && f.field) v = -38;
                if (id == C_MYSTERIAN_PARTY && k == Super && !h.know && !f.keep) v += 8;
                if (k == Super && id == C_GREA_MYSTERIAN_DRAGONESS && f.turn == 1 && f.energy >= 2 &&
                   !f.keep && !h.know && (f.schol == 0) && f.gap > 0 && f.gap <= h.triggers + 6) v = 26;
                if (k == Super && ep && id == C_ECSTATIC_SCHOLAR && !h.noHeal && !f.keep && !h.know &&
                   (f.canFuse || h.fused) && !h.enhanced && f.energy >= 2 && f.hp <= f.maxHP - 10) v = 29;
                return v;
            }
            if (k != Play) return v;
            bool scaleAttack = gift(id) || id == C_SEPHIE_MAVEN_CONVICT || id == C_DEVOTED_RESEARCHER;
            if (h.tower && h.finish && loss >= h.enemyHp) v = 53;
            if (f.need == Hits && h.triggers + (int)((f.shop > 0 ? 1 : 0)) * f.hand >= f.gap && (hits != 0) && !kills) v += 2;
            if (f.need == Loss && (f.gap != 0) && loss >= f.gap) v += 6;
            if (f.need == Energy && f.gap > 0)
            {
                // Energy spent is counted before refunds. Cast a refundable tutor
                // or a skill for Witch Hat before spending the last energy.
                if (cost >= f.gap && !kills) v += 12;
                if (a[12] > 0 && f.energy <= f.gap) v += 7;
                if ((cost != 0) && f.energy >= f.gap && h.pressure >= f.gap && !h.kill) v += 3;
                if (id == C_ELIMINATION_UNLEASHED) v += 10;
            }
            if (f.need == DebuffsOrBlock && f.needBlock > 0 && a[8] >= f.needBlock) v += 9;
            if ((f.need == Debuffs || f.need == DebuffsOrBlock) && negative) v += h.debuffs >= f.gap ? 8 : 2;
            if (f.need == Attacks && atk && f.gap <= h.attacks + 2) v += 4;
            if (f.need == Skills && skill && f.gap <= h.skills + 2) v += 4;
            if (f.need == Exhausts && (x[11] != 0)) v += 5;
            if (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR)
            {
                if (f.volunteer >= 3) v += 4;
                if (h.limit < 3) v -= 7;
            }
            if (h.limit <= 2 && !kills && a[8] == 0 && a[6] < 10 && !scale(id)) v -= 9;
            if (h.limit == 1 && (a[8] > 0 || a[6] > 18)) v += 10;
            if (h.edict == 3 && (h.left != 0) && cost >= 2 && !kills && id != C_ARCANE_ITEM_SHOP) v += 8;
            if (h.brood && id == C_BEELZEBUB_FLY_BROOD_CARD && !h.ecstasy && h.enemyHp > 22) v = 24;
            if (id == C_BEELZEBUB_CHAOS_MATTER_CARD && !urgent && !kills && f.energy > 1 &&
               (h.trance >= 2 || f.incoming <= 7)) v += 6;
            if (id == C_SCOURGE_OF_THE_OMNISCIENT && !f.field && !h.tower && h.enemyHp > .76f * h.enemyMax && sup) v = 37;
            if (h.tower && h.enemyHp < .20f * h.enemyMax && loss > 0 && h.limit > 1 && !h.finish) v += 1;
            if (h.finish && !kills && f.incoming > f.hp * .65f && f.energy > 1 && a[8] > 0 && a[6] > 0) v += 6;
            if (f.need == Loss && f.gap >= 100 && h.trance >= 3 && h.tower && a[6] > 0 && a[8] > 0) v += 5;
            // Avoid spending the rest of the turn damaging an exhausted vessel.
            // Overflow is converted to real block next turn.
            if (h.cap == 0 && h.spill < 50 && !f.field && !h.finish && loss > 0 && (a[8] == 0) && (a[13] == 0) && (x[22] == 0) &&
               !(f.need == Hits || f.need == Attacks || f.need == Skills || f.need == Energy)) v -= 20;
            if (!h.tower && kills && !urgent && h.enemyHp < 150 && h.block < 30 && h.canBlock > 0 &&
               f.energy >= cost + 1 && (a[8] == 0)) v -= 10;
            if (!h.tower && kills && (a[8] != 0) && h.block < 28) v += 4;

            int response = 0;
            if (h.edict == 1 && atk && h.left == 1) response += h.pursuit;
            if (h.edict == 2 && skill && h.left == 1)
            {
                response += h.pursuit;
                if ((a[8] == 0) && !kills && !scale(id)) v -= 4;
            }
            if (f.field && !kills && (h.tower ? a[6] : loss) < f.gap)
            {
                if (atk && (hits != 0)) response += 4;
                if (negative)
                {
                    response += 8;
                    // Reflected Scourge/doom/vulnerability outlive the barrier.
                    if (id == C_SCOURGE_OF_THE_OMNISCIENT || id == C_LHYNKAL_WANDERING_FOOL ||
                       id == C_MYSTERIAN_MISSILE || id == C_MYSTERIAN_RITE || id == C_CRYSTALSPAWN) v -= 31;
                }
            }
            if (h.anthem && atk && (hits != 0) && !kills) response += 6;
            if (response > 0 && !kills)
            {
                int shield = h.block + ((hits != 0) ? 0 : (int)a[8]);
                if (response >= f.hp + shield) v = -39;
                else if (response > shield)
                {
                    if (h.canBlock > 0 && h.canBlock > a[8] && (f.energy > cost || (h.freeBlock != 0))) v -= 12;
                    if ((a[8] == 0) && a[6] < 13 && (a[13] == 0) && !scaleAttack) v -= 10;
                    if (f.incoming >= f.hp && a[8] == 0 && a[6] == 0 && (a[13] == 0)) v -= 6;
                }
            }
            if ((f.field || h.anthem || h.left == 1) && a[8] > 0 && (hits == 0) && (response == 0) && h.block < 12) v += 7;
            return v;
        }
    }

    internal static int battle_pass(int n, int m, int[] header, int[][] ti, float[][] tf,
                        int[][] ci, float[][] cf, float[][] meta, float[][] @out,
                        float[][]? info)
    {
        int err = draft(n, m, header, ti, tf, ci, cf, meta, @out, info);
        if ((err != 0) || header[1] != 1 || m < 2 || m > Planning.MaxActions) return err;
        Planning.Frame f = new();
        bool live = Planning.inspect(f, n, m, header, ti, tf, ci, cf, meta);
        var h = Battle.inspect(f, n, m, ti, tf, ci, cf, meta, @out);
        if (!live && !h.waiting) return 0;
        bool urgent = f.incoming >= f.hp || (f.hp < 20 && f.incoming >= 7);
        bool hard = f.elite || f.boss || h.againstKing;
        int needDebuff = (int)(@out[0][DebuffNeed]), needHits = (int)(@out[0][HitNeed]);
        for (int i = 0; i < m; i++)
        {
            var a = cf[i];
            int k = ci[i][0], s = ci[i][1], t = ci[i][2], id = s >= 0 ? ti[s][1] : 0;
            var x = tf[Math.Max(0, s)];
            int j = f.enemy(t);
            int price = s >= 0 ? Math.Max((int)x[0], 0) : 0;
            bool se = k == Super;
            bool ep = k == Super || k == Evolve;
            bool super = s >= 0 && Planning.flag(n, ti, s, M_SUPER_EVOLVED);
            bool ready = ep && t >= 0 && Math.Min(price, Math.Max(0, (int)tf[t][0])) <= f.energy;
            bool free = price <= a[12];
            ref var v = ref @out[i][Score];
            if (k == Play)
            {
                if ((a[14] != 0) && !h.againstKing && !(j >= 0 && (h.thorn[j] != 0))) v += 6;
                // Draw while it can still change the line, without consuming a
                // final free slot needed to summon a pair of subjects.
                if ((id == C_FORESIGHT || id == C_INSIGHT || id == F_MASTER_OF_STRATEGY ||
                    id == F_FINESSE || id == F_FLASH_OF_STEEL || id == C_AMETHYSTS_NAPTIME) &&
                   free && f.space > 0 && f.energy > 0 && !h.kill) v += 2.5f;
                if (h.ghost && (x[9] != 0) && (id == C_DORO_STRIKE || id == C_DORO_DEFENSE) && f.turn < 5 &&
                   hard && h.returners > 0 && (a[7] == 0) && a[10] >= f.incoming && (a[12] == 0)) v -= 9;
                if (id == C_SEPHIE_DEPRAVED_CONVICT && f.space > 0)
                {
                    if (f.volunteer >= 3 || f.turn >= 6) v += 6;
                    // After mass fusion she may be the only recurring source
                    // of damage. Do not spend every turn on the last two Defends.
                    if (f.turn >= 5 && (h.returners == 0) && h.strike <= 1 && !h.kill &&
                       f.hp > f.incoming && f.energy >= price) v = 24;
                    if (f.volunteer >= 5 && h.attacks > 1) v += 3;
                }
                if (id == C_ARCANE_ITEM_SHOP && free && !h.kill) v = 28;
                if (id == C_ITS_RAINING_BLADES && price <= 1 && hard) v += 10;
                if (id == C_WAMDUS_WATER_PERSONIFIED && @out[i][AmountBoosted] >= 4 && !urgent) v += 9;
                if (id == C_AMETHYSTS_NAPTIME && @out[i][AmountBoosted] >= 5) v += 8;
                if (id == C_ELIMINATION_UNLEASHED && !h.kill && a[13] > 0 && hard && price <= 2) v += 3;
                if (id == C_KOSHIKARI_NO_ROKUMEIDEN_MANA && (x[3] != 0) && f.played > 0 && (h.curse != 0)) v += 6;
                if (id == C_MIDELO_SEEKER_OF_TRUTHS && f.space > 0 && f.energy >= 2) v += 7;
                if (id == C_BEWITCHING_ELD_CRYSTALS && !h.kill)
                {
                    if (h.sealEnergy && f.incoming <= 10 && ((x[3] != 0) || f.energy >= 2)) v += 8;
                    else if (price >= 2 && !free && h.guarding && f.incoming > 6) v -= 5;
                    else if (f.energy == 1 && f.incoming == 0) v += 5;
                }
                if (id == C_ECSTATIC_SCHOLAR && super && h.fused && !h.noHeal &&
                   f.hp < f.maxHP - 4 && f.energy >= 2 && f.space > 1 && !h.kill) v += 6;
                if (id == C_OBSESSED_TEST_SUBJECT && (x[22] != 0) && !h.noHeal && f.hp < f.maxHP &&
                   a[6] > 0 && j >= 0 && !h.kill)
                {
                    if (f.foe[j].shield >= a[6]) v -= 5;
                    else if (f.hp + 8 <= f.maxHP && f.foe[j].hp >= a[6]) v += 7;
                }
                if (h.sealEnergy && !h.kill && !urgent)
                {
                    if (h.needEnergy <= price && h.needEnergy > 0 && (x[12] == 0)) v += 8;
                    if (h.needEnergy > f.energy && h.needEnergy <= f.energy + 2 && a[12] > 0) v += 6;
                }
                if ((needDebuff != 0) && !h.kill && !urgent && !h.againstKing)
                {
                    if (id == C_MYSTERIAN_MISSILE && j >= 0 && (f.foe[j].artifact == 0)) v += 2.4f;
                    if (id == C_LHYNKAL_WANDERING_FOOL && j >= 0 && (f.foe[j].artifact == 0)) v += 5;
                    if (id == C_OBSESSED_TEST_SUBJECT && (x[23] != 0) && j >= 0 && (f.foe[j].artifact == 0) &&
                       a[6] > f.foe[j].shield) v += 6;
                    if (id == C_ADVENT_OF_THE_ELD_CRYSTALS && f.space >= 2) v += 4;
                    if (id == C_CRYSTALSPAWN && j >= 0 && (f.foe[j].artifact == 0) &&
                       (needDebuff <= 2 || f.turn > 4) && f.incoming <= 6) v += 3;
                }
                if ((needHits != 0) && !h.kill && h.triggers >= needHits && a[6] > 0 && !urgent &&
                   (a[5] >= 2 || free)) v += 3;
                // Damage arising from a real draw loop is useful until the
                // vessel stops it. A zero-effect loop must end even at full HP.
                if (Battle.recycle(id) && f.played >= 16 && h.repeatable && !h.kill &&
                   (!h.damagingDraw || (h.againstKing && (h.cap == 0) && !h.finish && !f.field)) &&
                   f.incoming == 0 && !h.sealEnergy && (needHits == 0) && (needDebuff == 0)) v = -28;
                if (Battle.recycle(id) && f.played >= 42 && h.repeatable && !h.damagingDraw) v = -37;
                if (Battle.recycle(id) && f.played >= 105 && h.repeatable) v = -42;
                // Thorns resolve before the block and drain of Test Subject.
                // A fatal response cannot be repaired by the subsequent heal.
                if (j >= 0 && (h.thorn[j] != 0) && a[6] > 0)
                {
                    int thorn = h.thorn[j] * Math.Max(1, (int)a[5]);
                    if (thorn >= h.block + f.hp) v = -49;
                    else if (thorn > h.block && (a[14] == 0) && h.canBlock > 0 && (f.energy > price || (h.freeBlock != 0))) v -= 14;
                    else if (thorn > h.block && (a[7] == 0) && a[6] <= thorn && (a[13] == 0)) v -= 6;
                }
                if (a[8] > 0 && (a[6] == 0) && h.block < 6 && !h.kill)
                    for (int e = 0; e < f.size; e++) if (h.thorn[e] > h.block) { v += 7; break; }
                if (h.shuriken || h.kunai || h.rocks || h.charged)
                {
                    if (f.energy > 0 && !h.kill && price <= a[12] && (meta[id][Attack] != 0)) v += 1.9f;
                    if (id == C_OBSESSIVE_SCHOLAR || id == C_DEVOTED_RESEARCHER) v += 2.5f;
                }
            }
            else if (ep && ready && !h.kill)
            {
                if (!se && id == C_ECSTATIC_SCHOLAR && (f.energy != 0) && f.space >= 2) v += 3;
                if (!se && id == C_DEVOTED_RESEARCHER) v = -24;
                if (se && id == C_FORESIGHT && f.space >= 2 && f.turn <= 2 && !h.know &&
                   f.enhancers <= 1 && (f.schol == 0) && !f.keep && !urgent) v += 5;
                if (se && id == C_ENAMORED_RESEARCHER && (needDebuff != 0) && f.space >= 1 &&
                   f.energy >= 1 && !h.know && !f.keep && (f.schol == 0) && !urgent) v += 6;
                if (se && id == C_BEWITCHING_ELD_CRYSTALS && h.sealEnergy && f.turn <= 3 &&
                   !h.know && !f.keep && (f.schol == 0) && !urgent && (needHits == 0)) v += 5;
            }
            else if (k == Potion && id == P_ENERGY_POTION && h.sealEnergy &&
                      h.needEnergy <= f.energy + 2 && h.needEnergy > f.energy && h.pressure >= h.needEnergy && !h.kill)
                v = 25;
            else if (k == Fuse && id == C_SEPHIE_DEPRAVED_CONVICT && f.volunteer < 4 && h.returners <= 1) v = -24;
            if (h.againstKing) v = Battle.king(f, h, k, id, super, x, a, meta[id], price, j >= 0, ready, v);
            if (!float.IsFinite(v)) return 11;
        }
        return 0;
    }
}
