// Adapted from AlphaDefect-Public v0.115.0 (MIT). See LICENSE.AlphaDefect.txt.
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using System.Collections;
using System.Reflection;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using shadowversebydmod.Scripts.Cards.CardInterface;
using shadowversebydmod.Scripts.Orbs.Amulets;

namespace SpireAdvisor.Forestcraft.Obs;

/// <summary>实体记录的类型（导出给训练端，数值只追加不改）。</summary>
internal enum TokenKind { Pad = 0, Global = 1, Creature = 2, Power = 3, Card = 4, Relic = 5, Potion = 6, Orb = 7, MapNode = 8, Option = 9, Move = 10, SphereCell = 11, SelectPrompt = 12, SelectedCard = 13, RouteSummary = 14, CombatStat = 15, EncounterPool = 16 }

/// <summary>实体所在区域。</summary>
internal enum Zone { None = 0, Ally = 1, Enemy = 2, Hand = 3, Draw = 4, Discard = 5, Exhaust = 6, Deck = 7, Offer = 8, Play = 9, Pack1 = 10, Pack2 = 11, UpgradePreview = 12, RewardGroup1 = 13, RewardGroup2 = 14, RewardGroup3 = 15,
    /// <summary>格式 20：玩家知道位置的抽牌堆第 1、2 张，第 3 张及以后（见 Observation.DrawTop）。</summary>
    DrawTop1 = 16, DrawTop2 = 17, DrawTop3 = 18 }

/// <summary>Public format-30 observation for a single live Shadowverse player.</summary>
internal sealed partial class Observation
{
    const int TokInts = 5, TokFeats = 20, CandInts = 5, HeaderInts = 34;
    const int FormatShadowverse = 30, TokFeats27 = 22, TokFeats29 = 30, CandFeats29 = 20, CandFeats26 = 14;
    // Preserve the v0.115.0 feature gates of format 30. No fallback to another character's schema.
    static readonly bool V20 = true, V21 = true, V22 = true, V23 = true, V24 = true,
        V26 = true, V27 = true, V29 = true, V30 = true, V22T = true, F113 = true;
    readonly int[] Header = new int[HeaderInts];
    readonly List<int> TI = new(128 * TokInts), CI = new(16 * CandInts);
    readonly List<float> TF = new(128 * TokFeats29), CF = new(16 * CandFeats29);
    int NumTokens => TI.Count / TokInts;
    int NumCands => CI.Count / CandInts;

    readonly Dictionary<object, int> _index = new(128, ReferenceEqualityComparer.Instance);
    readonly Dictionary<MapPoint, int> _route = new();     // 现在可前往的节点 → 它的路线摘要记录
    float[] _f = new float[TokFeats];
    /// <summary>格式 27 加的记录特征 20、21（V27 时 Emit 接在 _f 后面写出；手牌记录的标黄、标红，见 AddCard）。</summary>
    readonly float[] _x = new float[TokFeats27 - TokFeats];
    /// <summary>格式 29 加的记录特征 22–29（V29 时 Emit 接在 _x 后面写出；各记录类型的含义见 R3-格式29规格.md）。</summary>
    readonly float[] _y = new float[TokFeats29 - TokFeats27];
    /// <summary>格式 29 加的候选特征 14–19（每个候选开头清零，V29 时接在 12–13 后面写出；战斗内、战斗外的含义见 R3-格式29规格.md）。</summary>
    readonly float[] _cy = new float[CandFeats29 - CandFeats26];

    private static bool RunePublic => Vocab.IsRune;
    private static bool ForestPublic => !Vocab.IsRune;
    private HashSet<string>? _phoenixNames;

    [ThreadStatic] static FrameContext? _current;
    static FrameContext Current => _current ?? throw new InvalidOperationException("No live observation");

    internal static Policy.Frame Build(FrameContext context, Decision d)
    {
        if (_current != null) throw new InvalidOperationException("Reentrant observation");
        var profile = SpireAdvisor.Advisor.ModelManager.For(context.Run.Players[0].Character)
            ?? throw new InvalidOperationException("Unsupported character");
        using var scope = Vocab.Use(profile);
        var o = new Observation();
        _current = context;
        try
        {
            MemoBegin();
            o.Encode(context, d);
            return new(o.Header, o.TI.ToArray(), o.TF.ToArray(), o.CI.ToArray(), o.CF.ToArray());
        }
        finally
        {
            _current = null;
            MemoEnd();
            context.RestorePreviews();
        }
    }

