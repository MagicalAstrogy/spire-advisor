// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // turn.cc
    // Second pass over the v3 action descriptors. Only the public frame is visible.
    // An action competes with every other action, including ending the turn.

    internal static bool maker(int id)
    {
        return id == C_ENAMORED_RESEARCHER || id == C_HUMANE_LOVE || id == C_ECSTATIC_SCHOLAR ||
               id == C_SEPHIE_MAVEN_CONVICT || id == C_OBSIDIAN_RAVEN;
    }

    internal static int features(int n, int m, int[] h, int[][] ti, float[][] tf,
                            int[][] ci, float[][] cf, float[][] meta, float[][] @out)
    {
        int err = core_features(n, m, h, ti, tf, ci, cf, meta, @out);
        if ((err != 0) || h[1] != 1) return err;
        float energy = tf[0][6], turn = tf[0][9], hp = h[8], missing = h[9] - hp, space = h[27];
        int enemies = 0, board = 0, subjects = 0, volunteers = 0, hand = 0, holding = 0;
        int love = 0, plays = 0, auras = 0, shop = 0, earned = 0, attackDraw = 0, defenseCards = 0;
        bool grea = false, drawScholar = false, sacred = false, combo = false, questFight = false, sephie = false;
        float incoming = 0, biggest = 0, total = 0;
        bool healable = false;
        bool modifier(int j, int mid)
        {
            for (int k = j + 1; k < n && ti[k][3] == j; ++k)
                if (ti[k][1] == mid) return true;
            return false;
        }
        ;
        for (int j = 0; j < n; ++j)
        {
            int id = ti[j][1], zone = ti[j][2], k = ti[j][0];
            if (k == Creature && zone == Enemy && tf[j][3] > 0)
            {
                ++enemies;
                biggest = Math.Max(biggest, tf[j][1]);
                total += tf[j][0] + tf[j][2];
            }
            if (k == Relic && id == R_BEELZEBUB_TRIBUTE_CASKET) questFight = tf[j][12] > 0;
            if (k == 15 && zone == Ally && tf[j][0] == 5)
            {
                subjects = (int)tf[j][9]; volunteers = (int)tf[j][10];
            }
            if (k == Power && zone == Ally)
            {
                if (id == X_ARCANE_ITEM_SHOP_POWER) shop = (int)tf[j][0];
                if (id == X_SEPHIE_MAVEN_CONVICT_POWER) sephie = true;
            }
            if (k != Card) continue;
            if (zone == 4 || zone == 5 || zone >= 16)
            {
                if (id == C_ECSTATIC_SCHOLAR) drawScholar = true;
                if ((meta[id][Attack] != 0) || (meta[id][Curse] != 0)) ++attackDraw;
                if (maker(id)) ++board;
                if (id == C_GUILD_ASSEMBLY || id == C_SEPHIE_MAVEN_CONVICT) sacred = true;
            }
            if (zone != Hand) continue;
            ++hand;
            if (maker(id)) ++board;
            if (id == C_OBSESSED_TEST_SUBJECT) ++holding;
            if (id == C_HUMANE_LOVE) ++love;
            if (id == C_GREA_MYSTERIAN_DRAGONESS) grea = true;
            if (id == C_ECSTATIC_SCHOLAR) combo = true;
            if (id == C_OBSESSED_TEST_SUBJECT && (tf[j][22] != 0) && energy >= tf[j][0]) healable = true;

            if ((tf[j][4] != 0) && tf[j][17] > 0) ++defenseCards;
            if (id == C_ARCANE_ITEM_SHOP && (tf[j][4] != 0)) ++auras;
        }
        bool hard = questFight || biggest >= 130 || total >= 170;
        bool drainGoal = (combo || drawScholar) && missing >= 6 && h[6] > 0;
        bool readyToFuse = false, freeMaker = false, vulnerableSource = false, fire = false, lethal = false;
        float cardProtection = 0, potential = 0, freeProtection = 0, totalCost = 0;
        int lastSrc = -1;
        for (int i = 0; i < m; ++i)
        {
            int kind = ci[i][0], src = ci[i][1];
            if (kind == End) incoming = cf[i][10];
            if (src < 0) continue;
            int id = ti[src][1];
            if (kind == Fuse && id == C_ECSTATIC_SCHOLAR) readyToFuse = true;
            if (kind != Play) continue;
            if ((cf[i][14] != 0)) lethal = true;
            if (id == C_MYSTERIAN_MISSILE || id == C_MYSTERIAN_RITE) vulnerableSource = true;
            if (id == C_GREAS_EMBER) fire = true;
            if (id == C_ENAMORED_RESEARCHER) freeMaker = true;
            earned = Math.Max(earned, (int)cf[i][12]);
            if (lastSrc == src) continue;
            // A targeted card appears once per target. Count each hand slot once.
            bool seen = false;
            for (int p = 0; p < i; ++p) if (ci[p][0] == Play && ci[p][1] == src) { seen = true; break; }
            if (seen) continue;
            lastSrc = src;
            ++plays;
            float c = Math.Max(0f, tf[src][0]);
            totalCost += c;
            float minimum = cf[i][6];
            for (int p = i + 1; p < m; ++p) if (ci[p][0] == Play && ci[p][1] == src)
                    minimum = Math.Min(minimum, cf[p][6]);
            potential += minimum;
            float block = cf[i][8];
            if (id == C_BELL_WITCH || id == C_HUMANE_LOVE || id == C_OBSESSIVE_SCHOLAR) block += 5;
            if (id == C_HUMANE_LOVE) potential += 6;
            cardProtection += block;
            if (c == 0) freeProtection += block;
        }
        bool safe = incoming == 0;
        bool under = incoming > cardProtection && incoming >= 5;
        bool canPlayAll = totalCost <= energy + earned && totalCost > 0;
        bool early = turn <= 2;
        bool needFuel = (combo && energy >= 2) || ((love != 0) && holding > 0);
        for (int i = 0; i < m; ++i)
        {
            int k = ci[i][0], src = ci[i][1], dst = ci[i][2];
            if (src < 0) continue;
            int id = ti[src][1];
            var row = tf[src];
            var a = cf[i];
            ref float s = ref @out[i][Score];
            bool upgraded = (row[3] != 0), super = modifier(src, M_SUPER_EVOLVED), fused = modifier(src, M_FUSED);
            bool selfDestruct = row[23] > 0, drain = row[22] > 0;
            float cost = row[0], block = a[8], dealt = a[6], after = energy - cost + a[12];
            bool needDebuffs = @out[i][DebuffNeed] > 0, needEnergy = @out[i][EnergyNeed] > 0, needHits = @out[i][HitNeed] > 0;
            bool enemy = dst >= 0 && ti[dst][2] == Enemy && ti[dst][0] == Creature;
            float targetHP = enemy ? tf[dst][0] : 0, shield = enemy ? tf[dst][2] : 0;
            bool canEvo = dst >= 0 && tf[dst][0] <= energy;
            if (k == Super || k == Evolve)
            {
                bool se = k == Super;
                if (se && (drainGoal || sacred) && id != C_ECSTATIC_SCHOLAR && id != C_GUILD_ASSEMBLY &&
                    id != C_SEPHIE_MAVEN_CONVICT && id != C_HUMANE_LOVE) s -= 5;
                if (id == C_ECSTATIC_SCHOLAR && se && (fused || readyToFuse) && missing >= 4 && energy >= 2)
                    s = 16 + (hard ? 2 : 0);
                if (id == C_GUILD_ASSEMBLY && se && canEvo) s = 17;
                if (id == C_SEPHIE_MAVEN_CONVICT && canEvo && (se ? !sephie : !upgraded)) s = se ? 17 : 13;
                if (id == C_OBSESSIVE_SCHOLAR && canEvo && se) s += 3 + (under ? 3 : 0);
                if (id == C_SAGELIGHT_TEACHINGS && se && canEvo) s += 4;
                if (id == C_GREA_MYSTERIAN_DRAGONESS && canEvo && (se || !upgraded)) s += 6;
                if (id == C_MYSTERIAN_PARTY && se) s += 4;
                if (id == C_HUMANE_LOVE && canEvo && (se || !upgraded)) s += 6 + 1.1f * holding;
                if (id == C_ENAMORED_RESEARCHER && energy >= 1 && se) s += 6;
                if (id == C_LHYNKAL_WANDERING_FOOL && se && !drainGoal) s += 3;
                if (id == C_POPPY_MYSTERIAN_SECRETARY && canEvo && (se || !upgraded)) s += 3.8f;
                if (id == C_ARCANE_ITEM_SHOP && !se && !upgraded && hard && cost >= 3) s += 4;
                if (id == C_DORO_DEFENSE && incoming >= 5 && !se && !upgraded && !needFuel && !grea) s += 2.6f;
                if (id == C_DORO_STRIKE && (needFuel || grea || (board != 0) || hard)) s -= 2;
                if (se && (id == C_DORO_STRIKE || id == C_DORO_DEFENSE) && ((board != 0) || hard || drainGoal)) s -= 6;
                if (se && id == C_FORESIGHT && !drainGoal && !sacred && !combo && !grea && (board == 0)) s += 4;
                if (!canEvo && energy <= 0 && (row[10] == 0)) s -= 4;
            }
            else if (k == Fuse)
            {
                if (id == C_ECSTATIC_SCHOLAR)
                {
                    if (fused) s -= 4;
                    else if (super && energy >= 2) s = 17.5f;
                    else if (hand > 2 && (hard || space <= 2)) s = 4.2f;
                }
                if (id == C_SEPHIE_MAVEN_CONVICT && energy >= 3 && (!sephie || !super)) s -= 5;
                if (id == C_OBSESSIVE_SCHOLAR && hand > 3 && energy >= 1 && !fused) s += 2.5f;
            }
            else if (k == Play)
            {
                if ((a[14] != 0) && !healable) s += 6;
                if ((shop != 0)) s += 1.7f + 2f * ((attackDraw == 0) ? 1 : 0);
                if (!safe && block > 0 && !canPlayAll && incoming > freeProtection)
                    s += clip(Math.Min(block, incoming) / 4, 0, 2);
                if (id == C_ECSTATIC_SCHOLAR)
                {
                    if (super && !fused && readyToFuse && energy >= 2) s -= 7;
                    else if (super && fused && energy >= 2) s += 8;
                    else if (energy < 2 && (shop == 0)) s -= 3;
                    if (space <= 2) s -= 4;
                }
                if (id == C_ENAMORED_RESEARCHER)
                {
                    if (space > 0 && energy >= 1) s += 2.2f;
                    if ((love != 0) && upgraded && energy >= 2 && space >= 3) s += 5;
                    if (energy <= 0 && (shop == 0)) s -= 2;
                }
                if (id == C_SEPHIE_MAVEN_CONVICT && upgraded && space >= 2) s += 7 + 2 * (hard ? 1 : 0);
                if (id == C_HUMANE_LOVE)
                {
                    if (space > 0) s += (super ? 7 : upgraded ? 4.5f : 3f) + holding;
                    if (space <= 0) s -= 2;
                }
                if (id == C_OBSESSED_TEST_SUBJECT)
                {
                    if (drain && missing > 0)
                    {
                        float heal = clip(Math.Min(Math.Min(targetHP, dealt - shield), missing), 0, 22);
                        s += clip(heal * 1.2f, 0, 12);
                        if (heal <= 0 && enemies > 1) s -= 5;
                    }
                    else if (healable && (energy == 1 || (a[14] != 0))) s -= 6;
                    if (selfDestruct && dealt > shield && (a[7] == 0)) s += 2.3f;
                    if (needDebuffs && selfDestruct) s += 1.5f;
                    if ((love != 0) && energy >= 1 + cost && space >= 1 && (a[14] == 0)) s -= 4;
                    if (subjects >= 4 || sephie) s += 1.2f;
                    if (cost == 0 && (defenseCards != 0) && !safe) s += 2.4f;
                    if (cost > 0 && (row[10] != 0) && safe && after == 0 && (a[7] == 0)) s -= 1.6f;
                }
                if (id == C_VOLUNTEER_TEST_SUBJECT && (cost == 0 || volunteers >= 3)) s += 1.6f;
                if (id == C_OBSESSIVE_SCHOLAR || id == C_DEVOTED_RESEARCHER) s += 1.8f + 1.7f * (under ? 1 : 0);
                if (id == C_OBSIDIAN_RAVEN && energy >= 1) s += 1f;
                if (id == C_MYSTERIAN_KNOWLEDGE || id == C_BELL_WITCH || id == C_POPPY_MYSTERIAN_SECRETARY)
                    s += 2f + 1.4f * (needDebuffs ? 1 : 0);
                if (id == C_SAGELIGHT_TEACHINGS && super) s += 4f;
                if (id == C_GREA_MYSTERIAN_DRAGONESS && upgraded) s += 2.7f;
                if (id == C_GUILD_ASSEMBLY && !super) s -= 1;
                if (id == C_ARCANE_ITEM_SHOP)
                {
                    if (cost == 0) s += 8;
                    else if (cost >= 3 && upgraded && incoming >= 6 && turn < 5) s -= 5f;
                    else if (!hard && incoming >= 9) s -= 3;
                    else if (hard && early && (safe || (row[9] != 0))) s += 3;
                }
                if (id == C_MAGIC_MISSILE && after > 0 && space >= 1) s += 1.6f;
                if (id == C_MYSTERIAN_MISSILE || id == C_GREAS_EMBER)
                {
                    s += 1.8f;
                    if ((a[7] == 0) && enemies > 1) s -= Math.Min(2f, shield / 4);
                }
                if ((id == C_GREAS_INFERNO || id == C_OBSIDIAN_RAVEN) && (vulnerableSource || fire)) s -= 4;
                if (id == C_GREAS_INFERNO && needHits) s += 1.8f;
                if (id == C_FORESIGHT && space == 0) s -= 1.4f;
                if (id == C_CRYSTALSPAWN && enemy && !needDebuffs) s -= 4;
                if (id == C_DORO_DEFENSE || id == C_DORO_STRIKE)
                {
                    if (!canPlayAll && (needFuel || freeMaker || (auras != 0)) && (a[7] == 0)) s -= 2;
                    if (id == C_DORO_STRIKE && (grea || incoming >= 6) && (a[7] == 0)) s -= 1.3f;
                }
                if (cost > 0 && (a[14] == 0) && !needEnergy && incoming > 0 && freeProtection >= incoming && block > 0) s -= 1.5f;
            }
            else if (k == Potion)
            {
                // Reserve scarce potions until their effect actually helps.
                bool dangerous = incoming >= hp || incoming >= 0.43f * hp;
                if (id == P_BLOCK_POTION || id == P_SPEED_POTION || id == P_SHACKLING_POTION ||
                    id == P_WEAK_POTION || id == P_GHOST_IN_A_JAR || id == P_FORTIFIER)
                {
                    bool needsResponse = incoming >= 5 && (under || (plays == 0) || dangerous);
                    if (!needsResponse) s -= 10;
                    else if (id == P_SPEED_POTION && ((energy == 0) || (defenseCards == 0))) s -= 7;
                    else if (under && (hard || dangerous)) s += 2.6f;
                }
                if (id == P_ENERGY_POTION)
                {
                    if ((plays == 0) && energy > 0) s -= 8;
                    if (needEnergy && energy < 3 && space >= 1 && turn <= 4) s += 3.8f;
                }
                if (id == P_FLEX_POTION && (plays == 0)) s -= 9;
                if (id == P_BLOOD_POTION && missing < 10 && !dangerous) s -= 9;
                if (id == P_REGEN_POTION && missing >= 12 && early) s += 9;
                if (id == P_FIRE_POTION || id == P_EXPLOSIVE_AMPOULE || id == P_POWDERED_DEMISE)
                {
                    if (lethal || (canPlayAll && potential >= total && enemies == 1)) s -= 10;
                    else if (!hard && incoming <= 5 && !dangerous && (a[7] == 0)) s -= 4;
                }
                if (id == P_STRENGTH_POTION || id == P_DEXTERITY_POTION || id == P_LIQUID_BRONZE ||
                   id == P_POWER_POTION || id == P_DUPLICATOR || id == P_BLESSING_OF_THE_FORGE)
                    s += hard && early ? 3.2f : !hard ? -3.5f : 0;
            }
        }
        return 0;
    }
}
