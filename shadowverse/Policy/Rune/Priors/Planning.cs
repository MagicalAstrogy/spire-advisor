// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // planning.cc
    // Estimate the best use of the visible hand, including a single evolution and
    // dependent plays. All transitions are estimates. The actual decision is always
    // one entry from the current host frame. No hidden state or simulator access.

    internal static partial class Planning
    {
        internal const int MaxEnemies = 6, MaxActions = 64, Beam = 16;
        internal const float Invalid = -10000;

        internal sealed class Foe
        {
            internal int row, id, hp, maxHP, shield, attack, artifact, doom;
            internal bool vulnerable, minion;
        }
        internal sealed class Frame
        {
            internal int size = 0, main = 0, turn = 0, energy = 0, hp = 0, maxHP = 0, incoming = 0, space = 0;
            internal int subject = 0, volunteer = 0, held = 0, strength = 0, dex = 0, shop = 0;
            internal int played = 0, hand = 0, myst = 0, pots = 0, sand = 0, hive = 0, spellPenalty = 0, seal = 0;
            internal int scourge = 0, love = 0, enhancers = 0, schol = 0, se = 0;
            internal int need = 0, gap = 0, needBlock = 0;
            internal bool elite = false, boss = false, king = false, field = false, keep = false, hat = false;
            internal bool haste = false, drawEngine = false, weak = false, frail = false, axe = false;
            internal bool artifactFree = false, shopOnline = false, canFuse = false, digger = false;
            internal bool pen = false, crystal = false, earth = false, enemyBoost = false;
            internal Foe[] foe = Enumerable.Range(0, MaxEnemies).Select(_ => new Foe()).ToArray();
            internal float[] value = new float[MaxActions], remaining = new float[MaxActions], damage = new float[MaxActions];
            internal int enemy(int row)
            {
                for (int j = 0; j < size; ++j) if (foe[j].row == row) return j;
                return -1;
            }
        }
        // One option per target for a particular physical slot. A possible evolution
        // is attached to the same slot and competes for the once-per-turn resource.
        internal sealed class Option
        {
            internal int choice, id, target, cost, gain, hits, damage, block, draw;
            internal bool skill, group, drains, destroy, se, upgraded, transform, hat;
            internal int superAttack;
            internal float bias;
        }
        [System.Runtime.CompilerServices.InlineArray(MaxEnemies)] internal struct EnemyNumbers { private int _first; }
        internal struct Line
        {
            internal ulong mask;
            internal int energy, block, heal, draw, hits, spent, debuffs, attacks, skills;
            internal int subject, volunteer, tokens, strong, destruction;
            internal int str, dex, boost, spells, plays;
            internal EnemyNumbers health;
            internal EnemyNumbers armor;
            internal int vulnerability;
            internal bool evolved, hat, hold;
            internal float future, hpTax, merit;
        }
        internal struct Outcome
        {
            internal float value, loss, damage;
        }

        internal static int priority(int id, int cost)
        {
            // Evaluate stat gains, catalysts and cheap generation before attacks.
            switch (id)
            {
                case C_GUILD_ASSEMBLY: case C_MYSTERIAN_PARTY: return 0;
                case C_ENAMORED_RESEARCHER: return 1;
                case C_GREAS_EMBER:
                case C_MYSTERIAN_MISSILE:
                case C_MYSTERIAN_KNOWLEDGE:
                case C_BELL_WITCH:
                case C_POPPY_MYSTERIAN_SECRETARY:
                case C_GREA_MYSTERIAN_DRAGONESS: return 2;
                case C_HUMANE_LOVE: case C_ECSTATIC_SCHOLAR: case C_ARCANE_ITEM_SHOP: return 4;
                case C_DEVOTED_RESEARCHER: case C_OBSESSIVE_SCHOLAR: case C_OBSIDIAN_RAVEN: return 5;
                case C_BLAZE_DESTROYER: case C_STORMY_BLAST: case C_FATES_HAND: return 9;
                case C_OBSESSED_TEST_SUBJECT: return 7;
            }
            return cost == 0 ? 3 : 6;
        }

        internal static int bestTarget(Frame f, Line l, int dmg, bool focus = false)
        {
            int target = -1;
            float best = Invalid;
            for (int i = 0; i < f.size; i++)
            {
                if (l.health[i] <= 0) continue;
                int total = l.health[i] + l.armor[i];
                float utility = total <= dmg ? f.foe[i].attack + 10f - .3f * (dmg - total) :
                    -0.065f * total + Math.Min(15, f.foe[i].attack) * .15f - .45f * l.armor[i];
                if (f.crystal && f.size > 1) utility += f.foe[i].minion ? 20f : -30f;
                else if (focus || (f.foe[i].minion && f.foe[i].hp > 40)) utility += f.foe[i].minion ? -16f : 0;
                if (utility > best) { best = utility; target = i; }
            }
            return target;
        }
        internal static void strike(Frame f, ref Line l, int i, int dmg, int reps = 1, bool drain = false, bool destroy = false,
                           bool preview = false)
        {
            if (i < 0 || dmg <= 0 || l.health[i] <= 0) return;
            if ((((l.vulnerability >> i) & 1) != 0) || (!preview && f.foe[i].vulnerable)) dmg = dmg * 3 / 2;
            if (!preview && f.weak) dmg = dmg * 3 / 4;
            if ((f.hive != 0)) l.future -= Math.Min(2, f.hive) * 1.3f * reps;
            if (f.crystal && !f.foe[i].minion && l.health[i] > dmg)
            {
                for (int j = 0; j < f.size; ++j)
                    if (f.foe[j].minion && l.health[j] > 0) l.future -= 4f * reps;
            }
            int hit = Math.Min(l.health[i], Math.Max(0, dmg - l.armor[i]));
            if (drain) l.heal += hit;
            l.health[i] -= hit;
            if (destroy)
            {
                ++l.debuffs;
                if (f.foe[i].artifact == 0) l.future += .25f * Math.Min(hit, l.health[i]);
            }
            l.armor[i] = Math.Max(0, l.armor[i] - dmg);
            l.hits += reps;
        }
        internal static void body(Frame f, ref Line l, int tier, bool destroy)
        {
            int @base = 6 + 3 * tier + 9 * ((f.subject + l.subject >= 5) ? 1 : 0);
            int dmg = Math.Max(0, @base + f.strength + l.str + 3 * l.spells);
            int block = Math.Max(0, @base + f.dex + l.dex);
            strike(f, ref l, bestTarget(f, l, dmg), dmg, 1, false, destroy);
            l.block += f.frail ? block * 3 / 4 : block;
            ++l.subject;
            ++l.attacks;
            ++l.plays;
        }
        internal static Outcome estimate(Frame f, Line original)
        {
            Line l = original;
            int avail = Math.Min(l.tokens, l.energy);
            for (int j = 0; j < avail; ++j) body(f, ref l, (l.strong > j ? 1 : 0), l.destruction > j);
            l.spent += avail;
            l.energy -= avail;
            int harm = f.incoming, dead = 0, remain = 0;
            float damage = 0, bonus = 0;
            for (int j = 0; j < f.size; ++j)
            {
                var foe = f.foe[j];
                int dealt = foe.hp - l.health[j];
                bool down = l.health[j] <= 0;
                if (down)
                {
                    harm -= foe.attack;
                    bonus += foe.minion ? 1.5f : 3.5f;
                    dead++;
                }
                else if (!foe.minion) ++remain;
                float w = foe.minion && foe.hp > 40 && f.boss && !f.crystal ? .28f : 1f;
                damage += w * (dealt + .14f * (foe.shield - l.armor[j]));
                if (foe.doom >= l.health[j] && !down) bonus += 3;
            }
            int gain = Math.Min(l.heal, f.maxHP - f.hp);
            bool lethal = dead == f.size || ((f.main != 0) && (remain == 0));
            float loss = (lethal ? 0f : Math.Max(0, harm - l.block)) + l.hpTax - gain;
            // Effective health is scarce. Status effects and long-fight engines pay
            // back over several turns. Drawing is worth more with spare energy.
            float harmCost = loss * (f.boss ? 1.06f : 1.23f);
            float value = bonus + damage * (f.elite || f.boss ? .365f : .315f) - harmCost;
            if (lethal) value += 17f;
            else
            {
                if (loss >= f.hp) value -= 42f;
                value += l.future + (.9f + Math.Min(l.energy, 2) * 1.24f) * Math.Min(5, l.draw);
                value += Math.Min(l.subject, Math.Max(0, 5 - f.subject)) * (f.boss ? 2.7f : 1.6f);
                value += Math.Min(l.volunteer, Math.Max(0, 5 - f.volunteer)) * (f.boss ? 2.2f : 1.55f);
                if (f.drawEngine && f.played + l.plays >= 4 && f.played < 4) value += 6;
                if (f.shop > 0) value += 1.2f * f.shop * l.plays;
                if (f.king && f.gap > 0)
                {
                    int progress = f.need == Hits ? l.hits : f.need == Energy ? l.spent : f.need == Loss ? (int)damage :
                        f.need == Attacks ? l.attacks : f.need == Skills ? l.skills :
                        (f.need == Debuffs || f.need == DebuffsOrBlock) ? l.debuffs : 0;
                    if (progress >= f.gap || (f.need == DebuffsOrBlock && f.needBlock > 0 && l.block >= f.needBlock))
                        value += 14;
                }
                if (f.haste) value += l.energy * 2;
            }
            return new Outcome { value = value, loss = loss, damage = damage };
        }

        internal static bool add(Frame f, Option a, ref Line l)
        {
            if (a.transform && l.evolved) return false;
            int id = a.id;
            int cost = a.cost;
            if (id == C_BLAZE_DESTROYER || id == C_FATES_HAND || id == C_OGLER) cost = Math.Max(0, cost - l.boost);
            if (id == C_DEVOTED_RESEARCHER && cost > 0) cost = l.energy >= 2 ? 2 : 1;
            if (cost > l.energy) return false;
            if (a.target >= 0 && l.health[a.target] <= 0) return false;
            if (a.choice >= 0) l.mask |= 1UL << a.choice;
            l.spent += cost;
            l.energy += a.gain - cost - ((a.hat && l.hat) ? 1 : 0);
            l.hat |= (a.hat);
            l.evolved |= (a.transform);
            l.block += a.block + (a.block > 0 ? l.dex : 0);
            l.draw += a.draw;
            l.future += a.bias;
            ++l.plays;
            if (a.skill) { ++l.skills; l.hpTax += f.spellPenalty; }
            else ++l.attacks;
            int damage = a.damage + Math.Max(1, a.hits) * l.str;
            if ((a.damage == 0)) damage = 0;
            int j = a.target;
            if (j < 0) j = bestTarget(f, l, damage);
            if (id == C_OBSESSED_TEST_SUBJECT)
            {
                if (f.subject < 5 && f.subject + l.subject >= 5)
                {
                    l.block += 9;
                    damage += 9;
                }
                ++l.subject;
                damage += 3 * l.spells;
                if (l.hold && !a.upgraded) { damage += 3; l.block += 3; }
            }
            if (id == C_VOLUNTEER_TEST_SUBJECT)
            {
                int n = f.volunteer + l.volunteer;
                if (f.volunteer < 3 && n >= 3) damage += 6 + l.str + f.strength;
                if (f.volunteer < 5 && n >= 5) damage += 9;
                ++l.volunteer;
            }
            if (id == C_STORMY_BLAST) damage += 3 * l.boost;
            if (id == C_GREAS_EMBER) { l.str += a.superAttack; damage += a.superAttack; }
            if (a.group)
            {
                for (int z = 0; z < f.size; ++z) strike(f, ref l, z, damage, a.hits, false, false, true);
            }
            else if (damage > 0) strike(f, ref l, j, damage, a.hits, a.drains, a.destroy, true);
            if (id == C_MYSTERIAN_MISSILE && j >= 0)
            {
                if (f.foe[j].artifact == 0 && !f.foe[j].vulnerable) l.vulnerability |= 1 << j;
                ++l.debuffs;
            }
            int space = Math.Min(10, f.space + 1);
            if (id == C_GUILD_ASSEMBLY || id == C_MYSTERIAN_PARTY)
            {
                if (a.se || (id == C_GUILD_ASSEMBLY ? a.upgraded : f.myst >= 10))
                {
                    l.str += 2; l.dex += 2;
                    l.future += f.boss ? 24 : 11;
                }
            }
            if (id == C_ENAMORED_RESEARCHER)
            {
                int count = Math.Min(space, 2);
                l.tokens += count;
                if (a.se) l.strong += count;
                if (a.upgraded || a.se) ++l.destruction;
            }
            else if (id == C_ECSTATIC_SCHOLAR || id == C_OBSIDIAN_RAVEN)
            {
                ++l.tokens;
            }
            else if (id == C_HUMANE_LOVE)
            {
                l.spells += (a.upgraded ? 1 : 0);
                l.hold |= (a.se);
                if (a.se) l.strong = l.tokens;
                body(f, ref l, (a.se ? 1 : 0), false);
                if (space > 1) { ++l.tokens; l.strong += (a.se ? 1 : 0); l.future += 2.8f; }
            }
            else if (id == C_SEPHIE_MAVEN_CONVICT)
            {
                for (int t = 0; t < Math.Min(space, 2 + (int)((a.upgraded ? 1 : 0))); ++t) body(f, ref l, 0, false);
                if (a.se) l.future += 9;
            }
            else if (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR)
            {
                int count = Math.Min(space, 1 + (int)((a.se ? 1 : 0)) + (int)((id == C_DEVOTED_RESEARCHER && cost >= 2 ? 1 : 0)));
                for (int t = 0; t < count; ++t)
                {
                    int n = f.volunteer + l.volunteer;
                    int d = n < 3 ? 0 : (n < 5 ? 6 : 15) + f.strength + l.str;
                    if (d > 0) strike(f, ref l, bestTarget(f, l, d), d);
                    int b = Math.Max(0, 6 + f.dex + l.dex);
                    l.block += f.frail ? b * 3 / 4 : b;
                    ++l.volunteer;
                    ++l.draw;
                    ++l.attacks;
                    ++l.plays;
                }
            }
            else if (id == C_GREA_MYSTERIAN_DRAGONESS && (a.upgraded || a.se))
            {
                int str = a.superAttack;
                l.str += str;
                strike(f, ref l, bestTarget(f, l, 4 + str), 4 + str + f.strength);
                if (a.se && space > 1 && l.energy > 0)
                {
                    int d = 5 * Math.Max(0, (str >= 5 ? 4 : 3) + f.strength + l.str);
                    if (f.size == 1) strike(f, ref l, 0, d, 5);
                    else l.future += .33f * Math.Min(55, d);
                    --l.energy; ++l.spent;
                }
                ++l.boost;
            }
            else if (id == C_BELL_WITCH || id == C_POPPY_MYSTERIAN_SECRETARY || id == C_MYSTERIAN_KNOWLEDGE ||
                      id == C_HANNA_MYSTERIAN_MAID || id == C_MS_MIRANDA_ADORED_ACADEMIC)
            {
                bool both = id == C_BELL_WITCH || (a.se && (id == C_HANNA_MYSTERIAN_MAID || id == C_MS_MIRANDA_ADORED_ACADEMIC));
                bool shield = both || (id != C_POPPY_MYSTERIAN_SECRETARY && f.incoming - l.block >= 7);
                if (shield)
                {
                    int b = (id == C_BELL_WITCH && a.se ? 10 : a.upgraded ? 7 : 5) + l.dex + f.dex;
                    l.block += Math.Max(0, b); l.future += 2.3f;
                    ++l.boost;
                }
                if (!shield || both)
                {
                    int d = 6 + f.strength + l.str;
                    int k = bestTarget(f, l, d);
                    strike(f, ref l, k, d);
                    if (k >= 0 && !f.foe[k].vulnerable && (f.foe[k].artifact == 0)) l.vulnerability |= 1 << k;
                    ++l.boost; ++l.debuffs;
                }
            }
            else if (id == C_SCOURGE_OF_THE_OMNISCIENT && j >= 0)
            {
                var t = f.foe[j];
                if ((t.artifact == 0)) l.future += Math.Min(40f, .105f * t.hp * (a.se ? 1f : .45f));
            }
            if (a.skill || id == C_MS_MIRANDA_ADORED_ACADEMIC || id == C_WOODSONG_HAIKUMASTER) ++l.boost;
            if (id == C_CRYSTALSPAWN && a.target < 0 && f.maxHP - f.hp < 2) l.hpTax += 2;
            if (id == F_FRANTIC_ESCAPE && f.digger) { ++l.draw; ++l.energy; }
            return true;
        }
        internal sealed class Slot
        {
            internal int src = 0, order = 0, count = 0, evolve = -1;
            internal int[] plays = new int[MaxEnemies + 1];
        }
        internal static bool flag(int n, int[][] ti, int row, int key)
        {
            for (int j = row + 1; j < n && ti[j][3] == row; ++j) if (ti[j][1] == key) return true;
            return false;
        }
        internal static bool inspect(Frame f, int n, int m, int[] h, int[][] ti, float[][] tf,
                            int[][] ci, float[][] cf, float[][] meta)
        {
            if (m > MaxActions) return false;
            f.hp = h[8]; f.maxHP = h[9]; f.turn = (int)(tf[0][9]); f.space = h[27]; f.energy = (int)(tf[0][6]);
            f.elite = tf[0][14] == 2;
            f.boss = tf[0][14] == 3;
            int big = 0;
            for (int j = 0; j < n; ++j)
            {
                var r = ti[j];
                int k = r[0], id = r[1], z = r[2];
                var t = tf[j];
                if (k == Creature && z == Enemy && (t[3] != 0) && (t[4] != 0))
                {
                    if (f.size == MaxEnemies) return false;
                    var e = f.foe[f.size++];
                    e.row = j; e.hp = (int)(t[0]); e.maxHP = (int)(t[1]); e.shield = (int)(t[2]); e.attack = (int)(t[8]); e.id = id;
                    if (id == N_DOWNFALL_RUNE_EARTH) f.earth = true;
                    if (id == N_DOWNFALL_RUNE_CRYSTAL) f.crystal = true;
                    if (id == N_DOWNFALL_RUNE_SPELLBOOST) f.enemyBoost = true;
                    big = Math.Max(big, (int)t[1]);
                }
                else if (k == Power && z == Enemy)
                {
                    int ix = f.enemy(r[3]);
                    if (ix < 0) continue;
                    var e = f.foe[ix];
                    if (id == B_ARTIFACT_POWER) e.artifact = (int)(t[0]);
                    if (id == B_SANDPIT_POWER) f.sand = (int)(t[0]);
                    if (id == B_PERSONAL_HIVE_POWER) f.hive = (int)(t[0]);
                    if (id == B_DOOM_POWER) e.doom = (int)(t[0]);
                    if (id == B_VULNERABLE_POWER) e.vulnerable = true;
                    if (id == B_MINION_POWER) e.minion = true;
                    if (id == X_BEELZEBUB_FIELD_POWER) f.field = true;
                    if (id == X_BEELZEBUB_OMEN_POWER)
                    {
                        f.king = true; f.need = (int)t[12]; f.gap = (int)(t[13] - t[14]); f.needBlock = (int)(t[16] - t[15]);
                    }
                }
                else if (k == Power && z == Ally)
                {
                    if (id == B_STRENGTH_POWER || id == X_GREAS_EMBER_TEMP_STR_POWER) f.strength = (int)(f.strength + t[0]);
                    if (id == B_DEXTERITY_POWER) f.dex = (int)(t[0]);
                    if (id == B_FRAIL_POWER) f.frail = true;
                    if (id == B_WEAK_POWER) f.weak = true;
                    if (id == X_DOWNFALL_EARTH_DIGGER_POWER) f.digger = true;
                    if (id == X_ARCANE_ITEM_SHOP_POWER) f.shop = (int)(t[0]);
                    if (id == X_ARULUMAYA_MYSTIC_SEER_POWER) f.drawEngine = true;
                }
                else if (k == 15 && z == Ally && t[0] == 5)
                {
                    f.subject = (int)(t[9]); f.volunteer = (int)(t[10]); f.myst = (int)(t[11]); f.played = (int)(t[14]);
                }
                else if (k == Relic && z == Ally)
                {
                    if (id == R_WITCH_HAT || id == R_WITCHS_MIRACLE_HAT) f.hat = t[6] == 0;
                    if (id == L_ICE_CREAM) f.haste = true;
                    if (id == L_THROWING_AXE) f.axe = true;
                    if (id == L_PEN_NIB && t[0] >= 9) f.pen = true;
                }
                else if (k == 6 && z == Ally) ++f.pots;
                if (k == Card && f.enemyBoost && z == Enemy && id == C_STORMY_BLAST) f.spellPenalty += 3;
                if (k == Card && f.enemyBoost && z == Enemy && id == C_WILLIAM_MYSTERIAN_STUDENT) f.spellPenalty += 2;
                if (k != Card || !(z == Hand || z == 4 || z == 5 || z >= 16)) continue;
                if (scourgeSource(id)) ++f.scourge;
                if (id == C_ECSTATIC_SCHOLAR) ++f.schol;
                if (id == C_GUILD_ASSEMBLY || id == C_SEPHIE_MAVEN_CONVICT || id == C_ARULUMAYA_MYSTIC_SEER ||
                   id == C_GREA_MYSTERIAN_DRAGONESS || id == C_HUMANE_LOVE || id == C_MYSTERIAN_PARTY) ++f.enhancers;
                if (z != Hand) continue;
                ++f.hand;
                if (id == C_HUMANE_LOVE) ++f.love;
                if (id == C_OBSESSED_TEST_SUBJECT) ++f.held;
            }
            if ((f.size == 0)) return false;
            for (int z = 0; z < f.size; ++z)
            {
                if (!f.foe[z].minion) ++f.main;
                if ((f.foe[z].artifact == 0) && !f.foe[z].minion) f.artifactFree = true;
            }
            for (int j = 0; j < m; ++j)
            {
                int k = ci[j][0], s = ci[j][1]; f.value[j] = Invalid;
                f.damage[j] = 0; f.remaining[j] = 0;
                if (k == End) f.incoming = (int)(cf[j][10]);
                if (k == Play && s >= 0 && (f.shop != 0) && cf[j][12] > 0 && (meta[ti[s][1]][Skill] == 0)) f.shopOnline = true;
                if (k == Super) ++f.se;
                if (k == Fuse && s >= 0 && ti[s][1] == C_ECSTATIC_SCHOLAR) f.canFuse = true;
            }
            f.boss |= (f.king);
            f.keep = f.turn <= 4 && (f.boss || big >= 160) && (f.scourge != 0) && f.artifactFree;
            return true;
        }

        internal static Option create(Frame f, int n, int[][] ti, float[][] tf, int[][] ci,
                             float[][] cf, float[][] meta, int play, int evo)
        {
            int s = ci[play][1], d = ci[play][2], id = ti[s][1];
            var x = tf[s];
            var t = evo >= 0 ? tf[ci[evo][2]] : x;
            var v = cf[play];
            var a = new Option();
            a.choice = evo >= 0 ? evo : play;
            a.id = id;
            a.target = f.enemy(d);
            a.skill = (meta[id][Skill] != 0) && (x[24] == 0);
            a.transform = evo >= 0;
            a.se = evo >= 0 ? ci[evo][0] == Super : flag(n, ti, s, M_SUPER_EVOLVED);
            a.upgraded = (t[3] != 0) || a.se;
            if (id == C_GUILD_ASSEMBLY) a.upgraded = t[3] >= 3 || a.se;
            a.cost = Math.Max(0, (int)x[0]);
            if (evo >= 0) a.cost = Math.Max(0, Math.Min(a.cost, (int)t[0]));
            a.gain = Math.Max(0, (int)v[12]);
            a.hat = a.skill && f.hat && a.gain > 0;
            a.hits = Math.Max(1, (int)v[5]);
            a.damage = Math.Max(0, (int)v[6]);
            a.block = Math.Max(0, (int)v[8]);
            a.draw = Math.Max(0, (int)v[13]);
            a.drains = (x[22] != 0);
            a.destroy = (x[23] != 0);
            a.superAttack = id == C_GREAS_EMBER ? (int)t[7] : 4 + (((x[3] != 0) && evo >= 0) ? 1 : 0);
            a.group = f.size > 1 && a.target < 0 && a.damage > 0 && v[4] * a.hits < a.damage;
            if (a.group) a.damage = (int)(v[4] * a.hits);
            if (evo >= 0)
            {
                if (a.damage > 0) a.damage += ((int)(clip(t[16] - x[16], 0, 10))) * a.hits;
                if (a.block > 0) a.block += ((int)(clip(t[17] - x[17], 0, 10)));
                if (a.se && ((f.enhancers != 0) || (f.scourge != 0) || (f.schol != 0) || f.boss))
                {
                    a.bias -= 5.0f;
                    if (f.keep && id != C_SCOURGE_OF_THE_OMNISCIENT && id != C_GUILD_ASSEMBLY) a.bias -= 16;
                }
                else a.bias -= a.se ? 1.35f : .35f;
            }
            // Only draws (not created cards) contribute unknown hand value. The
            // generated subjects, spells and free blocks are resolved separately.
            bool major = f.boss || f.elite;
            switch (id)
            {
                case C_HUMANE_LOVE:
                case C_ENAMORED_RESEARCHER:
                case C_DEVOTED_RESEARCHER:
                case C_SEPHIE_MAVEN_CONVICT:
                case C_OBSIDIAN_RAVEN:
                case C_BELL_WITCH:
                case C_MYSTERIAN_KNOWLEDGE:
                case C_POPPY_MYSTERIAN_SECRETARY:
                case C_MS_MIRANDA_ADORED_ACADEMIC:
                case C_GREA_MYSTERIAN_DRAGONESS:
                    a.draw = 0; break;
                case C_OBSESSIVE_SCHOLAR: case C_HANNA_MYSTERIAN_MAID: a.draw = Math.Max(0, a.draw - 1 - (a.se ? 1 : 0)); break;
                case C_ECSTATIC_SCHOLAR:
                    a.draw = Math.Min(Math.Max(0, f.space + 1), 2 + (int)((a.upgraded ? 1 : 0)));
                    if (a.se && (f.canFuse || flag(n, ti, s, M_FUSED))) a.bias += Math.Min(12, f.maxHP - f.hp);
                    break;
                case C_GUILD_ASSEMBLY:
                    a.draw = 1 + (int)((t[3] >= 1 || a.se ? 1 : 0));
                    if (t[3] >= 2 || a.se) a.block = Math.Max(10 + f.dex, a.block);
                    break;
                case C_FORESIGHT: a.draw = a.se ? 3 : 1; break;
                case C_MYSTERIAN_CIRCLE: a.bias += a.upgraded ? 3 : 2; break;
                case C_BEELZEBUB_CHAOS_MATTER_CARD: a.bias += 6; break;
                case C_BEELZEBUB_FLY_BROOD_CARD: a.bias += 5; break;
                case C_MR_BERTRAND_SCHOOL_MAGUS:
                    if ((a.cost == 0) && (a.damage == 0)) { a.block += 5 + f.dex; a.draw = 0; a.bias += 2; }
                    break;
                case C_O_LHYNKAL_THE_FOOL: a.draw = 0; a.bias += f.keep ? 30 : major ? 10 : 5; break;
                case C_LHYNKAL_WANDERING_FOOL: a.bias += major ? 9 : 3; break;
                case C_ARCANE_ITEM_SHOP:
                    if ((a.cost == 0)) a.bias += major ? 20 : 10;
                    else if (major && f.turn <= 3) a.bias += !a.upgraded ? 19 : 13;
                    break;
                case C_ARULUMAYA_MYSTIC_SEER: if (!f.drawEngine) a.bias += major ? 24 : 12; break;
                case C_YUKISHIMA_MASTER_BIOGRAPHER: if (f.turn < 4) a.bias += major ? 10 : 2; break;
                case C_SPELLBOUND_PROFESSOR: if (a.se) a.bias += 8; break;
                case C_ADVENT_OF_THE_ELD_CRYSTALS:
                    a.draw = 0; a.bias += a.se ? 6 : 3; break;
                case C_CRYSTALSPAWN:
                    if (a.target < 0 && f.maxHP - 2 >= f.hp) a.bias += 3;
                    break;
                default: break;
            }
            return a;
        }

        // One decreasing sequence of energy allocations per physical hand. The beam
        // never decides an illegal target or creates an action. At most one option for
        // each occupied slot can appear in a line, including generated followups.
        internal static void search(Frame f, int n, int m, int[][] ti, float[][] tf,
                           int[][] ci, float[][] cf, float[][] meta)
        {
            var slots = Enumerable.Range(0, MaxActions).Select(_ => new Slot()).ToArray();
            int total = 0;
            for (int s = 0; s < n; ++s)
            {
                if (ti[s][0] != Card || ti[s][2] != Hand) continue;
                if (total >= MaxActions) break;
                Slot g = slots[total];
                g.src = s;
                g.order = priority(ti[s][1], (int)(tf[s][0]));
                for (int i = 0; i < m; ++i) if (ci[i][1] == s)
                    {
                        if ((ci[i][0] == Evolve || ci[i][0] == Super) && ci[i][2] >= 0) g.evolve = i;
                        if (ci[i][0] == Play && g.count < MaxEnemies + 1) g.plays[g.count++] = i;
                    }
                if (g.count == 0)
                {
                    g.evolve = -1;
                    // A boostable attack that's too expensive is NOT a root action.
                    // Simulate only its downstream value after legal discounts.
                    if (ti[s][1] != C_BLAZE_DESTROYER || (tf[s][12] != 0) || tf[s][0] <= f.energy) continue;
                    g.plays[g.count++] = -1;
                }
                // Break ties on public source and target rows, never on action position.
                for (int i = 1; i < g.count; ++i)
                {
                    for (int j = i; j > 0 && ci[g.plays[j - 1]][2] > ci[g.plays[j]][2]; --j)
                    { (g.plays[j - 1], g.plays[j]) = (g.plays[j], g.plays[j - 1]); }
                }
                ++total;
            }
            Array.Sort(slots, 0, total, Comparer<Slot>.Create((a, b) => a.order == b.order ? a.src.CompareTo(b.src) : a.order.CompareTo(b.order)));
            const int Capacity = Beam * (1 + 2 * (MaxEnemies + 1));
            var beam = new Line[Beam];
            var choices = new Line[Capacity];
            int active = 1;
            ref var root = ref beam[0];
            root.energy = f.energy;
            for (int j = 0; j < f.size; ++j) { root.health[j] = f.foe[j].hp; root.armor[j] = f.foe[j].shield; }
            for (int i = 0; i < m; ++i) if (ci[i][0] == End) { f.value[i] = estimate(f, root).value; f.remaining[i] = f.incoming; }
            for (int k = 0; k < total; ++k)
            {
                var slot = slots[k];
                int count = 0;
                for (int b = 0; b < active; ++b) choices[count++] = beam[b];
                for (int i = 0; i < slot.count; ++i)
                {
                    for (int e = 0; e < 1 + ((slot.evolve >= 0) ? 1 : 0); ++e)
                    {
                        var a = new Option();
                        if (slot.plays[i] < 0)
                        {
                            a.choice = -1; a.target = -1; a.cost = (int)tf[slot.src][0];
                            a.id = C_BLAZE_DESTROYER; a.damage = (int)tf[slot.src][16]; a.hits = 1;
                        }
                        else a = create(f, n, ti, tf, ci, cf, meta, slot.plays[i], (e != 0) ? slot.evolve : -1);
                        for (int b = 0; b < active; ++b)
                        {
                            ref var l = ref choices[count];
                            l = beam[b];
                            if (!add(f, a, ref l)) continue;
                            ++count;
                            var y = estimate(f, l);
                            l.merit = y.value + Math.Min(4, l.energy) * 2.7f;
                            // Credit all members of the line. Recording partial lines
                            // too keeps alternatives from disappearing after pruning.
                            for (ulong mask = l.mask; (mask != 0); mask &= (mask - 1))
                            {
                                var c = System.Numerics.BitOperations.TrailingZeroCount(mask);
                                if (y.value > f.value[c])
                                {
                                    f.value[c] = y.value; f.remaining[c] = y.loss; f.damage[c] = y.damage;
                                }
                            }
                        }
                    }
                }
                if (k + 1 == total) break;
                if (count > Beam) { Prune(choices, count, Beam); }
                active = Math.Min(Beam, count);
                Array.Copy(choices, beam, active);
            }
        }
    }

    internal static partial class Planning
    {
        // How much of a potion's present effect offsets losing it for a later fight?
        // Compare the residual after the best card-only line with what a potion saves.
        internal static float potion(Frame f, int id, float[] v, float loss, bool kill, float saved, int danger)
        {
            bool final = f.king || f.boss, hard = f.elite || final;
            bool urgent = loss >= f.hp - 1 || (loss >= 5 && f.hp < 18);
            int limit = final ? 4 : f.elite ? 8 : 12;
            bool harm = loss >= limit || urgent;
            if (id == P_FRUIT_JUICE) return 23;
            if (id == P_BLOOD_POTION) return f.hp < .75f * f.maxHP || urgent ? 22 : -16;
            if (id == P_REGEN_POTION) return f.hp <= f.maxHP - 11 && !kill && f.turn <= 3 ? 20 : -14;
            if (kill) return -18;
            if (id == P_STRENGTH_POTION || id == P_DEXTERITY_POTION || id == P_HEART_OF_IRON || id == P_LIQUID_BRONZE ||
               id == P_POWER_POTION || id == P_BLESSING_OF_THE_FORGE || id == P_SOLDIERS_STEW)
            {
                if (hard && f.turn == 1 && (final || f.hp < .83f * f.maxHP || f.pots >= 2 || f.incoming >= 22))
                    return id == P_BLESSING_OF_THE_FORGE && f.hand < 4 ? 2 : 18;
                return urgent && f.turn <= 3 ? 11 : -11;
            }
            if (id == P_ENERGY_POTION)
            {
                if ((f.hand == 0) || f.energy > 2) return -12;
                if ((f.need == Energy || (f.seal != 0)) && f.hand >= 3 && f.energy < 2) return 14;
                if (f.energy >= 1 && !urgent) return -6;
                return harm && f.hand >= 2 ? 10 : hard && f.energy == 0 && f.hand >= 3 ? 3.8f : -12;
            }
            if (id == P_GHOST_IN_A_JAR) return (loss >= 20 || urgent) ? 20 : -16;
            if (id == P_BLOCK_POTION || id == P_WEAK_POTION || id == P_SHACKLING_POTION || id == P_SPEED_POTION ||
               id == P_FORTIFIER)
            {
                if (id == P_SPEED_POTION) return harm && f.energy > 0 && f.hand > 1 ? 13 : -14;
                if (!harm) return -13;
                if (saved < 2 && id != P_FORTIFIER) return -6;
                return 6 + clip(saved * .5f, 0, 8) + 4 * (urgent ? 1 : 0);
            }
            if (id == P_SWIFT_POTION || id == P_CLARITY || id == P_GAMBLERS_BREW || id == P_SNECKO_OIL ||
               id == P_DROPLET_OF_PRECOGNITION || id == P_RADIANT_TINCTURE)
            {
                if ((f.energy == 0) || f.space < 1) return -14;
                return harm && f.space >= 2 ? 11 : hard && f.space >= 5 && f.energy >= 2 && f.turn >= 2 ? 4 : -9;
            }
            if (id == P_VULNERABLE_POTION || id == P_FLEX_POTION || id == P_DUPLICATOR)
            {
                return hard && f.energy >= 2 && f.hand >= 4 ? 14 : urgent && f.energy > 0 ? 5 : -11;
            }
            if (id == P_FIRE_POTION || id == P_EXPLOSIVE_AMPOULE || id == P_POTION_SHAPED_ROCK || id == P_POWDERED_DEMISE)
            {
                if ((harm || hard) && ((v[14] != 0) || ((v[7] != 0) && saved >= 5))) return 14 + Math.Min(saved / 5, 5f);
                if ((danger != 0) && (v[7] != 0)) return 10;
                if (hard && loss >= 5 && (f.energy == 0)) return 3 + clip(saved / 3, 0, 5);
                return -10;
            }
            if (id == P_SKILL_POTION || id == P_ATTACK_POTION || id == P_COLORLESS_POTION || id == P_DISTILLED_CHAOS)
                return harm && f.space >= 1 ? 10 : hard && f.space >= 2 && f.turn >= 2 && f.energy <= 1 ? 4 : -9;
            return urgent ? 6 : hard && harm ? 3 : -10;
        }
    }

    internal static int planning(int n, int m, int[] h, int[][] ti, float[][] tf,
                            int[][] ci, float[][] cf, float[][] meta,
                            float[][] @out, float[][]? info)
    {
        int err = synergy(n, m, h, ti, tf, ci, cf, meta, @out);
        if ((err != 0) || h[1] != 1 || m < 2) return err;
        Planning.Frame f = new();
        if (!Planning.inspect(f, n, m, h, ti, tf, ci, cf, meta)) return 0;
        Planning.search(f, n, m, ti, tf, ci, cf, meta);
        float best = Planning.Invalid, loss = f.incoming;
        int danger = (f.incoming >= f.hp ? 1 : 0);
        bool kill = false, drain = false, scaling = false, cheap = false, reveal = false;
        bool hasCharge = false, readySpell = false, artifactBreak = false, surge = false;
        int attacks = 0, light = 0;
        for (int i = 0; i < m; ++i)
        {
            int k = ci[i][0], s = ci[i][1];
            if (f.value[i] > best) { best = f.value[i]; loss = f.remaining[i]; }
            else if (f.value[i] == best) loss = Math.Min(loss, f.remaining[i]);
            if (k != Play || s < 0) continue;
            int id = ti[s][1];
            var v = cf[i];
            kill |= (v[14] > 0);
            if ((tf[s][22] != 0) && f.maxHP > f.hp && v[6] > 0) drain = true;
            if (id == C_GREAS_EMBER || id == C_MYSTERIAN_MISSILE) readySpell = true;
            if (id == C_MYSTERIAN_MISSILE || id == C_CRYSTALSPAWN || (tf[s][23] != 0)) artifactBreak = true;
            if (id == C_GUILD_ASSEMBLY || id == C_MYSTERIAN_PARTY) scaling = true;
            if (tf[s][0] <= v[12] && v[13] > 0)
            {
                cheap = true;
                if (id == C_INSIGHT || id == C_FORESIGHT || id == C_VOLUNTEER_TEST_SUBJECT ||
                   id == C_MYSTERIAN_PARTY || id == C_GUILD_ASSEMBLY) reveal = true;
            }
            if (v[6] > 0 && id != C_GREAS_INFERNO) attacks++;
            if (tf[s][0] == 0 && v[6] > 0) ++light;
            if (id == C_GREAS_INFERNO) hasCharge = true;
            if (id == C_SCOURGE_OF_THE_OMNISCIENT) surge = true;
        }
        f.seal = (@out[0][EnergyNeed] > 0 ? 1 : 0);
        bool hard = f.elite || f.boss;
        bool defend = loss >= 4 || f.incoming >= f.hp || f.incoming >= 23;
        bool injured = f.hp + 6 <= f.maxHP;
        for (int i = 0; i < m; ++i)
        {
            int k = ci[i][0], s = ci[i][1], t = ci[i][2];
            bool evo = k == Super || k == Evolve;
            bool se = k == Super;
            var v = cf[i];
            float old = @out[i][Score];
            ref float score = ref @out[i][Score];
            bool planned = f.value[i] > Planning.Invalid;
            float regret = planned ? clip(best - f.value[i], 0, 28) : 0;
            if ((info != null))
            {
                info[i][0] = f.value[i]; info[i][1] = f.remaining[i]; info[i][2] = f.damage[i]; info[i][3] = regret;
            }
            if (k == End)
            {
                // With no useful energy spend left, waiting can be better than
                // consuming a potion or a future evolution.
                score = kill ? -14 : (f.incoming > loss + 1 || drain) ? -5f : 0;
                if ((danger != 0)) score = -21;
                continue;
            }
            if (s < 0) continue;
            var x = tf[s];
            int id = ti[s][1], j = f.enemy(t);
            int cost = Math.Max(0, (int)x[0]);
            bool super = Planning.flag(n, ti, s, M_SUPER_EVOLVED);
            bool upgraded = x[3] > 0;
            bool strong = super || upgraded;
            bool effective = cost <= v[12];
            bool target = j >= 0;
            bool minion = target && f.foe[j].minion;
            bool hardSeal = f.keep && id != C_GUILD_ASSEMBLY && id != C_SCOURGE_OF_THE_OMNISCIENT;
            float saved = f.incoming - v[10];
            bool impact = planned && regret < .2f;
            if (k == Discard) { score = -19; continue; }
            if (k == Potion)
            {
                score = Planning.potion(f, id, v, loss, kill, saved, danger);
                continue;
            }
            if (k == Play || evo)
            {
                float prior = clip(old, -14, 19);
                score = .44f * prior;
                score += planned ? 2.5f - clip(.89f * regret, 0, 14) : 0;
                if (impact) score += .9f;
            }
            if (k == Play)
            {
                if (effective && v[13] > 0 && f.space >= 1) score += 2.5f;
                if (effective && v[6] > 0) score += 2.1f;
                if (reveal && !effective && v[13] == 0 && (v[14] == 0) && (x[22] == 0)) score -= 2f;
                if (readySpell && v[6] > 0 && id != C_MYSTERIAN_MISSILE && id != C_GREAS_EMBER && (v[14] == 0)) score -= 3.5f;
                if (f.pen && v[6] > 0 && v[6] < 18 && (v[14] == 0) && attacks > 1) score -= 2;
                if ((v[14] != 0) && (!drain || (x[22] != 0))) score += 20;
                if (v[7] > 0 && (v[14] == 0) && (!minion || saved > 0)) score += 1.5f;
                if (f.boss && !f.crystal && minion && f.foe[j].hp > 30 && (v[7] == 0) && (f.main != 0) && (saved == 0)) score -= 7;
                // The living crystal retaliates with Dazed on EACH unblocked hit
                // to its leader, including multi-hits. Focus the crystal first.
                if (f.crystal && f.size > 1 && target && v[6] > 0 && (v[14] == 0))
                {
                    if (minion) score += f.foe[j].maxHP > 100 ? 15 : 11;
                    else if (f.foe[j].hp > 55 && v[6] > f.foe[j].shield) score -= 13;
                }
                // A sediment hit refunds the next Escape. A zero Sandpit counter
                // kills even through block. Extra copies are worth saving.
                if (f.earth && minion && !f.digger && v[6] > 0 && (v[6] <= 10 || f.sand <= 3)) score += 8.3f;
                if (id == F_FRANTIC_ESCAPE && f.sand > 0 && !kill)
                {
                    if (f.sand == 1) score = 33;
                    else if (f.digger) score = cost < 2 ? 19 : 11;
                    else if (f.sand <= 2) score = 13;
                    else score = -7;
                }
                if (id == F_ENTHRALLED && f.energy >= cost && f.hand > 1) score += 16;
                if ((f.spellPenalty != 0) && (meta[id][Skill] != 0) && (v[14] == 0) && f.hp <= f.incoming + f.spellPenalty &&
                   v[8] < f.spellPenalty && (v[12] == 0) && (v[7] == 0) && v[6] < 10) score -= 9;
                if ((f.hive != 0) && (v[14] == 0) && v[6] > 0 && v[6] <= 6 * v[5] && (x[23] == 0) && (x[22] == 0) && v[8] == 0)
                    score -= Math.Min(4, f.hive) * 1.3f;
                if (target && f.boss && !minion && v[6] > 0 && f.size > 1) score += 1.5f;
                if (id == C_GREAS_EMBER)
                {
                    score += hasCharge ? 11 : (attacks != 0) ? 6 : 3;
                    if (f.need == Debuffs || f.need == DebuffsOrBlock) score -= 1;
                }
                if (id == C_MYSTERIAN_MISSILE)
                {
                    if (target && f.foe[j].vulnerable && f.size > 1) score -= 1.7f;
                    if (target && !minion && (f.foe[j].artifact != 0) && (surge || (f.scourge != 0))) score += 6;
                    score += 3;
                }
                if (id == C_MYSTERIAN_CIRCLE) score += 1.9f;
                if (id == C_BEELZEBUB_FLY_BROOD_CARD) score += 15;
                if (id == C_BEELZEBUB_CHAOS_MATTER_CARD && (danger == 0)) score += 2.5f;
                if (id == C_MYSTERIAN_PARTY && super) score += 12;
                if (id == C_GUILD_ASSEMBLY && (super || x[3] >= 3)) score += 19;
                if (id == C_LHYNKAL_WANDERING_FOOL)
                {
                    if (!minion) score += 4;
                    if (super && f.space >= 2) score += 6;
                }
                if (id == C_GREAS_INFERNO && !readySpell && (light == 0 || (f.energy == 0))) score += 1.25f;
                if (id == C_GREA_MYSTERIAN_DRAGONESS && strong && f.energy > 1) score += super ? 7 : 3;
                if (id == C_ECSTATIC_SCHOLAR && super && f.canFuse && !Planning.flag(n, ti, s, M_FUSED)) score -= 13;
                if (id == C_ENAMORED_RESEARCHER)
                {
                    if ((f.love != 0) && f.space >= 2 && f.energy > 0) score += 6;
                    if (f.space == 0 || (f.energy == 0 && (v[12] == 0) && !f.shopOnline)) score -= 5;
                }
                if (id == C_HUMANE_LOVE && (f.held != 0) && strong && f.space > 0) score += 5;
                if (id == C_OBSESSED_TEST_SUBJECT)
                {
                    if ((f.love != 0) && f.energy > 0 && (v[14] == 0) && f.space > 1) score -= 3;
                    if ((x[22] != 0) && f.maxHP > f.hp && v[6] > 0 && (!target || v[6] > f.foe[j].shield)) score += 7;
                    if ((x[23] != 0) && !minion && (v[7] == 0)) score += 1.75f;
                    if ((x[10] != 0) && cost > 0 && (v[7] == 0) && f.subject >= 5 && f.incoming <= 0 && attacks > 1) score -= 1;
                    if (f.subject >= 4 && !minion && cost == 1 && f.energy > 0) score += 1.8f;
                }
                if (id == C_MR_BERTRAND_SCHOOL_MAGUS && cost >= 2 && v[6] < 10 && (v[7] == 0) && f.hand >= 3)
                    score -= 6;
                if (id == C_BLAZE_DESTROYER)
                {
                    if (cost == 0) score += 6;
                    else if (cheap && (v[14] == 0)) score -= 3;
                }
                if (id == C_O_LHYNKAL_THE_FOOL) score += f.keep ? 8 : 2;
                if (id == C_SCOURGE_OF_THE_OMNISCIENT)
                {
                    if ((f.se != 0) && hard && f.artifactFree) score -= 18;
                    else if (target && f.foe[j].artifact > 0) score -= artifactBreak ? 19 : 9;
                    else if (!minion && hard) score += 12;
                    if (minion) score -= 16;
                }
                if (id == C_ARCANE_ITEM_SHOP)
                {
                    if ((cost == 0)) score += 15;
                    else if (f.turn >= 4 && cost > 1 && upgraded) score -= 19;
                    else if (cost >= 3 && f.turn <= 3 && hard && f.incoming <= 4 && (f.shop == 0) && !upgraded) score += 4.5f;
                    else if (cost >= 3 && f.incoming > 7 && !f.shopOnline) score -= 6;
                }
                if (id == C_YUKISHIMA_MASTER_BIOGRAPHER && (defend || f.turn >= 4)) score -= 7;
                if (id == C_ARULUMAYA_MYSTIC_SEER && !f.drawEngine) score += cost == 0 ? 10 : 3;
                if (id == C_CRYSTALSPAWN)
                {
                    if (target && (f.foe[j].artifact != 0) && surge) score += 22;
                    else if (!target && f.hp >= f.maxHP - 1 && !defend && (f.shop == 0) && attacks == 0) score -= 8;
                    else if (target && @out[i][DebuffNeed] > 0 && v[10] <= 6 && !minion) score += 7;
                }
                if (f.boss && f.need == Debuffs && (id == C_MYSTERIAN_MISSILE || (x[23] != 0))) score += 4;
                if (f.field && ((x[23] != 0) || id == C_MYSTERIAN_MISSILE) && f.incoming >= 2 && (v[14] == 0)) score -= 5;
                if (!kill && scaling && !super && (v[7] == 0) && f.axe && f.played == 0 && f.turn == 1) score -= 5;
            }
            else if (evo)
            {
                int price = t >= 0 ? Math.Min(cost, Math.Max(0, (int)tf[t][0])) : cost;
                bool usable = f.energy >= price;
                if (!usable && (x[10] == 0)) score -= 12;
                if (kill && !drain) score -= 10;
                if (usable && !kill)
                {
                    if (impact) score += 2;
                    if (id == C_GUILD_ASSEMBLY && x[3] < 3) score = se ? 35 : 12;
                    if (id == C_MYSTERIAN_PARTY && se && f.myst < 10) score = hard ? 21 : 17;
                    if (id == C_SCOURGE_OF_THE_OMNISCIENT && f.artifactFree) score = se ? 31 : 16;
                    if (id == C_GREA_MYSTERIAN_DRAGONESS && f.energy >= 2 && f.space > 0) score += se ? 9 : 5;
                    if (id == C_OBSESSIVE_SCHOLAR && se) score += 4;
                    if (id == C_HUMANE_LOVE) score += se ? 7 + Math.Min(4, f.held) : 5;
                    if (id == C_ARULUMAYA_MYSTIC_SEER && se && !f.drawEngine && hard) score = 20;
                    if (id == C_ECSTATIC_SCHOLAR && se && f.energy >= 2 && injured &&
                       (f.canFuse || Planning.flag(n, ti, s, M_FUSED))) score = 22;
                    if (id == C_SEPHIE_MAVEN_CONVICT && se && f.space >= 2) score = 21;
                    if (id == C_OBSESSED_TEST_SUBJECT && (x[22] == 0) && se && (f.enhancers != 0)) score -= 4;
                    if (id == C_FORESIGHT && se && f.hand <= 4 && f.energy >= 2 && f.enhancers == 0) score += 4;
                    if (id == C_DEVOTED_RESEARCHER && !se) score = -15;
                }
                if (se && hardSeal && f.hp > loss + 2) score -= 19;
                if (se && (id == C_DORO_STRIKE || id == C_DORO_DEFENSE) && ((f.enhancers != 0) || (f.schol != 0))) score -= 8;
                if (se && (f.schol != 0) && f.hp < .62f * f.maxHP && id != C_ECSTATIC_SCHOLAR &&
                   id != C_GUILD_ASSEMBLY && id != C_SCOURGE_OF_THE_OMNISCIENT && (danger == 0)) score -= 5;
            }
            else if (k == Fuse)
            {
                if (id == C_ECSTATIC_SCHOLAR)
                {
                    score = super && f.energy >= 2 && !Planning.flag(n, ti, s, M_FUSED) ? 27 : -9;
                }
                else if (id == C_OBSESSIVE_SCHOLAR)
                {
                    // The tutor requires a nonbasic attack, ideally a spare subject.
                    score = (f.held != 0) && f.energy >= 1 && f.held >= f.energy && f.hand > 2 ? 9 : -13;
                }
                else if (id == C_SEPHIE_MAVEN_CONVICT)
                {
                    score = f.energy > 0 && f.energy < 3 && f.hand >= 2 && (f.held == 0) ? 7 : -11;
                }
                else score = clip(old, -8, 5);
            }
            else if (k == 24 && ci[i][3] == X_EARTH_SIGIL_POWER)
            {
                score = f.energy > 0 && f.hand >= 2 ? .6f : -12;
            }
            if (!float.IsFinite(score)) return 9;
        }
        return 0;
    }
}