    HashSet<CardModel>? _bridgePool;

    void Encode(FrameContext run, Decision d)
    {
        var s = run.Run;
        var me = s.Players[0];
        bool inCombat = CombatManager.Instance.IsInProgress && me.PlayerCombatState != null;
        _bridgePool =!inCombat && d.Kind == DecisionKind.Event ? BridgePool(me) : null;

        int globTok = AddGlobal(s, me, d, inCombat);
        foreach (string archKey in ShadowverseBridge.ActiveArchetypeKeys(s, me))
        {
            Begin(); _f[0] = 1;
            Emit(null, TokenKind.Power, Vocab.Id(archKey), Zone.Ally, globTok, 0);
        }
        // 生物、能力、充能球、战斗中的牌
        if (inCombat) AddCombat(me);
        else AddOutOfCombat(me);

        foreach (var r in me.Relics)
        {
            AddRelic(r, Zone.Ally);
            if (ForestPublic && r is shadowversebydmod.Scripts.Relics.LegacyAlterplaneArbiter crossover)
                Crossover37(crossover, globTok, Zone.Ally);
        }
        var slots = me.PotionSlots;
        for (int i = 0; i < slots.Count; i++)
            if (slots[i] is { } p) AddPotion(p, Zone.Ally, i);

        if (d.Kind == DecisionKind.Map) AddMap(s);
        else if (!inCombat) AddRoutesAhead(s);     // 版本 13：战斗外的其他决策也给接下来可前往节点的路线摘要
        if (d.Kind == DecisionKind.Minigame && Current.Sphere is { } sphere) AddCrystalSphere(sphere);
        if (d.Kind == DecisionKind.CardSelect && run.Selecting is { } pc) AddSelectPrompt(pc, run.SelectedIndices, inCombat);

        // 看得到但不是候选的对象
        foreach (var (obj, zone, price) in d.Shown)
        {
            if (_index.ContainsKey(obj)) continue;
            switch (obj)
            {
                case CardModel c: AddCard(c, zone); break;
                case PotionReward { Potion: { } pot } pr: AddPotion(pot, zone, -1); _index[pr] = NumTokens - 1; break;
                case PotionModel p: AddPotion(p, zone, -1, price); break;
                default: Ref(obj); break;
            }
        }
        // 版本 19（第十七份外部评审，决策记录 227）：商店里买不起的商品（买得起的是候选）。每件一条能力类记录，挂在全局记录上，
        // 词表 ID 为商品本身（卡牌、遗物、药水；删牌为 SHOP_REMOVAL），0 价格，1 还差多少金币，2 类别（1 卡牌、2 遗物、3 药水、4 删牌），
        // 17 为 1（训练端按它找出这类记录，乘清零的门控）
        foreach (var (obj, price) in d.Locked)
        {
            Begin(); _f[0] = price; _f[1] = Math.Max(0, price - me.Gold); _f[17] = 1;
            _f[2] = obj switch { CardModel => 1, RelicModel => 2, PotionModel => 3, _ => 4 };
            int lid = obj switch { CardModel c => Vocab.Id(c), RelicModel r => Vocab.Id(r), PotionModel p => Vocab.Id(p), _ => Vocab.Id(Vocab.ShopRemoval) };
            Emit(null, TokenKind.Power, lid, Zone.Offer, globTok, 0);
        }

        _sel = run.Selecting;       // 格式 29：选牌候选用（V29Common.cs）
        _selPending = V29 && d.Kind == DecisionKind.CardSelect && _sel != null
            ? run.SelectedIndices.Select(i => _sel.Options[i]).ToList() : null;
        AddChoices(d, me, inCombat);
        EncounterPool(s);
        FillHeader(run, d, s, me, inCombat, FormatShadowverse);
    }

    void Begin() { Array.Clear(_f); Array.Clear(_x); Array.Clear(_y); }

