// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // combat.cc
    // Public decision features for Rune v3. The header is generated from the active v30
    // vocabulary. The function receives no privileged columns, seed, or future draws.

    internal const int Ally = 1, Enemy = 2, Hand = 3, Deck = 7, Preview = 12;
    internal const int Creature = 2, Power = 3, Card = 4, Relic = 5;
    internal const int End = 1, Play = 2, Potion = 3, Discard = 4, Select = 5, Fuse = 19, Evolve = 20, Super = 21, Amulet = 22;
    internal const int Pick = 0, Upgrade = 1, SuperUpgrade = 2, Skill = 3, Attack = 4, IsPower = 5, Boost = 6, Myst = 7, Condemned = 8, Crystal = 9, Curse = 10, Status = 11, Rare = 12, Cost = 13;
    internal const int Score = 0, Strength = 1, CostCut = 2, AmountBoosted = 3, Triggers = 4, Draws = 5, Saved = 6, NetCost = 7, Waste = 8, Fraction = 9, Focus = 10, Sibling = 11, SkillCount = 12, HitNeed = 13, EnergyNeed = 14, DebuffNeed = 15, Danger = 16;
    internal static float clip(float n, float a, float b) { return Math.Min(Math.Max(n, a), b); }

    internal static int core_features(int n, int m, int[] h, int[][] ti, float[][] tf,
                            int[][] ci, float[][] cf, float[][] meta, float[][] @out)
    {
        if (n < 1 || m < 1 || h[2] != n || h[3] != m || h[0] != 30) return 1;
        bool combat = h[1] == 1;
        int hp = h[8];
        float energy = tf[0][6];
        int turn = (int)tf[0][9];
        int boostable = 0, skills = 0, foes = 0, hand = 0, myst = 0, subjects = 0, volunteers = 0, crystals = 0;
        int seals = 0, hits = 0, spent = 0, debuffs = 0, sigils = 0;
        bool watch = false;
        float biggest = 0, totalHP = 0;
        for (int j = 0; j < n; ++j)
        {
            int id = ti[j][1], zone = ti[j][2], k = ti[j][0];
            if (id < 0 || id >= VOCAB_SIZE || ti[j][3] >= n) return 2;
            if (zone == Enemy && k == Creature && tf[j][3] > 0)
            {
                ++foes;
                biggest = Math.Max(biggest, tf[j][1]);
                totalHP += tf[j][0];
            }
            if (zone == Ally && k == Power && id == X_EARTH_SIGIL_POWER) sigils = (int)tf[j][0];
            if (zone == Ally && k == Relic && id == R_BEELZEBUB_TRIBUTE_CASKET)
            {
                seals = (int)tf[j][11]; watch = tf[j][12] > 0;
                hits = (int)tf[j][13]; spent = (int)tf[j][14]; debuffs = (int)tf[j][15];
            }
            if (k != Card || zone != ((h[11] != 0) ? Hand : Deck)) continue;
            ++hand;
            boostable += (int)meta[id][Boost];
            skills += (int)meta[id][Skill];
            myst += (int)meta[id][Myst];
            crystals += (int)meta[id][Crystal];
            if (id == C_HUMANE_LOVE || id == C_ENAMORED_RESEARCHER || id == C_ECSTATIC_SCHOLAR ||
                id == C_OBSIDIAN_RAVEN || id == C_SEPHIE_MAVEN_CONVICT || id == C_OBSESSED_TEST_SUBJECT) ++subjects;
            if (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR || id == C_VOLUNTEER_TEST_SUBJECT) ++volunteers;
        }
        bool hard = watch || biggest >= 140 || totalHP >= 185;
        bool needHits = watch && !(((seals & 1)) != 0), needSpent = watch && !(((seals & 2)) != 0), needDebuff = watch && !(((seals & 4)) != 0);
        float incoming = 0, maxSaved = 0, freeDamage = 0;
        int freeSkills = 0, otherPlays = 0;
        for (int i = 0; i < m; ++i)
        {
            var a = ci[i];
            if (a[1] >= n || a[2] >= n || a[1] < -1 || a[2] < -1) return 3;
            if (a[0] == End) incoming = cf[i][10];
            if (a[0] == Play && a[1] >= 0)
            {
                if (tf[a[1]][0] == 0)
                {
                    freeDamage += Math.Max(0f, cf[i][6]);
                    freeSkills += (int)meta[ti[a[1]][1]][Skill];
                }
                ++otherPlays;
            }
        }
        for (int i = 0; i < m; ++i) if (ci[i][0] == Play) maxSaved = Math.Max(maxSaved, incoming - cf[i][10]);
        bool danger = incoming >= hp || incoming > 0.35f * hp;
        for (int i = 0; i < m; ++i)
        {
            var v = @out[i];
            Array.Clear(v);
            int kind = ci[i][0], src = ci[i][1], dst = ci[i][2];
            var st = cf[i];
            int id = src >= 0 ? ti[src][1] : 0;
            var info = meta[id];
            var self = tf[Math.Max(0, src)];
            bool play = kind == Play, pot = kind == Potion;
            bool preview = dst >= 0 && ti[dst][2] == Preview;
            bool evolve = kind == Evolve || kind == Super;
            bool target = dst >= 0 && ti[dst][2] == Enemy && ti[dst][0] == Creature;
            float targetHP = target ? tf[dst][0] + tf[dst][2] : 0;
            float boost = 0;
            bool super = false;
            if (src >= 0 && ti[src][0] == Card)
            {
                for (int j = src + 1; j < n && ti[j][3] == src; ++j)
                {
                    if (ti[j][1] == M_SPELLBOOST) boost = tf[j][0];
                    if (ti[j][1] == M_SUPER_EVOLVED) super = true;
                }
            }
            float cost = src >= 0 && ti[src][0] == Card ? Math.Max(0f, self[0]) : 0;
            float gain = st[12], draw = clip(st[13], 0, 6);
            float damage = Math.Max(0f, st[6]);
            float saved = clip(incoming - st[10], -25, 25);
            int synergy = (info[Myst] != 0) ? myst : (info[Boost] != 0) ? boostable : (info[Crystal] != 0) ? crystals : 0;
            if ((info[Condemned] != 0)) synergy = (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR ||
                   id == C_VOLUNTEER_TEST_SUBJECT || id == C_SEPHIE_DEPRAVED_CONVICT) ? volunteers : subjects;
            v[Strength] = info[Pick];
            v[CostCut] = preview ? cost - tf[dst][0] : info[Cost] - cost;
            v[AmountBoosted] = boost;
            v[Triggers] = (info[Skill] != 0) ? Math.Max(0f, boostable - info[Boost]) : 0;
            v[Draws] = draw;
            v[Saved] = combat ? saved : 0;
            v[NetCost] = cost - gain;
            v[Waste] = target ? Math.Max(0f, damage - targetHP) : 0;
            v[Fraction] = target ? Math.Min(1f, damage / Math.Max(1f, targetHP)) : 0;
            v[Focus] = target ? targetHP / Math.Max(1f, totalHP) : 0;
            v[Sibling] = synergy;
            v[SkillCount] = skills;
            v[HitNeed] = needHits ? Math.Max(0, 8 - hits) : 0;
            v[EnergyNeed] = needSpent ? Math.Max(0, 5 - spent) : 0;
            v[DebuffNeed] = needDebuff ? Math.Max(0, 6 - debuffs) : 0;
            v[Danger] = danger ? 2 : hard ? 1 : 0;
            if (!combat) continue;
            float score = 0;
            if (play || pot)
            {
                // Early plays with good followups: free sources, draw, and setting up
                // vulnerability before committing damage. Keep the actual cost and hit
                // preview as separate inputs; expected indirect effects are only a bias.
                float immediate = target ? Math.Min(damage, targetHP) : damage;
                score = 0.17f * Math.Min(35f, immediate) + 0.40f * clip(saved, -15, 14)
                         + 2.5f * clip(st[7], 0, 2) + 0.7f * v[Fraction] + 4 * st[14]
                         + 0.84f * clip(gain, 0, 3) + 0.62f * Math.Min(3f, draw);
                if (play)
                {
                    score += 1.3f - 0.45f * cost + 1.85f * ((cost == 0) ? 1 : 0);
                    score += 0.55f * Math.Min(2f, v[Triggers]);
                    if (id == C_FORESIGHT || id == C_INSIGHT) score += 3;
                    if (id == C_GUILD_ASSEMBLY || id == C_MYSTERIAN_PARTY) score += 3;
                    if (id == C_DORO_DEFENSE && incoming == 0 && (gain == 0) && (v[Triggers] == 0)) score -= 1.4f;
                    if (id == C_DORO_STRIKE && incoming >= 6 && maxSaved >= 5) score -= 1.1f;
                    if (id == C_STORMY_BLAST && skills > 1 && (st[7] == 0)) score -= Math.Min(4f, 1.4f * (skills - 1));
                    if (id == C_ADHERENT_OF_ELIMINATION && (energy > cost || (freeSkills != 0)) && (st[7] == 0)) score -= 4;
                    if (id == C_MYSTERIAN_MISSILE || id == C_GREAS_EMBER) score += 4.2f;
                    if (id == C_GREAS_INFERNO) score += (foes > 1 ? 3.6f : 1.2f) + (needHits ? 2 : 0);
                    if (id == C_GREA_MYSTERIAN_DRAGONESS && ((self[3] != 0) || super)) score += 3.2f;
                    if (id == C_MYSTERIAN_KNOWLEDGE || id == C_BELL_WITCH || id == C_POPPY_MYSTERIAN_SECRETARY)
                        score += 3.4f + (energy >= 2 ? 1.1f : 0);
                    if (id == C_HANNA_MYSTERIAN_MAID || id == C_MS_MIRANDA_ADORED_ACADEMIC) score += 2.6f;
                    if (id == C_O_LHYNKAL_THE_FOOL || id == C_LHYNKAL_WANDERING_FOOL) score += 3.6f;
                    if (id == C_SCOURGE_OF_THE_OMNISCIENT) score += clip(targetHP / 18, 0, 8);
                    if (id == C_ARCANE_ITEM_SHOP || id == C_YUKISHIMA_MASTER_BIOGRAPHER ||
                        id == C_KUON_FIVEFOLD_MASTER || id == C_ARULUMAYA_MYSTIC_SEER ||
                        id == C_RAIO_OMEN_OF_TRUTH || id == C_CRAIG_MYSTERIAN_CHANTER)
                        score += (hard ? 5.6f : 2.2f) + (turn <= 2 ? 1.4f : 0);
                    if (id == C_EIR || id == C_ANNE_GREA_MYSTERIAN_DUO || id == C_ITS_RAINING_BLADES) score += 2.5f;
                    if (id == C_HUMANE_LOVE || id == C_ENAMORED_RESEARCHER || id == C_OBSIDIAN_RAVEN) score += 2.6f;
                    if (id == C_DEVOTED_RESEARCHER && incoming >= 5) score += 2.1f;
                    if (id == C_SAGELIGHT_TEACHINGS && !super) score += sigils >= 3 ? 3.5f : incoming >= 6 ? 2.6f : 0.5f;
                    if (id == C_ADVENT_OF_THE_ELD_CRYSTALS) score += 2.6f;
                    if (id == C_CRYSTALSPAWN) score += target ? (needDebuff ? 1.2f : -3.7f) : (hp >= 12 ? 4.4f : 1.6f);
                    if (id == C_DIMENSION_CLIMB) score += 6;
                    if (id == C_DARIA_DIMENSIONAL_WITCH && hand >= 4 && (energy > cost || freeDamage > 4)) score -= 3;
                    if (id == C_MAGIC_OWL && ((self[3] != 0) || super) && (boostable != 0)) score += 1.8f;
                    if (id == C_ABSOLUTE_ZEROBLADE && target &&
                        tf[dst][0] <= 10 + boost * (((self[3] != 0) || super) ? 5 : 3)) score += 6.0f;
                    if (needDebuff && (id == C_MYSTERIAN_MISSILE || id == C_LHYNKAL_WANDERING_FOOL)) score += 1.0f;
                    if (needSpent && spent >= 2 && spent + cost >= 5) score += 0.9f;
                }
                else
                {
                    score += hard ? 0 : -1.8f;
                    if (id == P_POWER_POTION || id == P_STRENGTH_POTION || id == P_DEXTERITY_POTION ||
                        id == P_BLESSING_OF_THE_FORGE || id == P_DUPLICATOR || id == P_LIQUID_BRONZE)
                        score += (hard && turn <= 2 ? 6 : -1);
                    if (id == P_VULNERABLE_POTION && energy >= 2 && hard) score += 5.4f;
                    if (id == P_ENERGY_POTION && needSpent && energy + spent < 5 && otherPlays >= 2) score += 3.0f;
                    if ((id == P_WEAK_POTION || id == P_SHACKLING_POTION || id == P_BLOCK_POTION) && incoming >= 9) score += 2.6f;
                    if (id == P_FIRE_POTION && incoming <= 5 && !hard) score -= 3.2f;
                    if (danger || ((otherPlays == 0) && incoming >= 9)) score += 3.5f;
                }
                if ((st[7] != 0) && foes == 1 && !pot) score += 4;
                if (danger && saved > 0) score += Math.Min(3f, saved / 3);
            }
            else if (evolve && preview)
            {
                float value = kind == Super ? info[SuperUpgrade] : info[Upgrade];
                bool affordable = tf[dst][0] <= energy || self[4] > 0;
                score = 0.7f + (affordable ? 1.65f : 0f) + value;
                if (incoming >= 5 && tf[dst][17] > self[17] && affordable) score += 1.2f;
                if (id == C_DORO_DEFENSE && incoming == 0) score -= 2;
                if (id == C_FORESIGHT && kind == Evolve) score -= 3;
                if (id == C_DORO_STRIKE && hard) score -= 1.0f;
                if (id == C_SAGELIGHT_TEACHINGS && kind == Super && (foes > 1 || incoming > 5)) score += 1.8f;
                if (id == C_SCOURGE_OF_THE_OMNISCIENT && hard && kind == Super) score += 2.5f;
                if (id == C_GREA_MYSTERIAN_DRAGONESS && kind == Evolve) score += 1;
                v[Strength] = value;
            }
            else if (kind == Discard) score = -6;
            else if (kind == Amulet) score = 3;
            @out[i][Score] = score;
            if (!float.IsFinite(score)) return 4;
        }
        return 0;
    }
}
