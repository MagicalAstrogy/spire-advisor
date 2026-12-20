// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // draft.cc
    // Stabilize the v6 public hand search on long encounters. Do not discard
    // actions, edit hand/target references or inspect RNG/hidden draw order.

    internal static partial class DraftRules
    {
        internal static bool apprentice(int id)
        {
            return id == C_ENAMORED_RESEARCHER || id == C_HUMANE_LOVE || id == C_OBSESSIVE_SCHOLAR ||
                id == C_DEVOTED_RESEARCHER || id == C_SEPHIE_MAVEN_CONVICT;
        }
        internal static bool catalyst(int id)
        {
            return id == C_MYSTERIAN_MISSILE || id == C_MYSTERIAN_RITE || id == C_CRYSTALSPAWN;
        }
        internal sealed class Holdings
        {
            internal int junk = 0, spare = 0, heals = 0, sephie = 0, glow = 0, freeSpells = 0, master = 0, myst = 0;
            internal int phoenixNames = 0, heroBlock = 0, tutors = 0, permanent = 0, decay = 0;
            internal bool guild = false, party = false, sword = false, phoenix = false, portal = false, dragon = false, white = false;
            internal bool fourth = false, saveEnergy = false, tempering = false, curse = false, volunteers = false;
            internal bool drawScourge = false, liveScourge = false, boosted = false, cred = false;
        }

        internal static bool component(int n, int[][] ti, int slot, int id)
        {
            return Planning.flag(n, ti, slot, id);
        }
        internal static Holdings summarize(Planning.Frame f, int n, int[][] ti, float[][] tf,
                                  float[][] meta)
        {
            Holdings h = new();
            for (int p = 0; p < f.size; p++)
            {
                int id = f.foe[p].id;
                h.phoenix |= (id == N_DOWNFALL_DRAGON_PHOENIX_BOSS);
                h.portal |= (id == N_DOWNFALL_PORTAL_DESTRUCTION);
                h.dragon |= (id == N_DOWNFALL_DRAGON_NINE_BOSS);
            }
            for (int p = 0; p < n; p++)
            {
                var t = tf[p];
                int k = ti[p][0], id = ti[p][1], z = ti[p][2];
                if (z == Ally)
                {
                    if (k == Creature && (t[5] != 0)) h.heroBlock = (int)(t[2]);
                    if (k == 15 && t[0] == 5) h.phoenixNames = (int)(t[17]);
                    if (k == Power && id == X_DOWNFALL_CHAPTER_FACING_POWER) h.white = t[23] > 0;
                    if (k == Power && id == X_SEPHIE_MAVEN_CONVICT_POWER) h.glow++;
                    if (k == Power && id == X_SEPHIE_MAVEN_CONVICT_USED_POWER) h.cred = true;
                    if (k == Relic && id == L_PAELS_TEARS) h.saveEnergy = true;
                }
                if (k != Card || (z != Hand && z != 4 && z != 5 && z < 16)) continue;
                if (id == C_GUILD_ASSEMBLY && t[3] < 3) h.guild = true;
                if (id == C_MYSTERIAN_PARTY) h.party = true;
                if (id == C_SEPHIE_MAVEN_CONVICT) ++h.sephie;
                if (id == C_LHYNKAL_WANDERING_FOOL) ++h.decay;
                if (id == C_ECSTATIC_SCHOLAR) h.heals++;
                if (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR) h.volunteers = true;
                if (z == 4 || z >= 16)
                {
                    if (apprentice(id) || id == C_GREA_MYSTERIAN_DRAGONESS || id == C_ECSTATIC_SCHOLAR ||
                       id == C_ARULUMAYA_MYSTIC_SEER || id == C_LHYNKAL_WANDERING_FOOL) ++h.tutors;
                    if (id == C_O_LHYNKAL_THE_FOOL || id == C_SCOURGE_OF_THE_OMNISCIENT) h.drawScourge = true;
                }
                if (z != Hand) continue;
                h.master += (id == C_GREA_MYSTERIAN_DRAGONESS ? 1 : 0);
                if (t[4] > 0 && t[0] == 0 && (meta[id][Skill] != 0)) ++h.freeSpells;
                if (t[4] > 0 && (meta[id][Myst] != 0)) ++h.myst;
                if (id == C_DORO_STRIKE || id == C_DORO_DEFENSE || (t[12] != 0) || (t[24] != 0) ||
                   id == F_ENTHRALLED || id == C_DOWNFALL_WHITE_BLACK_CHAPTER || id == C_DOWNFALL_DESPAIR_SALVATION) ++h.junk;
                if (id == C_OBSESSED_TEST_SUBJECT && (t[22] == 0) && (t[23] == 0) && t[0] > 0 && (t[10] == 0)) ++h.spare;
                if (id == C_ELIMINATION_UNLEASHED) h.sword = true;
                if (id == C_O_LHYNKAL_THE_FOOL || id == C_SCOURGE_OF_THE_OMNISCIENT) h.liveScourge = true;
                if (id == C_GREAS_EMBER || id == C_MYSTERIAN_MISSILE || id == C_MYSTERIAN_RITE) h.boosted = true;
                if (id == C_GREAS_INFERNO) h.fourth = true;
            }
            return h;
        }
    }

    internal static int draft(int n, int m, int[] header, int[][] ti, float[][] tf,
                         int[][] ci, float[][] cf, float[][] meta,
                         float[][] @out, float[][]? info)
    {
        int err = planning(n, m, header, ti, tf, ci, cf, meta, @out, info);
        if ((err != 0) || header[1] != 1 || m < 2 || m > Planning.MaxActions) return err;
        Planning.Frame f = new();
        if (!Planning.inspect(f, n, m, header, ti, tf, ci, cf, meta)) return 0;

        var hand = DraftRules.summarize(f, n, ti, tf, meta);
        bool urgent = f.incoming >= f.hp || (f.incoming > 9 && f.hp <= 20);
        bool hard = f.boss || f.elite;
        bool needHits = @out[0][HitNeed] > 0, needSpend = @out[0][EnergyNeed] > 0, needDebuffs = @out[0][DebuffNeed] > 0;
        bool lethal = false, canSpend = false, canEvolve = false, drain = false, canWeaken = false;
        int bestMain = -1, small = 0;
        for (int j = 0; j < f.size; j++)
        {
            if (!f.foe[j].minion && (bestMain < 0 || f.foe[j].maxHP > f.foe[bestMain].maxHP)) bestMain = j;
            if (f.foe[j].maxHP < 45) ++small;
        }
        for (int i = 0; i < m; i++)
        {
            int src = ci[i][1], k = ci[i][0], id = src >= 0 ? ti[src][1] : 0;
            if (k == Super && id == C_SCOURGE_OF_THE_OMNISCIENT) canEvolve = true;
            if (k == Play && src >= 0)
            {
                lethal |= (cf[i][14] > 0);
                canWeaken |= (DraftRules.catalyst(id) || tf[src][23] > 0);
                canSpend |= (needSpend && tf[src][0] >= @out[i][EnergyNeed]);
                if ((tf[src][22] != 0) && f.hp < f.maxHP && cf[i][6] > 0) drain = true;
            }
        }
        int armor = bestMain < 0 ? 0 : f.foe[bestMain].artifact;
        int block = f.incoming;
        // Losing a scaling effect for a +3 transient hurts especially in boss fights.
        bool saveHeal = (hand.heals != 0) && !hand.guild && !f.keep && !f.king && f.turn <= 4 &&
                      (f.maxHP - f.hp >= 10 || (hard && f.maxHP - f.hp >= 6));
        bool sourceReady = hand.sword && hand.drawScourge && f.energy >= 2;
        bool preserve = (f.se != 0) && !urgent && !lethal && f.turn <= 4 && (f.keep || saveHeal || hand.guild || sourceReady ||
                      (hard && hand.party && f.myst < 8));
        for (int i = 0; i < m; i++)
        {
            int k = ci[i][0], s = ci[i][1], d = ci[i][2];
            ref float v = ref @out[i][Score];
            if (k == End)
            {
                if (!urgent && !lethal && !drain)
                {
                    if (hand.phoenixNames == 4 && block == 0 && f.turn <= 14) v += 1.8f;
                    if (hand.saveEnergy && f.energy == 1 && block < 2 && !canSpend) v += 3.5f;
                }
                continue;
            }
            if (s < 0) continue;
            var x = tf[s];
            var a = cf[i];
            int id = ti[s][1], j = f.enemy(d);
            bool target = j >= 0, minion = target && f.foe[j].minion;
            bool sup = DraftRules.component(n, ti, s, M_SUPER_EVOLVED);
            bool fused = DraftRules.component(n, ti, s, M_FUSED);
            int cost = Math.Max(0, (int)x[0]);
            bool free = cost <= a[12];
            float saved = block - a[10];
            if (k == Play)
            {
                if (id == C_SCOURGE_OF_THE_OMNISCIENT && target)
                {
                    // Artifact nullifies Scourge. Unlike an Ethereal token, the
                    // debuff survives in discard when not played this cycle.
                    if ((f.foe[j].artifact != 0) && (x[9] == 0)) v = -26;
                    else if (minion && (f.main != 0)) v = -23;
                    else if ((f.foe[j].artifact == 0) && !minion && hard && !lethal)
                    {
                        v = canEvolve && !sup ? -9f : 25f;
                        if (urgent && a[10] >= f.hp && cost > 0 && !free) v -= 22;
                    }
                }
                if (id == C_O_LHYNKAL_THE_FOOL && f.space >= 1 && !lethal) v += 5;
                if (id == C_ELIMINATION_UNLEASHED && a[13] > 0 && !lethal)
                {
                    if (f.turn == 1 || hand.tutors > 0 || hand.drawScourge) v += 5;
                    if (f.energy - cost + (int)a[12] >= 2 || free) v += 3;
                    if (needSpend || (f.king && f.need == Energy)) v += 8;
                    if (hand.drawScourge && f.artifactFree && hard && f.turn <= 5) v += 12;
                }
                if (id == C_CURIOSITY_ABOUNDS && a[13] > 0) v += 2.1f * a[13] + (free ? 4 : 0);
                if (id == C_SLICE_OF_DOMESTICITY)
                {
                    if ((a[6] != 0) || (a[8] != 0)) v += 1.5f;
                    else if (@out[i][AmountBoosted] < 3 && hand.freeSpells > 0) v -= 3;
                    else if (block >= 8) v += 6; else v += 2;
                }
                if (id == C_LHYNKAL_WANDERING_FOOL && !minion && hard && !lethal)
                {
                    v += 3;
                    if (((f.foe[j < 0 ? 0 : j].artifact) != 0) && canWeaken) v -= 5;
                }
                if (id == C_EIR)
                {
                    int slots = Math.Max(0, (int)tf[0][11] - f.pots);
                    if ((x[10] != 0) && @out[i][AmountBoosted] < 5 && !urgent && !lethal && f.turn <= 3) v -= 6;
                    if (slots > 0 && ((x[10] == 0) || @out[i][AmountBoosted] >= 5 || lethal || f.turn >= 4)) v += 8;
                    if (slots == 0 && @out[i][AmountBoosted] < 5) v -= 3;
                    if (@out[i][AmountBoosted] >= 5 && block > 0) v += 8;
                }
                if (id == C_MR_BERTRAND_SCHOOL_MAGUS)
                {
                    // Below two energy it becomes a free skill creating a free Circle.
                    if ((cost == 0) && (a[6] == 0)) v += 6;
                    if (cost >= 2 && (a[7] == 0) && !free && a[6] <= 12 && f.hand > 1) v -= 6;
                }
                if (id == C_MYSTERIAN_RITE)
                {
                    if (cost > 0 && hand.myst > 1 && (a[14] == 0)) v -= 7;
                    else if (free || (block >= 6 && !minion)) v += 7;
                }
                if ((id == C_GREAS_INFERNO || id == C_OBSIDIAN_RAVEN) && !hand.boosted && needHits) v += 4;
                if (id == C_GREA_MYSTERIAN_DRAGONESS && sup && (x[28] != 0) && f.energy >= 2) v += 4;
                if (id == C_ECSTATIC_SCHOLAR && sup && fused && f.energy > 1) v += 9;
                if (id == C_ECSTATIC_SCHOLAR && !fused && (hand.junk != 0) && f.canFuse) v -= 10;
                if (id == C_SEPHIE_MAVEN_CONVICT && (sup || (x[3] != 0)) && f.space >= 2) v += 3;
                if (id == C_SEPHIE_DEPRAVED_CONVICT && f.volunteer >= 5 && f.space > 0) v += 6;
                if (id == C_OBSESSIVE_SCHOLAR && fused && f.space > 1) v += 4.5f;
                if (id == C_HUMANE_LOVE && f.space > 0 && f.subject < 5 && f.turn <= 4 && hard) v += 3;
                if (id == C_ENAMORED_RESEARCHER && f.space > 0 && f.energy > 0 && f.subject < 5 && hard) v += 2;
                if (id == C_OBSESSED_TEST_SUBJECT && f.subject >= 5 && cost <= 1 && !minion) v += 3;
                if ((id == C_OBSESSED_TEST_SUBJECT || id == C_VOLUNTEER_TEST_SUBJECT) && (hand.glow != 0) && !hand.cred)
                {
                    if ((x[22] != 0) || (x[23] != 0)) v += 6;
                    if (id == C_VOLUNTEER_TEST_SUBJECT && (f.held != 0) && f.volunteer < 5 && f.energy > 0) v -= 6;
                }
                if (id == C_OBSESSED_TEST_SUBJECT && (x[22] != 0) && target && f.foe[j].shield > 0 &&
                    f.foe[j].shield >= a[6] && !urgent && f.maxHP > f.hp) v -= 4;
                if (id == C_ARCANE_ITEM_SHOP && hard && (x[9] != 0) && cost >= 2 && block <= 4 && f.turn <= 4) v += 6;
                if (id == C_MYSTERIAN_MISSILE && target && (f.foe[j].artifact != 0) && armor > 0 &&
                   (hand.liveScourge || hand.drawScourge) && !minion) v += 9;
                if (id == C_CRYSTALSPAWN && target)
                {
                    if ((f.foe[j].artifact != 0) && (hand.liveScourge || hand.drawScourge) && !minion) v += 8;
                    if (needDebuffs && (f.foe[j].artifact == 0)) v += 7;
                }
                if (hard && needDebuffs && !minion && (id == C_BELL_WITCH || id == C_POPPY_MYSTERIAN_SECRETARY ||
                   id == C_MYSTERIAN_KNOWLEDGE || id == C_ADVENT_OF_THE_ELD_CRYSTALS || (x[23] != 0))) v += 2.5f;
                if (needSpend && cost >= @out[i][EnergyNeed] && !lethal && !urgent && !minion && (x[12] == 0) &&
                   id != C_SCOURGE_OF_THE_OMNISCIENT && (@out[i][EnergyNeed] >= 2 || f.energy <= 2)) v += 1.7f;
                if (f.boss && !urgent && !lethal && (a[7] == 0) && cost > 0 && a[8] > 0 && a[6] == 0 &&
                   saved <= 0 && (a[13] == 0) && !free && (f.shop == 0) && id != C_SLICE_OF_DOMESTICITY) v -= 4.5f;
                if (hand.saveEnergy && f.energy == 1 && cost == 1 && !free && (a[7] == 0) && (a[14] == 0) &&
                   !canSpend && block <= 2 && !DraftRules.apprentice(id) && a[6] < 12) v -= 5;
                // Nine Dragons marks a real playable opening. One such play avoids
                // its scheduled special hit, at the cost of giving it three Vigor.
                if (hand.dragon && DraftRules.component(n, ti, s, A_DOWNFALL_DRAGON_OPENING) && !lethal) v += 13;
                if (hand.portal)
                {
                    if (id == C_DOWNFALL_WHITE_BLACK_CHAPTER)
                    {
                        v = (!hand.white && hand.heroBlock > 45 && f.energy == 1 && small <= 2) ? -.6f : -19;
                    }
                    if (target && (a[6] > 0 || id == C_MYSTERIAN_MISSILE) && f.turn >= 5 &&
                       (hand.heroBlock >= 15 || f.dex >= 5 || (block == 0)))
                    {
                        if (minion && ((a[7] == 0) || saved <= 1)) v -= 10;
                        else if (j == bestMain) v += 9;
                    }
                }
                if (hand.phoenix && !lethal && (a[14] == 0) && !urgent && hand.phoenixNames == 4 && (x[27] == 0) &&
                   (x[22] == 0) && id != C_GUILD_ASSEMBLY && id != C_SCOURGE_OF_THE_OMNISCIENT)
                {
                    // Five distinct names remove Strength and downgrade the rest
                    // of the hand. Repeated names do not advance the counter.
                    if (block == 0 && !hand.fourth && f.strength <= 3 && a[6] <= 15 && f.energy <= 1 &&
                       !DraftRules.apprentice(id) && id != C_ARCANE_ITEM_SHOP && !needSpend) v -= 15;
                    else if (a[6] < 20 && saved < 4) v -= 3;
                }
            }
            else if (k == Evolve || k == Super)
            {
                bool se = k == Super;
                int price = d >= 0 ? Math.Min(cost, Math.Max(0, (int)tf[d][0])) : cost;
                bool ready = price <= f.energy && !lethal;
                if (id == C_SCOURGE_OF_THE_OMNISCIENT && !f.artifactFree) v = -24;
                if (se && preserve && id != C_SCOURGE_OF_THE_OMNISCIENT && id != C_GUILD_ASSEMBLY &&
                   !(id == C_MYSTERIAN_PARTY && !hand.guild && !f.keep && !saveHeal) &&
                   !(id == C_ECSTATIC_SCHOLAR && saveHeal && f.energy >= 2) &&
                   !(id == C_GREA_MYSTERIAN_DRAGONESS && needHits && f.energy >= 2 && !f.keep && !hand.guild))
                    v -= 14;
                if (ready)
                {
                    if (id == C_ECSTATIC_SCHOLAR && se && f.energy >= 2 && ((hand.junk != 0) || fused) && saveHeal) v = 29;
                    if (id == C_POPPY_MYSTERIAN_SECRETARY && !se && (x[3] == 0)) v += 8;
                    if (id == C_ARCANE_ITEM_SHOP && !se && (x[3] == 0) && hard && f.turn <= 3) v += 6;
                    if (id == C_GREA_MYSTERIAN_DRAGONESS && !se && (x[3] == 0)) v += 9;
                    if (id == C_GREA_MYSTERIAN_DRAGONESS && se && needHits && f.energy >= 2 && f.space >= 1 &&
                       !f.keep && !hand.guild && !saveHeal && !hand.party) v = 24;
                    if (id == C_MYSTERIAN_PARTY && se && !hand.guild && !f.keep && !saveHeal && f.myst < 10)
                        v = (x[3] != 0) ? 28 : hard ? 19 : 15;
                    if (id == C_GUILD_ASSEMBLY && x[3] >= 3) v = -24;
                    if (id == C_DORO_STRIKE && !se && f.turn <= 1 && hard && !urgent && (a[7] == 0)) v -= 4.5f;
                    if (id == C_DORO_DEFENSE && !se && block < 5) v -= 6;
                    if (id == C_ENAMORED_RESEARCHER && !se && (x[3] == 0) && f.energy >= 1 &&
                       f.space > 0 && !urgent) v += 5;
                    if (id == C_ADVENT_OF_THE_ELD_CRYSTALS && !se && (x[3] == 0)) v += 6;
                    if (id == C_ELIMINATION_UNLEASHED && se && f.energy < 2 && hand.tutors > 0 && !preserve) v += 6;
                    if (id == C_SLICE_OF_DOMESTICITY && !se && (block >= 9 || @out[i][AmountBoosted] >= 3)) v += 5;
                    if (id == C_EIR && se && @out[i][AmountBoosted] >= 5 && !preserve) v += 11;
                }
            }
            else if (k == Fuse)
            {
                // Fusion removes its materials for the whole combat. An Ecstatic
                // Scholar can thin junk once every turn it returns, even when fused.
                if (id == C_ECSTATIC_SCHOLAR && !lethal)
                {
                    if (sup && !fused && f.energy >= 2) v = 29;
                    else if (hand.junk > 0 && (!urgent || (block == 0) || hand.junk > 1) && (f.hand > 2 || hard)) v = 11;
                    else v = -16;
                }
                if (id == C_OBSESSIVE_SCHOLAR && !fused && (hand.spare != 0) && f.held >= f.energy && f.energy >= 1 &&
                   f.space > 0 && f.hand > 2) v = 15;
                if (id == C_SEPHIE_MAVEN_CONVICT && !lethal)
                {
                    if ((hand.junk == 0) || f.energy <= 0) v = -19;
                    else if (f.energy <= 2 && (hand.junk >= 2 || f.subject >= 4 || (f.held == 0))) v = 12;
                    else if (f.energy >= 4 && hand.junk >= 2) v = 13;
                    else if (f.energy <= 3 && (sup || (x[3] != 0))) v = -10;
                }
                if (id == C_SEPHIE_DEPRAVED_CONVICT)
                {
                    v = (hand.junk >= 2 && !urgent && !lethal && (f.turn < 8 || f.volunteer >= 3)) ? 6 : -14;
                }
            }
            else if (k == Potion)
            {
                if ((id == P_WEAK_POTION || id == P_VULNERABLE_POTION || id == P_SHACKLING_POTION) &&
                   hard && hand.liveScourge && target && (f.foe[j].artifact != 0) && !minion) v = 19;
                if (id == P_ENERGY_POTION && !lethal && needSpend && @out[i][EnergyNeed] <= 3 && f.energy <= 1 && f.hand >= 3) v = 17;
            }
            if (!float.IsFinite(v)) return 10;
        }
        return 0;
    }
}