    /// <summary>全局记录（类型 1）：幕、层数、进阶、金币、生命、能量、星、回合、球位、药水栏、牌组张数、房间、问号房与药水几率；特权的下一场遭遇。返回它的下标。</summary>
    int AddGlobal(RunState s, Player me, Decision d, bool inCombat)
    {
        // 全局
        Begin();
        _f[0] = s.CurrentActIndex; _f[1] = s.TotalFloor; _f[2] = s.AscensionLevel; _f[3] = me.Gold;
        _f[4] = me.Creature.CurrentHp; _f[5] = me.Creature.MaxHp;
        if (me.PlayerCombatState is { } pcs0 && inCombat)
        {
            _f[6] = pcs0.Energy; _f[7] = pcs0.MaxEnergy; _f[8] = pcs0.Stars; _f[9] = pcs0.TurnNumber; _f[10] = pcs0.OrbQueue.Capacity;
            if (V29) _y[0] = NextEnergy29(me, pcs0, me.Creature.CombatState!);     // 格式 29（G21/G72）：现在结束回合，下个玩家回合开始时的能量（Run29.cs）
        }
        else if (V29) _y[1] = MaxEnergyOut29(me);      // 格式 29（G62 J5）：战斗外的能量上限（Run29.cs）
        _f[11] = me.PotionSlots.Count; _f[12] = me.Deck.Cards.Count; _f[13] = inCombat ? 1 : 0;
        _f[14] = (int)(s.CurrentRoom?.RoomType ?? 0); _f[15] = d.Selected;
        // 版本 9：问号房此刻遇到普通战、宝箱、商店的几率（其余为事件；游戏不显示，但规则公开、可按经历推算），药水掉落几率
        try
        {
            var uo = s.Odds.UnknownMapPoint;
            _f[16] = Math.Max(0, uo.MonsterOdds); _f[17] = Math.Max(0, uo.TreasureOdds); _f[18] = Math.Max(0, uo.ShopOdds);
            _f[19] = me.PlayerOdds.PotionReward.CurrentValue;
        }
        catch { }
        if (ForestPublic) Global32(me, inCombat);
        return Emit(null, TokenKind.Global, Vocab.Id(me.Character), Zone.None, -1, Vocab.Id(s.Act));
    }

