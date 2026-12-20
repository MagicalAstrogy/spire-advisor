// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // synergy.cc
    // Public v5 policy. Retain the previous interactions for checkpoint continuity.
    // Look at all targets of a card before assigning a cost to a hand slot.

    internal const int None = 0, Hits = 1, Loss = 2, Energy = 3, DebuffsOrBlock = 4, Debuffs = 5, Attacks = 6, Skills = 7, Exhausts = 8, EvolutionOrCards = 9;
    internal static bool scourgeSource(int id) { return id == C_O_LHYNKAL_THE_FOOL || id == C_SCOURGE_OF_THE_OMNISCIENT; }
    internal static bool debuff(int id)
    {
        return id == C_MYSTERIAN_MISSILE || id == C_GREAS_EMBER || id == C_LHYNKAL_WANDERING_FOOL ||
               id == C_SCOURGE_OF_THE_OMNISCIENT || id == C_SNOWMAN_ARMY;
    }

    internal static int synergy(int n, int m, int[] h, int[][] ti, float[][] tf,
                           int[][] ci, float[][] cf, float[][] meta, float[][] @out)
    {
        int err = features(n, m, h, ti, tf, ci, cf, meta, @out);
        if ((err != 0) || h[1] != 1) return err;
        float hp = h[8], energy = tf[0][6], space = h[27], turn = tf[0][9];
        bool shop = false, seer = false, professor = false, reflect = false, crystalAOE = false;
        bool guild = false, useScourge = false, drawScourge = false, freeLove = false, wanders = false;
        bool boss = false, watch = false, axe = false;
        int volunteers = 0, subjects = 0, played = 0, targets = 0, generators = 0, seekers = 0;
        int need = None, remaining = 0, guard = 0, cardCount = 0, supers = 0;
        float biggest = 0, sumHp = 0, currentBlock = 0;
        bool mod(int j, int mid)
        {
            for (int p = j + 1; p < n && ti[p][3] == j; ++p) if (ti[p][1] == mid) return true;
            return false;
        }
        ;
        for (int j = 0; j < n; ++j)
        {
            int id = ti[j][1], zone = ti[j][2], k = ti[j][0];
            var f = tf[j];
            if (k == Creature && zone == Enemy && (f[3] != 0) && (f[4] != 0))
            {
                biggest = Math.Max(biggest, f[1]);
                sumHp += f[0] + f[2];
                ++targets;
            }
            if (k == Creature && zone == Ally && (f[5] != 0)) currentBlock = f[2];
            if (k == 15 && zone == Ally && f[0] == 5)
            {
                subjects = (int)f[9]; volunteers = (int)f[10]; played = (int)f[14];
                professor = f[15] > 0; crystalAOE = f[16] > 0;
            }
            if (k == Relic && zone == Ally && id == R_BEELZEBUB_TRIBUTE_CASKET) watch = f[12] > 0;
            if (k == Relic && zone == Ally && id == L_THROWING_AXE) axe = true;
            if (k == Power && zone == Ally)
            {
                if (id == X_ARCANE_ITEM_SHOP_POWER) shop = true;
                if (id == X_ARULUMAYA_MYSTIC_SEER_POWER) seer = true;
            }
            if (k == Power && zone == Enemy)
            {
                if (id == X_BEELZEBUB_FIELD_POWER) reflect = true;
                if (id == X_BEELZEBUB_OMEN_POWER)
                {
                    boss = true; need = (int)f[12]; remaining = ((int)(f[13] - f[14]));
                    guard = ((int)(f[16] - f[15])); cardCount = ((int)(f[18] - f[17])); supers = (int)f[19];
                }
            }
            if (k != Card) continue;
            if (zone == 4 || zone == 5 || zone >= 16)
            {
                if (scourgeSource(id)) drawScourge = true;
                if (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR) ++generators;
            }
            if (zone != Hand) continue;
            if (id == C_GUILD_ASSEMBLY) guild = true;
            if (scourgeSource(id)) useScourge = true;
            if (id == C_HUMANE_LOVE && (f[4] != 0)) freeLove = true;
            if (id == C_LHYNKAL_WANDERING_FOOL) wanders = true;
            if (id == C_ENAMORED_RESEARCHER) ++seekers;
            if (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR) ++generators;
        }
        bool hard = boss || watch || biggest >= 125 || sumHp >= 160;
        float incoming = 0, freeBlock = 0, protect = 0, maxSaved = 0, freeGain = 0, playCost = 0;
        bool lethal = false, drain = false, scourgeSuper = false, canEvolveShop = false;
        bool missile = false, haveFodder = false, canDraw = false;
        for (int i = 0; i < m; ++i)
        {
            int k = ci[i][0], s = ci[i][1];
            if (k == End) incoming = cf[i][10];
            if (s < 0) continue;
            int id = ti[s][1];
            if (k == Super && id == C_SCOURGE_OF_THE_OMNISCIENT) scourgeSuper = true;
            if (k == Evolve && id == C_ARCANE_ITEM_SHOP) canEvolveShop = true;
            if (k != Play) continue;
            if ((cf[i][14] != 0)) lethal = true;
            if ((tf[s][22] != 0) && h[9] > hp && cf[i][6] > 0) drain = true;
            if (id == C_GREAS_EMBER || id == C_MYSTERIAN_MISSILE) missile = true;
            if (id == C_DORO_STRIKE || id == C_DORO_DEFENSE) haveFodder = true;
            float cost = Math.Max(0f, tf[s][0]);
            if (cf[i][13] > 0 && cost <= cf[i][12]) canDraw = true;
            bool seen = false;
            for (int p = 0; p < i; ++p) if (ci[p][0] == Play && ci[p][1] == s) { seen = true; break; }
            if (seen) continue;
            float shield = cf[i][8];
            if (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR)
                shield += 6 * Math.Min(cf[i][13], id == C_DEVOTED_RESEARCHER ? 3f : 2f);
            if (id == C_HUMANE_LOVE || id == C_BELL_WITCH) shield += 5;
            if (id == C_ENAMORED_RESEARCHER && energy > 0) shield += 6;
            protect += shield;
            if (cost == 0)
            {
                if (id != C_ENAMORED_RESEARCHER) freeBlock += shield;
                freeGain = Math.Max(freeGain, cf[i][12]);
            }
            playCost += cost;
        }
        for (int i = 0; i < m; ++i) if (ci[i][0] == Play) maxSaved = Math.Max(maxSaved, incoming - cf[i][10]);
        bool atRisk = incoming >= hp || (incoming > protect && incoming >= .38f * hp);
        bool vulnerable = incoming > freeBlock + 2 && playCost > energy + freeGain;
        bool saveSuper = (drawScourge || useScourge) && hard && turn <= 5;
        bool conserve = lethal && !drain;
        for (int i = 0; i < m; ++i)
        {
            int k = ci[i][0], src = ci[i][1], dst = ci[i][2];
            var a = cf[i];
            ref float s = ref @out[i][Score];
            if (k == End)
            {
                if (incoming > 0 && maxSaved > 0) s -= 7;
                if (conserve) s -= 10;
            }
            if (src < 0) continue;
            var f = tf[src];
            int id = ti[src][1];
            bool target = dst >= 0 && ti[dst][0] == Creature && ti[dst][2] == Enemy;
            float cost = Math.Max(f[0], 0f);
            bool super = mod(src, M_SUPER_EVOLVED), upgraded = f[3] > 0;
            bool canEvo = dst >= 0 && tf[dst][0] <= energy;
            bool needDebuff = @out[i][DebuffNeed] > 0;
            if (k == Super || k == Evolve)
            {
                bool se = k == Super;
                // Budget the one-use super evolution for permanent scaling or a
                // high-impact turn. Scourge is generated at @base tier in either mode.
                if (se && saveSuper && id != C_SCOURGE_OF_THE_OMNISCIENT &&
                   id != C_GUILD_ASSEMBLY && id != C_SEPHIE_MAVEN_CONVICT) s -= useScourge ? 13 : 8;
                if (id == C_GUILD_ASSEMBLY && canEvo && f[3] < 3) s = se ? 23 : 10;
                if (id == C_O_LHYNKAL_THE_FOOL) s = -5;
                if (id == C_SCOURGE_OF_THE_OMNISCIENT)
                {
                    if (se) s = hard ? 26 : biggest >= 65 ? 15 : 7;
                    if (!se) s = scourgeSuper ? -4 : 13;
                }
                if (id == C_ARCANE_ITEM_SHOP && !se && !upgraded && hard && turn < 5 && incoming > 5) s = 10;
                if (id == C_ARULUMAYA_MYSTIC_SEER && se && !seer && !saveSuper && canEvo) s = hard ? 13 : 7;
                if (id == C_LHYNKAL_WANDERING_FOOL && !se && !upgraded) s += 4.3f;
                if (id == C_LHYNKAL_WANDERING_FOOL && se && space >= 3 && !saveSuper) s += 4.6f;
                if (id == C_OBSESSIVE_SCHOLAR && se && canEvo && !saveSuper) s += 3.4f;
                if (id == C_DEVOTED_RESEARCHER)
                {
                    if (!se) s = -6;
                    else if (canEvo && !saveSuper && space >= 1) s = 10.5f + 1.2f * ((generators >= 2) ? 1 : 0) + 2 * (atRisk ? 1 : 0);
                }
                if (id == C_ENAMORED_RESEARCHER && !se && !upgraded && needDebuff) s += 4.8f;
                if (id == C_ENAMORED_RESEARCHER && se && freeLove && !saveSuper) s -= 5;
                if (id == C_HUMANE_LOVE && se && canEvo && !saveSuper && (seekers != 0)) s += 4;
                if (id == C_SPELLBOUND_PROFESSOR && se && !saveSuper && canEvo) s = 12;
                if (id == C_ADVENT_OF_THE_ELD_CRYSTALS && canEvo && space >= 1) s += se ? 1.5f : 3.3f;
                if (id == C_GREA_MYSTERIAN_DRAGONESS && !se && !upgraded && canEvo && energy >= 1) s += 1.1f;
                if (id == C_DORO_DEFENSE && incoming >= 6 && incoming > freeBlock && !se && !upgraded && canEvo)
                    s += 2.5f + 1.8f * ((incoming >= hp) ? 1 : 0);
                if (id == C_DORO_STRIKE && incoming >= 5 && vulnerable) s -= 2;
                if (need == EvolutionOrCards && se && supers == 0 && cardCount <= 2) s += 4;
                if (conserve) s -= 5;
            }
            else if (k == Fuse)
            {
                if (id == C_OBSESSIVE_SCHOLAR && !mod(src, M_FUSED)) s -= 3.6f;
                if (id == C_SEPHIE_MAVEN_CONVICT && energy < 3 && energy > 0 && haveFodder) s += 6.5f;
            }
            else if (k == Play)
            {
                float saved = incoming - a[10];
                bool efficient = cost <= a[12];
                bool draws = a[13] > 0;
                bool seal = needDebuff && (debuff(id) || (f[23] != 0));
                bool scalable = id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR ||
                    id == C_HUMANE_LOVE || id == C_SEPHIE_MAVEN_CONVICT || id == C_GREA_MYSTERIAN_DRAGONESS;
                if ((a[14] != 0) && (!drain || (f[22] != 0))) s += 11;
                if (seal && (a[7] == 0)) s += 2.3f;
                if (@out[i][HitNeed] > 0 && a[5] > 1 && a[6] > 0) s += Math.Min(3f, a[5] * .65f);
                if (@out[i][EnergyNeed] > 0 && cost >= @out[i][EnergyNeed] && !efficient) s += 1.8f;
                if (cost == 0 && draws && space > 0 && (f[10] == 0)) s += 1.7f;
                if (a[12] > 0 && cost <= 1 && energy >= 1) s += 1.7f;
                if (seer && played < 4 && (efficient || draws)) s += 1.1f;
                if (freeBlock >= incoming && incoming > 0 && cost > 0 && (a[7] == 0) && !scalable && !efficient) s -= 1.2f;
                if (vulnerable && saved > 0 && incoming > freeBlock && (a[14] == 0))
                    s += Math.Min(4f, saved * (boss ? .48f : .25f));
                if (atRisk && saved > 0) s += 3 + Math.Min(3f, saved / 4);
                if (cost >= energy && cost > 0 && saved <= 0 && incoming > freeBlock + 4 && maxSaved > 0 &&
                   !scalable && (a[7] == 0) && !efficient) s -= 4.3f;
                if ((a[7] == 0) && cost > 0 && !efficient && !draws && canDraw && energy <= 2 && !scalable) s -= 1.7f;
                if (id == C_DORO_DEFENSE && incoming >= 5 && incoming > freeBlock && (a[14] == 0)) s += 1.75f;
                if (id == C_DORO_STRIKE && (a[7] == 0) && vulnerable) s -= 3;
                if (id == C_DORO_STRIKE && missile && (a[7] == 0)) s -= 3;
                if (id == C_GUILD_ASSEMBLY && (super || f[3] >= 3)) s += 12;
                if (id == C_MYSTERIAN_PARTY && super) s += 5;
                if (id == C_ARULUMAYA_MYSTIC_SEER)
                {
                    if (seer) s -= 18;
                    else if (hard && !atRisk) s += 4;
                }
                if (id == C_ARCANE_ITEM_SHOP)
                {
                    if (cost >= 3 && incoming >= 5 && !shop && (upgraded || canEvolveShop || maxSaved > 0))
                        s -= 8 + 2 * ((turn >= 4) ? 1 : 0);
                    if (cost > 0 && turn >= 4 && upgraded && !shop) s -= 6;
                    if (cost == 0) s += 6;
                }
                if (id == C_O_LHYNKAL_THE_FOOL) s += hard ? 9 : 3;
                if (id == C_SCOURGE_OF_THE_OMNISCIENT)
                {
                    if (scourgeSuper && hard) s -= 11;
                    else if (target)
                    {
                        s += clip(tf[dst][1] / 44, 0, 7) + 2 * (super ? 1 : 0);
                        if (targets > 1 && tf[dst][1] < biggest * .65f) s -= 7;
                    }
                }
                if (id == C_LHYNKAL_WANDERING_FOOL)
                {
                    if (super && space >= 3) s += 3;
                    if (target && targets > 1 && tf[dst][1] >= biggest * .9f) s += 1.7f;
                }
                if (id == C_ECSTATIC_SCHOLAR && !super && (f[10] == 0) && energy <= 2) s -= 2;
                if (id == C_ENAMORED_RESEARCHER)
                {
                    if (space > 1 && freeLove && energy >= 1) s += 7;
                    if (space == 0 && !shop) s -= 3;
                }
                if (id == C_HUMANE_LOVE && space > 0 && (seekers != 0) && (a[14] == 0)) s -= 4;
                if (id == C_OBSESSED_TEST_SUBJECT)
                {
                    if (cost > 0 && missile && (a[7] == 0)) s -= 3;
                    if (subjects >= 5) s += 1.6f;
                    if ((f[22] != 0) && (a[7] == 0) && a[6] > 0) s += 4.2f;
                    if ((f[22] == 0) && drain && (a[14] == 0) && energy <= cost) s -= 6;
                }
                if (id == C_VOLUNTEER_TEST_SUBJECT)
                {
                    if (cost == 0) s += 3;
                    if (volunteers >= 3 && missile && (a[7] == 0)) s -= 3;
                }
                if (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR)
                {
                    float quantity = Math.Min(a[13], id == C_DEVOTED_RESEARCHER ? 3f : 2f);
                    s += 1.6f + quantity * (1.45f + .9f * ((volunteers >= 3) ? 1 : 0) + .6f * ((generators >= 2) ? 1 : 0));
                    if (incoming >= 5) s += clip(Math.Min(quantity * 6, incoming) / 3, 0, 4.7f);
                    if (space == 0 && energy >= 2) s -= 4;
                    if (id == C_DEVOTED_RESEARCHER && energy >= 2 && volunteers == 0 && incoming <= 2 &&
                       !super && !shop && !wanders) s -= 3.1f;
                }
                if (id == C_GREA_MYSTERIAN_DRAGONESS && super && space >= 1) s += 3;
                if (id == C_GREAS_INFERNO && missile && (a[14] == 0)) s -= 6;
                if (id == C_BELL_WITCH && super) s += 2.2f;
                if (id == C_SPELLBOUND_PROFESSOR && (super || upgraded)) s += 6;
                if (id == C_ADVENT_OF_THE_ELD_CRYSTALS && cost == 0 && space >= 1) s += 3.4f;
                if (id == C_CRYSTALSPAWN)
                {
                    if (!target || crystalAOE) s += (hp + 2 <= h[9] || hard || professor) ? 3f : -1.5f;
                    else if (needDebuff && (@out[i][DebuffNeed] <= 3 || h[6] == 2) && incoming < 8) s += 7;
                    else s -= 8;
                }
                if (axe && turn == 1 && played == 0)
                {
                    if (id == C_GUILD_ASSEMBLY && (super || f[3] >= 3)) s += 12;
                    else if (guild) s -= 8;
                    else if (scalable || id == C_ARCANE_ITEM_SHOP || id == C_OBSIDIAN_RAVEN) s += 4;
                }
                if (boss)
                {
                    float goal = 0;
                    if (need == Hits && a[6] > 0) goal = Math.Max(1f, a[5]);
                    if (need == Loss) goal = target ? Math.Max(0f, a[6] - tf[dst][2]) : a[6];
                    if (need == Energy) goal = cost;
                    if ((need == DebuffsOrBlock || need == Debuffs) && (debuff(id) || (f[23] != 0))) goal = 1;
                    if (need == Attacks && (meta[id][Attack] != 0)) goal = 1;
                    if (need == Skills && (meta[id][Skill] != 0)) goal = 1;
                    if (need == Exhausts && (f[11] != 0)) goal = 1;
                    if (need == EvolutionOrCards && supers > 0 && cardCount == 1) s += 3;
                    if (need == DebuffsOrBlock && guard > 0 && a[8] >= guard) s += 8;
                    if (goal > 0 && remaining > 0) s += goal >= remaining ? 8 : Math.Min(3.5f, goal * (need == Loss ? .11f : 1.1f));
                    if (reflect)
                    {
                        if (a[8] > 0) s += 5;
                        if (currentBlock < 5 && (meta[id][Attack] != 0) && (a[8] == 0)) s -= 6;
                        if (debuff(id) && currentBlock < 10) s -= 9;
                    }
                }
            }
            else if (k == Potion)
            {
                if (conserve) s -= 10;
                if (id == P_ENERGY_POTION && (need == Energy || @out[i][EnergyNeed] > 0) && energy <= 2 &&
                   playCost >= energy + 1) s += 5;
                if (id == P_STRENGTH_POTION || id == P_DEXTERITY_POTION || id == P_POWER_POTION || id == P_LIQUID_BRONZE)
                {
                    if (boss || (biggest > 200 && turn == 1)) s += 5;
                }
                if ((id == P_VULNERABLE_POTION || id == P_WEAK_POTION || id == P_SHACKLING_POTION) &&
                   (needDebuff || need == Debuffs || need == DebuffsOrBlock) && hard) s += 3.5f;
                if (id == P_GHOST_IN_A_JAR && incoming >= 19 && maxSaved < incoming - 11 && !conserve) s += 9;
            }
        }
        return 0;
    }
}
