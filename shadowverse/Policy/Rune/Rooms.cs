using static SpireAdvisor.Forestcraft.Policy.RuneTables;

namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RuneMacro
{
    private void Rooms()
    {
        bool strong = Count(DraftCore.Keys) > 0;
        int duration = items.GetValueOrDefault("PUMPKIN_CANDLE");
        bool forge = Verb(13).Any(i => Key(f.Source(i)) == "REST:BEELZEBUB_FORGE");
        int last = Tokens.LastOrDefault(i => f.Kind(i) == 5 && f.Zone(i) == 1 && !NonTransferable.Contains(Id(i)), -1);
        bool protect = ItineraryWatch.Contains(Name(last));
        foreach (int i in Actions)
        {
            int s = f.Source(i);
            string key = Key(s), name = Name(s);
            ref double v = ref score[i];
            if (kind == 9)
            {
                if (Multiple && f.Verb(i) == 16) v = Math.Max(43, ItineraryRetain.GetValueOrDefault(name));
                else if (Multiple && f.Verb(i) == 17) v = -49;
                else if (!Multiple)
                {
                    bool sacrifice = Has("BEELZEBUB_TRIBUTE_CASKET") && (seals & 4) == 0;
                    if (f.Verb(i) == (sacrifice ? 17 : 16)) v += 12;
                    if (act == 0 && f.Verb(i) == 16)
                    {
                        if ((tributes & 4) == 0 && BuildRelics.GetValueOrDefault(name) >= 6.5) v = 24;
                        if ((tributes & 4) == 0 && SynergyRelic.GetValueOrDefault(name) >= 8.5) v = 27;
                        if (BattleSustained.Contains(name)) v = 34;
                    }
                }
                continue;
            }
            if (kind == 7 && f.Verb(i) == 13)
            {
                switch (key)
                {
                    case "REST:BEELZEBUB_FORGE": v = 52; break;
                    case "REST:KINDLE":
                        v = floor >= 45 && duration < (act == 2 ? 3 : 1) ? 18 : duration <= 2 ? 11 : 0;
                        if (floor >= 45 && v > 0) v = 24;
                        break;
                    case "REST:SMITH":
                        float good = plain.Select(k => CyclesCamp.GetValueOrDefault(k)).DefaultIfEmpty().Max();
                        v = 6 + 3 * B(good >= 14) + 3 * B(good >= 18) + 4 * B(plain.Contains(ADVENT) && D(TEACHER) > 0); break;
                    case "REST:HEAL":
                        v = missing > 25 ? 25 : missing >= 18 ? 17 : missing >= 13 ? 3 : -7;
                        if (Health < .60) v = 29;
                        if (Has("STONE_HUMIDIFIER")) v += 9;
                        if (floor >= 45 && missing >= 10) v = 22;
                        break;
                    case "REST:COOK": v = missing <= 22 ? 24 : Health > .52 ? 17 : 10; break;
                    case "REST:CLONE": v = D(GUILD) > 0 ? 26 : strong ? 19 : Count(DraftPermanent.Keys) > 0 ? 12 : 3; break;
                    case "REST:LIFT": v = 6.8; break;
                }
            }
            if (kind == 6 && f.Verb(i) == 12 && s >= 0)
            {
                string tag = key.Split('.')[^1], label = f.Aux(s) > 0 ? Names[f.Aux(s)] : tag;
                string ev = key.Split('.')[0].Replace("EVENTOPT:SHADOWVERSEBYDMOD_EVENT_", "");
                if (key.StartsWith("EVENTOPT:NEOW.", StringComparison.Ordinal))
                    v += tag switch
                    {
                        "GOLDEN_PEARL" or "WINGED_BOOTS" => 1.8,
                        "NEOWS_BONES" => 1.2,
                        "ARCANE_SCROLL" => 1.6,
                        "PHIAL_HOLSTER" => .7,
                        "LARGE_CAPSULE" => 1.5,
                        "CURSED_PEARL" => -2.6,
                        "PRECISE_SCISSORS" => .8,
                        _ => 0
                    };
                if (key.Contains("RIFT_WITCH.") && tag is "FORESIGHT_LEAVE" or "PEER_DEEPER_LEAVE") v += 3;
                foreach (var table in new[] { BuildAncients, SynergyAncient, PlanningBenefits })
                    if (table.TryGetValue(label, out float value)) v = value;
                if (PlanningBenefits.TryGetValue(tag, out float benefit)) v = benefit;
                v = EventOffset(ev, tag, strong) ?? DraftAncients.GetValueOrDefault(label, (float)v);
                if (label == "PUMPKIN_CANDLE" && act == 1) v -= 3;
                if (label == Seal && gold < 50) v -= 4;
                if (ev == "DESOLATE_GRAVE_MAGE" && tag == "BLOOD" && DraftRelics.GetValueOrDefault(label) >= 22) v = 24;
                if (BattleAncient.TryGetValue(label, out float a)) v = a;
                if (CyclesEssence.TryGetValue(label, out float b)) v = b;
                if (ev == "RIFT_WITCH" && tag == "FORESIGHT" && hp >= 37 && Paid + Free + D(ADVENT) > 0) v = 27;
                if (ev == "ANCIENT_CRYSTAL" && tag == "RECEIVE_DARK_CRYSTAL") v = hp >= 15 ? 27 : 12;
                if (tag == "SINK_GOLD" && (missing >= 21 || act == 2 && gold >= 190)) v = 21;
                if (tag == "BOW_TO_WHITE" && Health > .7) v = -18;
                v *= 1.23;
                if (!Multiple) continue;
                if (ItineraryAncient.TryGetValue(label, out float ancient))
                {
                    v = ancient;
                    switch (label)
                    {
                        case "BRILLIANT_SCARF": v += Paid + Free >= 2 ? 8 : -5; break;
                        case "BLESSED_ANTLER" when D(SCHOLAR) + D(WARD) > 0: v += 5; break;
                        case "PRISMATIC_GEM" when act == 2: v += 12; break;
                        case "ECTOPLASM" when act == 2 || gold > 180: v += 12; break;
                        case "SPIKED_GAUNTLETS" when D(WARD) > 0: v -= 3; break;
                        case Seal: v += gold < 60 ? -15 : gold >= 185 ? 6 : 0; break;
                        case "PUMPKIN_CANDLE" when act == 2 && seals != 7: v -= 7; break;
                        case "SIGNET_RING": if (Has(Seal)) v += 15; if (Has("ECTOPLASM")) v = -10; break;
                        case "RUNIC_PYRAMID" when D(SEPHIE) + D(SCHOLAR) > 0: v += 10; break;
                        case "GOLDEN_PEARL" when Has("ECTOPLASM"): v = -10; break;
                    }
                }
                if (ev == "BEELZEBUB_AUDIENCE")
                    v = tag switch { "SUMMONS" => protect ? 66 : 20, "TRIBUTE" => protect ? 13 : 48, "RESIGN" => -68, _ => v };
                if (ev == "RIFT_WITCH" && tag == "FORESIGHT" && hp >= 38 && D(SCHOLAR) > 0) v = 43;
                if (act != 0 && f.Aux(s) > 0 && ValuationAncients.TryGetValue(label, out float item))
                {
                    v = item;
                    if (label == Seal && (gold < 97 || Has("ECTOPLASM"))) v -= 21;
                    if (label == "ECTOPLASM" && Has(Seal)) v -= 26;
                    if (label == "BRILLIANT_SCARF" && D(ENAMORED) + Free < 2) v -= 9;
                    if (label == "SOZU" && act < 2) v -= 7;
                    if (label == "SPIKED_GAUNTLETS" && D(WARD) + D(BREW) > 0) v -= 5;
                }
                if (ev == "BEELZEBUB_DEMAND" && tag == "WITHDRAW") v = 66;
                if (ev == "BEELZEBUB_DEMAND" && tag == "OFFER") v = -48;
                continue;
            }
            v *= 1.23;
            if (!Multiple || f.Verb(i) != 13) continue;
            if (key == "REST:BEELZEBUB_FORGE") v = -85;
            if (key == "REST:KINDLE")
            {
                if (duration < (act == 2 ? 3 : 2) && Health >= .68) v = 37;
                else if (duration >= 4) v = -8;
            }
            if (key == "REST:HEAL" && Has("STONE_HUMIDIFIER") && missing > 0) v = 33;
            if (key == "REST:SMITH" && raw > 0 && D(TEACHER) > 0 && !forge && hp >= Math.Max(33, .55 * maxHp) && floor < 46) v = Math.Max(v, 48);
        }
    }

    private double? EventOffset(string name, string tag, bool strong) => (name, tag) switch
    {
        ("DESOLATE_GRAVE_MAGE", "FORGET") => 22,
        ("DESOLATE_GRAVE_MAGE", "BLOOD") => 0,
        ("SOUTHERN_ACADEMY", "QUESTION") => -4,
        ("SOUTHERN_ACADEMY", "LEAVE") => 5,
        ("SOUTHERN_ACADEMY", "SIT") => hp >= 63 && act < 2 ? 8 : -14,
        ("RITUAL_GUARDIANS_DIARY", "READ") => missing < 13 ? 11 : 2,
        ("RITUAL_GUARDIANS_DIARY", "CLOSE") => 6,
        ("FOREST_WARDEN_TEACHING", "TRIBUTE") => missing > 17 ? 15 : -10,
        ("FOREST_WARDEN_TEACHING", "HONESTY") => hp >= 39 && D(Strike) > 0 ? 8 : -5,
        ("FOREST_WARDEN_TEACHING", "LEAVE") => 2,
        ("CURTAIN_OF_BLOSSOMS", "SIT_DOWN") => maxHp >= 74 && strong && (hp > 47) ? 10 : -3,
        ("CURTAIN_OF_BLOSSOMS", "ACCEPT_REBIRTH") => 18,
        ("CURTAIN_OF_BLOSSOMS", "OVERTURN_TABLE") => 0,
        ("CURTAIN_OF_BLOSSOMS", "GUESS_SAKURA") => -9,
        ("CURTAIN_OF_BLOSSOMS", "LEAVE") => 6,
        ("SCORCHED_GLACIER_RING", "SPAR") => hp > 44 ? 12 : -12,
        ("SCORCHED_GLACIER_RING", "LOOT") => 8,
        ("SCORCHED_GLACIER_RING", "TEMPER") => -3,
        ("SCORCHED_GLACIER_RING", "MOCK") => -5,
        ("ANCIENT_CRYSTAL", "RECEIVE_DARK_CRYSTAL") => hp >= 24 ? 11 : -9,
        ("ANCIENT_CRYSTAL", "RECEIVE_WARM_CRYSTAL") => -4,
        ("RIFT_WITCH", "FORESIGHT") => hp >= 49 && strong ? 18 : -15,
        ("RIFT_WITCH", "LEAVE") => 5,
        ("RIFT_WITCH", "REWRITE") => hp > 55 ? 6 : -9,
        ("RIFT_WITCH", "PEER_DEEPER") => -17,
        ("RIFT_WITCH", "PEER_ABYSS") => -42,
        ("FORBIDDEN_SANCTUARY", "ARCHIVE") => hp >= 29 ? 11 : -5,
        ("FORBIDDEN_SANCTUARY", "REST") => missing >= 30 ? 18 : -8,
        ("FORBIDDEN_SANCTUARY", "TRUTH") => 7,
        ("HEARTBEAT_BEHIND_THE_DOOR", "HELP_SEAL_THE_DOOR") => hp >= 43 && strong ? 9 : -9,
        ("HEARTBEAT_BEHIND_THE_DOOR", "TAKE_THE_DETOUR") => 4,
        ("CLOVEN_DICE_CUP", "HOLD_FAST") => hp >= 45 && strong ? 10 : -3,
        ("CLOVEN_DICE_CUP", "SIT_BY_FIRE") => missing > 13 ? 8 : 2,
        ("CLOVEN_DICE_CUP", "SWAP_ARTS") => !strong ? 2 : -7,
        ("PURE_HEART_LABORATORY", "ADMIRE_DOG") => 12,
        ("PURE_HEART_LABORATORY", "BACK_OFF") => 13,
        ("PURE_HEART_LABORATORY", "TAKE_NOTES") => -10,
        ("PURE_HEART_LABORATORY", "COOPERATE") => -8,
        ("CAUSELESS_CYCLE", "LEAVE") => missing >= 9 ? 14 : 3,
        ("CAUSELESS_CYCLE", "USE") => 8,
        ("CAUSELESS_CYCLE", "CUT") => hp >= 65 ? 6 : -5,
        ("RELIC_TECHNICIAN", "SHOW") => strong ? 14 : -4,
        ("RELIC_TECHNICIAN", "LEAVE") => 6,
        ("RELIC_TECHNICIAN", "LET_HER_CHOOSE") => -8,
        ("GENTLE_JUDGMENT", "ACCEPT_TRIAL") => hp >= 51 ? 11 : -8,
        ("GENTLE_JUDGMENT", "OBSERVE_HIM") => 8,
        ("GENTLE_JUDGMENT", "LEAVE") => -5,
        ("ROTTING_BLOSSOM_MOON", "WALK_PAST") => missing >= 10 ? 12 : 1,
        ("ROTTING_BLOSSOM_MOON", "DRINK_TOGETHER") => 7,
        ("BEFORE_THE_SIXTH_TOLL", "TAKE_THE_ARROW") => -60,
        ("BEFORE_THE_SIXTH_TOLL", "RING_THE_BELLS") => hp > 18 ? 12 : -4,
        ("BEFORE_THE_SIXTH_TOLL", "RUSH_THE_EXIT") => 5,
        ("UNDER_THE_SAME_EAVES", "STAY_A_WHILE") => hp > 30 ? 10 : -10,
        ("UNDER_THE_SAME_EAVES", "LEAVE_IN_RAIN") => 3,
        ("BEELZEBUB_DEMAND", "OFFER") => hp > (maxHp + 9) / 10 ? 48 : -24,
        ("BEELZEBUB_AUDIENCE", "TRIBUTE") => missing > 0.21 * maxHp ? 33 : 21,
        ("BEELZEBUB_AUDIENCE", "SUMMONS") => 26,
        ("BEELZEBUB_AUDIENCE", "RESIGN") => -68,
        _ => null
    };
}