    /// <summary>战斗中：生物与能力、招式（先算回合结束预演）、战斗计数、充能球、手牌、抽牌堆（已知顶部单列，其余按 ID 排序）、弃牌堆、消耗堆、打出区。</summary>
    void AddCombat(Player me)
    {
        var cs = me.Creature.CombatState!;
        int slot = 0;
        _phoenixNames = null;
        if (RunePublic)
            foreach (var enemy in cs.Enemies)
                if (enemy.IsAlive && enemy.Monster is shadowversebydmod.Scripts.CharBosses.DownfallDragonPhoenixBoss phoenix)
                    _phoenixNames = phoenix.State.Dragon.FiveNames.GetValueOrDefault(me.NetId);
        _sureHits = F113 ? new() : null;
        Et29Last = default;
        _endTurn = EndTurnPreview(cs, me, out _worstLoss, out _luckyKills, out _lossAfter, out _devourer, out _sureHp, sureHitsOut: _sureHits);
        _et29 = Et29Last;       // 格式 29：主调用的拆分输出（V29Common.cs；之后的转身、无额外回合两次调用会覆盖 Et29Last）
        // 格式 20：凯撒蟹战里（玩家身上有被包围）另按转身之后的朝向算一份，给会让玩家转身的候选用（见 SurroundTurns）
        _surround = V20 ? me.Creature.GetPower<MegaCrit.Sts2.Core.Models.Powers.SurroundedPower>() : null;
        _lossAfterFlip = _surround != null ? FlippedLoss(cs, me, _surround) : null;
        // F113 第四轮：佩尔之眼的额外回合在出牌之后就没有了，另算一份不带额外回合的预演给出牌候选（头部 32 用的敌人塞牌数照现在的）
        _lossAfterNoExtra = null;
        if (PaelsExtraTurn)
        {
            int shoved = HandShoved;
            try { EndTurnPreview(cs, me, out _, out _, out var noEx, out _, out _, noExtraTurn: true); _lossAfterNoExtra = noEx; } catch { }
            HandShoved = shoved;
        }
        if (V29) PlanMoves(cs);     // 格式 29（G05）：逐个生物输出之前先排好各怪物的招式计划（Creatures29.cs）
        foreach (var c in cs.Creatures) AddCreature(c, slot++, cs);
        _endTurn = null; _plans = null;
        var pcs = me.PlayerCombatState!;
        int playerTok = _index[me.Creature];
        AddCombatStats(cs, me, playerTok);
        if (V20) AddStarStats(cs, me, playerTok);
        if (V21) AddSilentStats(cs, me, playerTok);
        if (V22) AddStats22(cs, me, playerTok);
        if (V24) AddFoolStats(cs, me, playerTok);
        if (ShadowverseBridge.TryGetCombatStats(cs, me, out float svEp, out float svSep, out float svUses,
                out float svCombo, out float svAllies, out float svAllyHp, out float svAmulets, out float svCrests))
        {
            Begin();
            _f[0] = 5; _f[1] = svEp; _f[2] = svSep; _f[3] = svUses; _f[4] = svCombo;
            _f[5] = svAllies; _f[6] = svAllyHp; _f[7] = svAmulets; _f[8] = svCrests;
            if (RunePublic && me.Character is shadowversebydmod.Scripts.Characters.RunecraftCharacterBase)
            {
                // Two independent counters. Replays count, synthetic entries from Reanimate do not.
                foreach (var entry in CombatManager.Instance.History.CardPlaysFinished)
                {
                    var play = entry.CardPlay;
                    if (play.Player.NetId != me.NetId) continue;
                    if (entry.HappenedThisTurn(cs)) _f[14]++;
                    var col = play.Card switch {
                        shadowversebydmod.Scripts.Cards.CardCraft.Token.ObsessedTestSubject => 9,
                        shadowversebydmod.Scripts.Cards.CardCraft.Runecraft.VolunteerTestSubject => 10,
                        _ => 0
                    };
                    if (col != 0 && !shadowversebydmod.Scripts.GlobalStates.ReanimateProgress.IsSyntheticFinishedHistory(play))
                        _f[col]++;
                }
                _f[11] = shadowversebydmod.Scripts.Utils.MysterianPlayHistory.CountCompletedMysterianPlays(me);
                _f[12] = shadowversebydmod.Scripts.Utils.RunecraftHelper.GetCardsDrawnThisCombat(me);
                _f[13] = shadowversebydmod.Scripts.Utils.RunecraftHelper.GetEarthRiteConsumedThisCombat(me);
                // Spellbound's extra draw is the public result of playing its super-evolved version.
                _f[17] = _phoenixNames?.Count ?? 0;
                _f[15] = me.Creature.GetPowerAmount<shadowversebydmod.Scripts.Powers.SpellboundProfessorSuperPower>();
                _f[16] = me.Creature.GetPowerAmount<shadowversebydmod.Scripts.Powers.CalgeDanthlaEldCrystalsCrystalspawnPower>();
            }
            Emit(null, TokenKind.CombatStat, 0, Zone.Ally, playerTok, 0);
        }
        for (int i = 0; i < pcs.OrbQueue.Orbs.Count; i++)
        {
            var orb = pcs.OrbQueue.Orbs[i];
            Begin(); _f[0] = i; _f[1] = (float)orb.PassiveVal; _f[2] = (float)orb.EvokeVal;
            _f[3] = PassiveTriggers(cs, orb);      // 版本 15：回合结束时被动结算几次（镀金缆线让最前面的球多一次）
            int sourceId = 0;
            if (V30 && orb is AmuletOrbModel amulet && (amulet.DisplaySourceCard ?? amulet.SourceCard) is { } shown)
            {
                sourceId = Vocab.Id(shown);
                _f[4] = shown.CurrentUpgradeLevel;
                _f[5] = shown is ShadowverseCard { IsSuperEvolved: true } ? 1 : 0;
            }
            Emit(orb, TokenKind.Orb, Vocab.Id(orb), Zone.Ally, playerTok, sourceId);
        }
        foreach (var c in pcs.Hand.Cards) AddCard(c, Zone.Hand, inHand: true);
        var draw = pcs.DrawPile.Cards;
        // Exact top positions only when revealed by a witnessed public operation.
        int known = DrawTop.Known(pcs.DrawPile);
        for (int i = 0; i < known; i++)
            AddCard(draw[i], (Zone)((int)Zone.DrawTop1 + Math.Min(i, 2)));
        if (RunePublic) AddSortedDraw(draw, known);
        else
            foreach (var c in draw.Skip(known).OrderBy(Vocab.Model, StringComparer.Ordinal).ThenBy(card => card.CurrentUpgradeLevel))
                AddCard(c, Zone.Draw);
        foreach (var c in pcs.DiscardPile.Cards) AddCard(c, Zone.Discard);
        foreach (var c in pcs.ExhaustPile.Cards) AddCard(c, Zone.Exhaust);
        // 版本 14：打出牌堆里正在结算的牌（选牌、选目标等打到一半的决策时才有；如内存清理、燃烧契约让你选一张消耗的牌）
        foreach (var c in pcs.PlayPile.Cards) AddCard(c, Zone.Play);
    }

