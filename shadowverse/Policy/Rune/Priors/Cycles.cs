// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // cycles.cc
    // v9 public battle additions. Preserve host candidates (including self vs enemy
    // Crystalspawn) and v8 edict/retaliation logic outside these synergies.

    internal static partial class Cycle
    {
        internal sealed class State
        {
            internal int teacher = 0, lecture = 0, encroach = 0, habit = 0, shymm = 0;
            internal int crystals = 0, advent = 0, small = 0, professors = 0, live = 0, seeds = 0;
            internal int strike = 0, attacks = 0, trigger = 0, freeDraw = 0, future = 0;
            internal int basic = 0, subject = 0, doom = 0;
            internal bool teacherReady = false, professorSuper = false, shymmReady = false;
            internal bool gift = false, grow = false, enchant = false;
            internal bool freeCrowd = false;
            internal bool vengeance = false, eclipse = false;
            internal int main = -1;
        }
        internal static State summarize(Planning.Frame f, int n, int[][] ti, float[][] tf,
                               float[][] meta)
        {
            State h = new();
            for (int j = 0; j < f.size; j++)
            {
                var foe = f.foe[j];
                if (foe.minion && (f.main != 0)) continue;
                if (h.main < 0 || f.foe[h.main].maxHP < foe.maxHP) h.main = j;
            }
            for (int p = 0; p < n; p++)
            {
                int id = ti[p][1], zone = ti[p][2], kind = ti[p][0];
                var x = tf[p];
                if (zone == Ally)
                {
                    if (kind == Power)
                    {
                        if (id == X_SPELLBOUND_PROFESSOR_POWER) h.teacher = (int)(x[0]);
                        if (id == X_SPELLBOUND_PROFESSOR_SUPER_POWER) h.lecture = (int)(x[0]);
                        if (id == X_ENCROACH_POWER) h.encroach = (int)(x[0]);
                        if (id == X_SHYMM_LOVE_BEWITCHED_POWER) h.shymm++;
                        if (id == X_CALGE_DANTHLA_ELD_CRYSTALS_CRYSTALSPAWN_POWER) h.eclipse = true;
                    }
                    if (kind == Relic)
                    {
                        h.vengeance |= (id == L_SHURIKEN || id == L_KUNAI || id == L_NUNCHAKU);
                    }
                }
                if (kind != Card || !(zone == Hand || zone == 4 || zone == 5 || zone >= 16)) continue;
                ++h.live;
                if (id == C_ADVENT_OF_THE_ELD_CRYSTALS)
                {
                    h.advent++;
                    if (x[0] == 0) h.small++;
                }
                if (id == C_SPELLBOUND_PROFESSOR) { h.professors++; h.professorSuper |= (Planning.flag(n, ti, p, M_SUPER_EVOLVED)); }
                if (id == C_LHYNKAL_WANDERING_FOOL) h.doom++;
                if (id == C_HUMANE_LOVE || id == C_ENAMORED_RESEARCHER || id == C_SEPHIE_MAVEN_CONVICT) h.subject++;
                if (id == C_SHYMM_LOVE_BEWITCHED || id == C_BEWITCHING_ELD_CRYSTALS) h.seeds++;
                if (zone != Hand)
                {
                    if (id == C_SPELLBOUND_PROFESSOR || id == C_SHYMM_LOVE_BEWITCHED || id == C_ARULUMAYA_MYSTIC_SEER ||
                       id == C_GUILD_ASSEMBLY || id == C_ADVENT_OF_THE_ELD_CRYSTALS || id == C_HUMANE_LOVE) h.future++;
                    if ((meta[id][Attack] != 0) || (meta[id][Curse] != 0) || id == C_ADVENT_OF_THE_ELD_CRYSTALS) h.strike++;
                    continue;
                }
                if (id == C_DORO_STRIKE || id == C_DORO_DEFENSE || id == C_BLAZE_DESTROYER || (x[12] != 0))
                {
                    if ((x[9] == 0) && (id != C_BLAZE_DESTROYER || x[0] > 1)) h.basic++;
                }
                if (id == C_CRYSTALSPAWN) ++h.crystals;
                if ((x[4] == 0)) continue;
                if (id == C_SPELLBOUND_PROFESSOR) h.teacherReady = true;
                if (id == C_SHYMM_LOVE_BEWITCHED && (x[3] != 0)) h.shymmReady = true;
                if (id == C_HUMANE_LOVE && (x[3] != 0)) h.gift = true;
                if (id == C_ENAMORED_RESEARCHER) h.grow = true;
                if ((id == C_FORESIGHT || id == C_INSIGHT) && (x[13] != 0)) h.enchant = true;
                if (id == C_ADVENT_OF_THE_ELD_CRYSTALS && (x[0] == 0)) h.habit++;
                if (id == C_MYSTERIAN_MISSILE || id == C_GREAS_EMBER) h.trigger++;
                if ((id == C_FORESIGHT || id == F_FINESSE || id == C_INSIGHT || id == F_MASTER_OF_STRATEGY ||
                   id == F_FLASH_OF_STEEL || id == C_VOLUNTEER_TEST_SUBJECT) && x[0] == 0) h.freeDraw++;
                if (id == C_DEVOTED_RESEARCHER || id == C_OBSESSIVE_SCHOLAR) h.freeCrowd = true;
                if ((meta[id][Attack] != 0) || id == C_MYSTERIAN_MISSILE || id == C_GREAS_INFERNO) h.attacks++;
            }
            return h;
        }
    }

    internal static int cycle_pass(int n, int m, int[] header, int[][] ti, float[][] tf,
                              int[][] ci, float[][] cf, float[][] meta,
                              float[][] @out, float[][]? info)
    {
        int status = battle_pass(n, m, header, ti, tf, ci, cf, meta, @out, info);
        if ((status != 0) || header[1] != 1 || m < 2 || m > Planning.MaxActions) return status;
        Planning.Frame f = new();
        if (!Planning.inspect(f, n, m, header, ti, tf, ci, cf, meta)) return 0;
        var h = Cycle.summarize(f, n, ti, tf, meta);
        if (h.main < 0) return 0;
        var b = Battle.inspect(f, n, m, ti, tf, ci, cf, meta, @out);
        var leader = f.foe[h.main];
        bool hard = f.boss || f.elite;
        bool safe = f.incoming < f.hp && (f.hp >= 18 || f.incoming <= 4);
        bool first = f.turn <= 3;
        bool paired = (h.small != 0) && ((h.lecture != 0) || (h.professors != 0));
        bool reserve = paired && (h.lecture == 0) && !h.professorSuper && (f.se != 0) && (hard || safe);
        bool canChain = (h.lecture != 0) && (h.small != 0) && ((h.habit != 0) || (h.crystals != 0)) && !f.field;
        bool apply = h.encroach < 20 && f.maxHP - f.hp >= 2;
        int debuff = (int)(@out[0][DebuffNeed]), spend = (int)(@out[0][EnergyNeed]), hits = (int)(@out[0][HitNeed]);
        bool full = leader.doom >= leader.hp && f.size == 1;
        bool waiting = (h.professors != 0) && (f.se != 0) && !h.teacherReady && (h.future > 0 || (h.small != 0));
        // Spare energy is useful after extra draws even when the current hand
        // has no other attacks. Do not count hidden identities or draws.
        bool grow = canChain && f.played < 30 && !full && (apply || hard || (h.shymm != 0) || (f.shop != 0) || b.damagingDraw);
        bool reflected = f.field && ((h.teacher != 0) || h.eclipse);
        bool noAction = b.limit < 2 || ((h.lecture != 0) && f.played >= 78) || f.played >= 105;
        bool setup = hard && first && safe && !b.kill;
        bool dig = setup && ((h.future != 0) || (h.strike != 0)) && f.energy >= 2;
        bool holdHeal = hard && (f.schol != 0) && (f.se != 0) && f.subject < 4 && h.subject > 0 && f.turn <= 4 && f.hp > 26 &&
                      (f.incoming < 18 || f.hp >= f.incoming + 30);
        bool evolveLater = (f.se != 0) && !b.kill && safe && f.turn < 5 &&
                        (reserve || b.know || f.keep || holdHeal || ((h.seeds != 0) && (f.enhancers == 0) && (f.schol == 0)));
        bool clear = hard && (canChain || (f.shop != 0) || paired || (h.doom != 0)) && h.basic > 0;
        bool hero = leader.id == N_BEELZEBUB_HL;
        for (int i = 0; i < m; i++)
        {
            int k = ci[i][0], s = ci[i][1], d = ci[i][2], j = f.enemy(d);
            ref float v = ref @out[i][Score];
            if (k == End)
            {
                if (f.played >= 106 && ((h.lecture != 0) || canChain || (h.doom != 0))) v = 18;
                continue;
            }
            if (s < 0) continue;
            int id = ti[s][1];
            var x = tf[s];
            var a = cf[i];
            bool super = Planning.flag(n, ti, s, M_SUPER_EVOLVED);
            bool fused = Planning.flag(n, ti, s, M_FUSED);
            int cost = Math.Max((int)x[0], 0);
            bool free = cost <= a[12];
            bool se = k == Super;
            bool prepare = k == Evolve || se;
            bool lethal = (a[14] != 0) && (!hero || b.finish);
            if (prepare)
            {
                int price = d < 0 ? cost : Math.Min(cost, Math.Max(0, (int)tf[d][0]));
                bool ready = price <= f.energy;
                if (id == C_SPELLBOUND_PROFESSOR && !b.kill && ready && !f.field)
                {
                    if (se && (h.small != 0) && (h.lecture == 0)) v = 43;
                    else if (se && (h.lecture == 0) && !b.know && !f.keep && !holdHeal &&
                            ((h.advent != 0) || (h.seeds != 0) || (h.crystals != 0) || ((f.enhancers == 0) && safe))) v = 26;
                    else if (!se && (x[3] == 0) && ((h.advent != 0) || (f.shop != 0)) && safe) v = 15;
                }
                if (id == C_SHYMM_LOVE_BEWITCHED && (x[3] == 0) && !b.kill && ready && (h.advent != 0) && safe)
                    v = se && !evolveLater ? 22 : !se ? 17 : v;
                if (id == C_ADVENT_OF_THE_ELD_CRYSTALS && !se && (x[3] == 0) && !b.kill && ((f.incoming == 0) || hard ||
                   (f.hand >= 4 && h.attacks > 1))) v = 20;
                if (id == C_ADVENT_OF_THE_ELD_CRYSTALS && se && !evolveLater && !b.kill && !f.field &&
                   (f.space >= 3 || (h.teacher != 0)) && (hard || apply) && !f.keep && ((h.professors == 0) || (h.lecture != 0)))
                    v = (h.teacher != 0) || (f.shop != 0) || (debuff != 0) ? 26 : (safe && hard ? 19 : 11);
                if (id == C_BEWITCHING_ELD_CRYSTALS && se && !evolveLater && !b.kill && ready &&
                   !f.field && (first || (spend != 0)) && (h.lecture == 0) && safe && hard) v = 26;
                if (id == C_ECSTATIC_SCHOLAR && se && holdHeal) v = -27;
                if (id == C_GUILD_ASSEMBLY && se && reserve && paired && hard && h.live <= 15 && safe) v = -24;
                if (se && reserve && id != C_SPELLBOUND_PROFESSOR && id != C_GUILD_ASSEMBLY &&
                   id != C_SCOURGE_OF_THE_OMNISCIENT && !b.kill && safe) v = Math.Min(v, -12f);
                if (se && holdHeal && id != C_GUILD_ASSEMBLY && id != C_SCOURGE_OF_THE_OMNISCIENT &&
                   id != C_SPELLBOUND_PROFESSOR && id != C_SEPHIE_MAVEN_CONVICT && !b.kill && safe &&
                   ((hits == 0) || id != C_GREA_MYSTERIAN_DRAGONESS)) v = Math.Min(v, -8f);
                if (id == C_ECSTATIC_SCHOLAR && se && !holdHeal && !reserve && f.energy >= 2 &&
                   !b.know && !f.keep && !b.kill && !b.noHeal && f.subject >= 4 && f.maxHP - f.hp >= 12 &&
                   (f.canFuse || fused)) v = 42;
                if (id == C_LHYNKAL_WANDERING_FOOL && se && !evolveLater && safe && f.space >= 3 && !f.field &&
                   !b.kill && !b.know && f.energy >= 2 && (hard || h.doom < 5)) v = 25;
                if (id == C_ARULUMAYA_MYSTIC_SEER && se && !reserve && !b.know && !f.keep && !b.kill &&
                   hard && !f.drawEngine && f.energy >= 1 && first) v = 29;
                if (id == C_ENAMORED_RESEARCHER && (x[3] == 0) && !se && f.energy >= 1 && f.space >= 1 && !b.kill &&
                   !f.field) v = Math.Max(v, 22f);
            }
            if (k == Fuse && !b.kill)
            {
                if (id == C_ECSTATIC_SCHOLAR && (h.basic != 0) && (clear || f.energy == 0 || f.turn <= 2) && f.hand >= 2)
                    v = Math.Max(v, 20f);
                if (id == C_SEPHIE_MAVEN_CONVICT && h.basic >= 2 && f.energy >= 1 && !f.field &&
                   (!super || f.energy >= 4) && f.hand >= 3 && safe) v = (clear || h.basic >= 3) ? 23 : 16;
            }
            if (k != Play) continue;
            if (id == C_SPELLBOUND_PROFESSOR)
            {
                if ((super || (x[3] != 0)) && !b.kill && !f.field && (f.space >= 1 || (h.habit != 0)))
                    v = super ? 37 : ((h.advent != 0) || (h.seeds != 0) || (h.crystals != 0) ? 18 : 11);
                if (!super && (f.se != 0) && (h.small != 0) && (h.lecture == 0) && !b.kill) v = -17;
                else if ((x[3] == 0) && (h.advent == 0) && (h.seeds == 0) && (h.crystals == 0) && !b.kill) v = -8;
            }
            if (id == C_SHYMM_LOVE_BEWITCHED && !b.kill && !f.field)
            {
                if ((x[3] != 0) || (h.encroach != 0) || (h.crystals != 0) || (h.habit != 0) || h.seeds > 1) v = Math.Max(v, hard ? 18f : 12f);
            }
            if (id == C_ADVENT_OF_THE_ELD_CRYSTALS && !lethal)
            {
                if (reflected || noAction || ((h.lecture != 0) && full)) v = -42;
                else if (h.teacherReady && (h.lecture == 0) && reserve) v = -5;
                else if (f.space > 0 && !b.kill)
                {
                    if (free && (h.lecture != 0)) v = grow ? 36f : (hard && f.played < 50 ? 20f : 6f);
                    else if (free && ((h.teacher != 0) || (f.shop != 0) || apply || hard || (debuff != 0) || (h.shymm != 0)))
                        v = Math.Max(v, ((h.teacher != 0) || (f.shop != 0) || apply) ? 23f : 17f);
                    else if (!free && f.turn >= 2 && h.encroach >= 12 && f.energy < 3) v -= 6;
                }
                else if (f.space == 0 && !b.kill && (h.crystals != 0)) v = -7;
                if ((h.lecture != 0) && (f.played >= 56 || (f.played >= 18 && (!hard || f.energy == 0) &&
                   !((f.shop != 0) || b.damagingDraw))) && (spend == 0) && (debuff == 0) && (!hero || f.gap == 0)) v = -32;
            }
            if (id == C_CRYSTALSPAWN)
            {
                bool home = d >= 0 && ti[d][2] == Ally && (tf[d][5] != 0);
                bool aim = j >= 0;
                bool marked = (debuff != 0) || (hero && (f.need == Debuffs || f.need == DebuffsOrBlock) && f.gap > 0);
                bool expose = aim && f.foe[j].artifact > 0 && (f.keep || (f.scourge != 0) || (h.teacher != 0) || marked);
                bool finish = aim && marked && ((debuff > 0 && debuff <= h.crystals && f.foe[j].attack <= 6) ||
                          (hero && f.gap <= h.crystals && h.encroach > 6));
                if (reflected || noAction || f.played > 93) v = -46;
                else if (b.kill && !((h.lecture != 0) || (f.shop != 0) || marked)) v = -9;
                else if (home)
                {
                    // Casting on the player increases powered damage. The max HP
                    // loss costs current HP only above the resulting maximum.
                    bool affordable = f.maxHP >= f.hp + 2 || (h.shymm != 0) || f.maxHP <= 26;
                    bool helps = hard && ((h.attacks != 0) || (h.subject != 0) || (f.held != 0) || f.played <= 9);
                    if (grow || (h.lecture != 0) || (h.teacher != 0) || h.eclipse) v = 32;
                    else if (affordable && (helps || apply || (h.shymm != 0) || (f.shop != 0))) v = 23;
                    else if (helps && f.incoming < f.hp - 3 && h.encroach <= 16) v = 16;
                    else v = (f.shop != 0) || (hits != 0) ? 12 : affordable ? 6 : -5;
                    if (h.shymmReady && (h.shymm == 0) && !f.field && f.energy > 1 && h.crystals < 3) v -= 19;
                    if (f.field && (h.teacher == 0) && !h.eclipse && (h.attacks != 0)) v = 23;
                    if (full && (f.shop == 0)) v = -27;
                    if (h.teacherReady && (h.lecture == 0) && reserve) v = -3;
                }
                else if (aim)
                {
                    if (f.field) v = -49;
                    else if (expose) v = 39;
                    else if (finish && (h.teacher == 0)) v = 36;
                    else if (marked && (h.teacher == 0) && (debuff <= 2 || f.turn >= 4) && f.foe[j].attack < 8 &&
                            f.incoming <= 8 && f.foe[j].hp < 90) v = 24;
                    else if (f.foe[j].attack == 0 && f.foe[j].hp < 14 && (h.lecture == 0) && !apply) v = 4;
                    else v = -25;
                }
                else v = -28;
                if ((h.lecture != 0) && f.played >= 59 && !hero && (f.shop == 0)) v = -32;
            }
            if (id == C_BEWITCHING_ELD_CRYSTALS && !b.kill)
            {
                if (cost == 1 && ((spend != 0) || f.incoming <= 3 || (h.teacher != 0) || super)) v += 10;
                if (cost == 2 && (h.encroach >= 5 || (h.teacher != 0) || super || ((spend != 0) && setup))) v += 7;
                if ((x[3] == 0) && cost == 2 && f.energy <= 2 && f.incoming >= 10 && (h.encroach == 0)) v -= 8;
            }
            if (id == C_FORESIGHT && (x[13] != 0) && f.space >= 1 && !b.kill && h.encroach < 20 && !f.field) v += 14;
            if (id == C_ARULUMAYA_MYSTIC_SEER && !b.kill && !f.drawEngine && safe && hard && f.turn < 5)
                v = Math.Max(v, super ? 30f : 22f);
            if (id == C_ARCANE_ITEM_SHOP && !b.kill && cost >= 3 && safe && (x[3] != 0) && f.turn < 5 &&
               f.energy < cost + 2 && (h.grow || h.gift || h.freeCrowd || f.incoming >= 9)) v -= 11;
            if (id == C_STORY_OF_A_LIFETIME && !b.kill)
            {
                if (dig && f.space >= 2 && h.basic > 0) v += 7;
                if (h.basic > 0 && f.space > 0 && a[13] >= 4 && f.energy >= 2) v += 6;
                if (f.played >= 56) v = -42;
            }
            if (id == C_ELIMINATION_UNLEASHED && (a[13] == 0) && (a[12] == 0) && (spend == 0) && (f.shop == 0)) v = -14;
            if (id == C_ECSTATIC_SCHOLAR && super && f.energy >= 2 && fused && !b.kill && !b.noHeal &&
               f.maxHP >= f.hp + 8 && !f.field && f.space >= 1) v = Math.Max(v, 25f);
            if (id == C_ENAMORED_RESEARCHER && !lethal)
            {
                if (f.energy == 0 && (a[12] == 0) && (f.shop == 0) && !f.drawEngine && !h.vengeance)
                    v = Math.Min(v, -19f);
                else if (f.space == 0 && (x[23] == 0) && (a[12] == 0) && (f.shop == 0) && (f.held == 0)) v -= 8;
                else if ((f.energy != 0) && h.gift && f.space >= 2 && f.held <= 1 && !b.kill) v += 8;
            }
            if (id == C_OBSESSED_TEST_SUBJECT && j >= 0 && !lethal && !f.field && !((b.thorn[j] != 0) && v < -10))
            {
                var e = f.foe[j];
                bool direct = !e.minion || (f.main == 0) || f.crystal;
                bool saved = a[10] < f.incoming;
                bool urgent = f.incoming >= f.hp;
                if (!urgent && (h.trigger == 0) && h.enchant && f.space > 0) v -= 6;
                if (!urgent && (a[7] == 0) && (h.trigger != 0) && !e.vulnerable && f.energy > 0) v -= 6;
                if (!urgent && h.gift && f.space > 0 && f.energy >= 1 && (a[7] == 0) && (x[22] == 0)) v -= 7;
                if ((x[22] != 0) && !b.noHeal && e.shield < a[6] && f.hp + 9 <= f.maxHP && !b.kill && (h.trigger == 0) && !h.gift)
                    v += Math.Min(8f, .35f * (a[6] - e.shield));
                if ((x[23] != 0) && direct && (e.artifact == 0) && e.shield < a[6] && (h.trigger == 0) && !h.gift &&
                   (!hero || b.tower || e.hp < 330))
                {
                    if (e.hp > e.doom) v += 4.5f;
                    if (e.hp > e.doom && e.hp - e.doom <= 2 * (a[6] - e.shield)) v += 3;
                }
                if ((x[10] != 0) && (x[22] == 0) && (x[23] == 0) && !saved && !free && f.energy <= 1 &&
                   f.held > 1 && (a[7] == 0) && (spend == 0) && (hits == 0)) v -= 3;
            }
            if (id == C_HUMANE_LOVE && (x[3] != 0) && f.held > 0 && f.space > 0 && !b.kill && !f.field && !h.grow)
                v += 4;
            if (id == C_POPPY_MYSTERIAN_SECRETARY && free && f.space > 0 && f.energy > 0 && !b.kill &&
               !f.field && b.limit >= 3) v += 5;
            if (id == C_MYSTERIAN_MISSILE && j >= 0 && !f.field && !b.kill && f.energy >= 1 && !f.foe[j].vulnerable &&
               ((h.attacks != 0) || (f.held != 0) || h.gift)) v += 4;
            if (id == C_LHYNKAL_WANDERING_FOOL && !f.field && !b.kill)
            {
                if (f.size > 1 && j == h.main && leader.hp > leader.doom && f.boss) v += 6;
                if (super && f.space >= 3 && f.energy >= 1) v += 10;
                if (h.doom >= 10 && f.turn >= 5 && !full && !hero && f.incoming >= f.hp && (h.freeDraw == 0) && (f.held == 0))
                    v -= 4;
                if (h.doom > 58 && (debuff == 0) && !hero && !h.vengeance && (f.shop == 0) && full) v = -32;
            }
            if ((id == C_FORESIGHT || id == C_INSIGHT || id == F_FINESSE || id == F_FLASH_OF_STEEL || id == F_MASTER_OF_STRATEGY)
                && free && f.space >= 1 && f.energy > 0 && (dig || waiting) && !b.kill && f.played < 28) v += 5;
            if ((h.lecture != 0) && f.played >= 80 && (x[24] != 0) && !lethal) v = -45;
            if (!float.IsFinite(v)) return 12;
        }
        return 0;
    }
}