    /// <summary>战斗外：玩家生物记录与牌组。</summary>
    void AddOutOfCombat(Player me)
    {
        Begin(); _f[0] = me.Creature.CurrentHp; _f[1] = me.Creature.MaxHp; _f[3] = 1; _f[5] = 1;
        Emit(me.Creature, TokenKind.Creature, Vocab.Id(me.Character), Zone.Ally, -1, 0);
        foreach (var c in me.Deck.Cards) AddCard(c, Zone.Deck);
    }

    int Emit(object? key, TokenKind kind, int id, Zone zone, int owner, int aux)
    {
        int idx = NumTokens;
        TI.Add((int)kind); TI.Add(id); TI.Add((int)zone); TI.Add(owner); TI.Add(aux);
        TF.AddRange(_f);
        if (V27) TF.AddRange(_x);       // 格式 27：每条记录 22 项特征
        if (V29) TF.AddRange(_y);       // 格式 29：每条记录 30 项特征
        if (key != null) _index[key] = idx;
        return idx;
    }

    /// <summary>候选引用的对象 → 记录下标；未编码过的对象补一条“供选择”记录。</summary>
    int Ref(object? o)
    {
        if (o == null) return -1;
        if (_index.TryGetValue(o, out int idx)) return idx;
        switch (o)
        {
            case CardModel c: AddCard(c, Zone.Offer); break;
            case RelicModel r: AddRelic(r, Zone.Offer); break;
            case PotionModel p: AddPotion(p, Zone.Offer, -1); break;
            case Creature c: AddCreature(c, -1, c.CombatState!); break;
            case MapPoint mp:
                Begin(); _f[0] = mp.coord.row; _f[1] = mp.coord.col; _f[3] = 1;
                Emit(mp, TokenKind.MapNode, Vocab.Id(Vocab.MapNode(mp.PointType.ToString())), Zone.None, -1, 0);
                break;
            case EventOption ev: AddEventOption(ev); break;
            case RestSiteOption ro: AddRestOption(ro); break;
            case MerchantCardRemovalEntry: AddOption(o, Vocab.ShopRemoval, 0); break;
            case GoldReward g: AddOption(g, Vocab.Reward(nameof(GoldReward)), 0, g.Amount); break;
            case PotionReward { Potion: { } pot } pr: AddPotion(pot, Zone.Offer, -1); _index[pr] = NumTokens - 1; break;
            case RelicReward { Relic: { } rel } rr: AddRelic(rel, Zone.Offer); _index[rr] = NumTokens - 1; break;
            // 版本 18：卡牌奖励的选项记录放在它所在组的区域，与它亮出来的牌同区（决策记录 210）
            case CardReward cr: AddOption(cr, Vocab.Reward(nameof(CardReward)), 0, zone: RewardZone(Current.Rewards, cr)); break;
            // 格式 29（G34 J3）：特殊卡牌奖励（偷窃跳蚤还回的牌、灯笼钥匙）输出它的牌（供选择区域的卡牌记录），奖励索引到这张牌（同药水、遗物奖励）
            case SpecialCardReward scr when V29 && SpecialCard29(scr) is { } sc:
                if (!_index.ContainsKey(sc)) AddCard(sc, Zone.Offer);
                _index[scr] = _index[sc]; break;
            case Reward r: AddOption(r, Vocab.Reward(r.GetType().Name), 0); break;
            default: AddOption(o, "OBJ:" + o.GetType().Name, 0); break;
        }
        return _index[o];
    }
}
