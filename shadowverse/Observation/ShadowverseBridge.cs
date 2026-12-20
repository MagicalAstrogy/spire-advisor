// Adapted from AlphaDefect-Public v0.115.0 (MIT). See LICENSE.AlphaDefect.txt.
using System.Reflection;
using System.Text;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MinionLib.Action;
using MinionLib.Component;
using MinionLib.Component.Interfaces;
using MinionLib.RightClick;
using MinionLib.RightClick.Easy;
using shadowversebydmod.Scripts.Capabilities.Common;
using shadowversebydmod.Scripts.CardArchetypes;
using shadowversebydmod.Scripts.Cards.CardInterface;
using shadowversebydmod.Scripts.Characters;
using shadowversebydmod.Scripts.Components.Accelerates;
using shadowversebydmod.Scripts.Components.Common;
using shadowversebydmod.Scripts.Components.Crystallizes;
using shadowversebydmod.Scripts.Components.Enhances;
using shadowversebydmod.Scripts.Components.Fusion;
using shadowversebydmod.Scripts.EvoPoint;
using shadowversebydmod.Scripts.Orbs.Amulets;
using shadowversebydmod.Scripts.Orbs.Amulets.Behavior;
using shadowversebydmod.Scripts.Powers;
using shadowversebydmod.Scripts.Settings;
using shadowversebydmod.Scripts.Utils;

namespace SpireAdvisor.Forestcraft.Obs;

/// <summary>Read-only subset of the format-30 Shadowverse action and state bridge.</summary>
internal static partial class ShadowverseBridge
{
    static readonly MethodInfo? CmdNormalEvolveCandidates = AccessTools.Method(
        typeof(EvoPointCmd), "GetNormalEvolveCandidates", new[] { typeof(Player), typeof(bool) });

    static readonly MethodInfo? CmdSuperEvolveCandidates = AccessTools.Method(
        typeof(EvoPointCmd), "GetSuperEvolveCandidates", new[] { typeof(Player) });

    static readonly MethodInfo? EnhanceResolveActiveCost = AccessTools.Method(
        typeof(Enhance), "ResolveActiveCost", new[] { typeof(CardModel) });

    static readonly Type? CrestPowerIface = typeof(ShadowverseCard).Assembly.GetType("shadowversebydmod.Scripts.Crest.CrestPowerInterface")
        ?? typeof(ShadowverseCard).Assembly.GetTypes().FirstOrDefault(t => t.IsInterface && t.Name.Contains("CrestPower"));

    static readonly Type? ActionThresholdType = typeof(ActionModel).Assembly.GetType("MinionLib.Action.CreatureActionQueueThreshold");
    static readonly MethodInfo? ActionThresholdIsExhausted = ActionThresholdType != null
        ? AccessTools.Method(ActionThresholdType, "IsExhausted", new[] { typeof(ActionModel) })
        : null;
    static readonly MethodInfo? GodwoodResolveEffective = AccessTools.Method(typeof(GodwoodStaffPower), "ResolveEffectiveInstance", new[] { typeof(Creature) });
    static readonly FieldInfo ClickTriggers = AccessTools.Field(typeof(CompositeAmuletBehavior), "_clickTriggers");
    static readonly FieldInfo ResidentPolicy = AccessTools.Field(typeof(NacreheimAmuletBehavior), "_policy");
    static readonly FieldInfo PolicyReserved = AccessTools.Field(typeof(ClickPolicy), "_reservedThisTurn");
    static readonly FieldInfo PolicyQuotaKey = AccessTools.Field(typeof(ClickPolicy), "_ownerQuotaKey");
    static readonly FieldInfo PolicyLimit = AccessTools.Field(typeof(ClickPolicy), "_ownerLimit");
    static readonly MethodInfo AmuletProgress = AccessTools.Method(typeof(HavencraftAmuletHelper), "GetProgress");

    public static int GetMaxHandSize(Player player) => STS2RitsuLib.Combat.HandSize.MaxHandSizeCalculator.Calculate(player);

    public static string ArchetypeKey(string poolEntry, string archetypeId) => $"ARCHETYPE:{poolEntry}.{archetypeId}";

    /// <summary>超进化预览副本（同升级预览，克隆后调用 ApplySuperEvolvePreviewState，不触发副作用）。</summary>
    public static CardModel? SuperEvolvedCopy(CardModel c)
    {
        try
        {
            if (c is not ShadowverseCard { IsSuperEvolved: false }) return null;
            var copy = (ShadowverseCard)c.ClonePreservingMutability();
            if (Vocab.IsRune && c.CombatState != null)
                copy.UpgradePreviewType = CardUpgradePreviewType.Combat;
            // The deck selection screen temporarily raises the upgrade cap.
            // Match the mod's own NUpgradePreview hook when evaluating this
            // particular copy. The selection and actual source are untouched.
            using var scope = Vocab.IsRune && shadowversebydmod.Scripts.Hooks.SuperEvolvePreviewContext.IsActiveFor(c)
                ? shadowversebydmod.Scripts.Hooks.SuperEvolvePreviewContext.BeginPreview(c)
                : null;
            copy.ApplySuperEvolvePreviewState();
            return copy;
        }
        catch { return null; }
    }

    // Act powers share several implementations of per-turn counters. Read their
    // backing state only; all reservations and effect execution belong to OnClick.
    const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static int RemainingActs(AbstractActPower power)
    {
        var type = power.GetType();
        if (type.GetField("_activationPending", InstanceFields)?.GetValue(power) is true) return 0;
        var counter = type.GetField("_remainingActivationsThisTurn", InstanceFields)
            ?? type.GetField("_remainingActivations", InstanceFields)
            ?? type.GetField("hasTriggered", InstanceFields)
            ?? type.GetField("<TurnActivateCount>k__BackingField", InstanceFields)
            ?? type.GetField("<RemainingActivationsThisTurn>k__BackingField", InstanceFields);
        int pending = (int?)type.GetField("_pendingActivations", InstanceFields)?.GetValue(power) ?? 0;
        return ((int?)counter?.GetValue(power) ?? int.MaxValue) - pending;
    }

    static readonly MethodInfo ShinraOptions = AccessTools.Method(typeof(ShinraAllSeeingSixInscriptionsPower), "HasAvailableActOption");
    static readonly Func<CardModel, bool> CanEnhance = AccessTools.Method(typeof(InstituteOfTruthPower), "CanEnhance").CreateDelegate<Func<CardModel, bool>>();

    static bool CanActivate(AbstractActPower power, Player player, PlayerCombatState pcs)
    {
        if (RemainingActs(power) <= 0) return false;
        return power switch
        {
            VesselSealPower => power.Amount > 0 && pcs.Energy >= 3,
            ShadowcryptMemorialPower or WastelandOfDestructionPower or ArtifactCatapultPower or FanOfOtohimePower => pcs.Energy >= 1,
            RaioEliminationManifestPower => pcs.Energy >= 2,
            EncroachedWorldPower => false, // requires a living teammate in another player slot
            CastleOfEntwiningPower or LairOfUsurpationPower => power.Amount > 0,
            EarthSigilPower => power.Amount > 0 && pcs.Hand.Cards.Count > 0 && player.Creature.GetPower<EarthSigilPower>() == power,
            GodwoodStaffPower => ReferenceEquals(GodwoodResolveEffective!.Invoke(null, [power.Owner]), power) && pcs.DiscardPile.Cards.Count > 0,
            LambentCairnPower => power.Amount > 0 && pcs.Hand.Cards.Any(BaseCombatStatBonusCapability.CanApply),
            InstituteOfTruthPower => pcs.Hand.Cards.Any(CanEnhance),
            ShinraAllSeeingSixInscriptionsPower => (bool)ShinraOptions.Invoke(power, null)!,
            _ => true
        };
    }

    static bool safeIsLocalValid(EvoPointViewModel vm, bool isSuper)
    {
        try { return vm.IsLocalValid(isSuper); }
        catch { return false; }
    }

    static bool CanClickAmulet(AmuletOrbModel orb, Player me)
    {
        if (orb.SourceCard == null || !ReferenceEquals(orb.Owner, me) || !me.Creature.IsAlive
            || me.Creature.CombatState is not { CurrentSide: CombatSide.Player } combat
            || !CombatManager.Instance.IsInProgress || CombatManager.Instance.PlayerActionsDisabled
            || me.PlayerCombatState?.Phase != PlayerTurnPhase.Play) return false;
        IEnumerable<ClickPolicy> policies;
        if (orb.Behavior is CompositeAmuletBehavior composite)
            policies = ((IReadOnlyList<AmuletClickTrigger>)ClickTriggers.GetValue(composite)!).Select(t => t.Policy);
        else if (orb.Behavior is NacreheimAmuletBehavior resident && resident.Count > 0 && !orb.State.HasTriggered
            && ReferenceEquals(orb.SourceCard.Owner, me) && EvidenceHelper.CanSpend(me, 1))
            policies = [(ClickPolicy)ResidentPolicy.GetValue(resident)!];
        else return false;

        int count = 0, extraNeeded = 0;
        foreach (var policy in policies)
        {
            if (!policy.CanPay(me)) return false;
            int limit = ((Func<Player, int>?)PolicyLimit.GetValue(policy))?.Invoke(me) ?? policy.UsesPerTurn;
            int used = PolicyQuotaKey.GetValue(policy) is string key ? OwnerTurnQuota.GetUsed(me, key) : 0;
            if (limit > 0 && used + (int)PolicyReserved.GetValue(policy)! >= limit) extraNeeded++;
            count++;
        }
        if (extraNeeded == 0) return count > 0;
        // The public extra-act getter syncs the turn (and writes counters).
        // A stale ledger means zero available extra uses in the current turn.
        var progress = AmuletProgress.Invoke(null, [me, false]);
        if (progress == null) return false;
        var type = progress.GetType();
        return Equals(type.GetProperty("ActRoundNumber")!.GetValue(progress), combat.RoundNumber)
            && Equals(type.GetProperty("ActSide")!.GetValue(progress), combat.CurrentSide)
            && (int)type.GetProperty("ExtraActsRemainingThisTurn")!.GetValue(progress)! >= extraNeeded;
    }

    public static IReadOnlyList<string> ActiveArchetypeKeys(RunState s, Player me)
    {
        try
        {
            var pool = me.Character.CardPool;
            if (!CardArchetypeCatalog.IsManagedPool(pool)) return Array.Empty<string>();
            var ids = ShadowverseBydRunSettings.GetSelectedArchetypeIds(s, me);
            var res = new List<string>(ids.Count);
            foreach (string id in ids) res.Add(ArchetypeKey(pool.Id.Entry, id));
            return res;
        }
        catch { return Array.Empty<string>(); }
    }

    /// <summary>提取玩家当前的进化点、超进化点、本回合剩余进化次数、连击数、友方随从与护符/纹章计数。</summary>
    public static bool TryGetCombatStats(ICombatState cs, Player me, out float ep, out float sep, out float evoUses,
        out float combo, out float allies, out float allyHp, out float amulets, out float crests)
    {
        ep = sep = evoUses = combo = allies = allyHp = amulets = crests = 0;
        try
        {
            bool isSv = me.Character.GetType().Assembly == typeof(ShadowverseCard).Assembly || EvoPointState.Instance != null;
            if (!isSv) return false;
            if (EvoPointState.Instance is { } st)
            {
                ep = st.GetRemainingEvo(me.NetId);
                sep = st.GetRemainingSuperEvo(me.NetId);
                evoUses = st.GetRemainingUsesThisTurn(me.NetId);
            }
            combo = me.Creature.GetPower<ComboPower>()?.Amount ?? 0;
            foreach (var c in cs.Creatures)
                if (!c.IsPlayer && c.Side == me.Creature.Side && c.IsAlive)
                {
                    allies++;
                    allyHp += c.CurrentHp + c.Block;
                }
            if (me.PlayerCombatState is { } pcs)
                amulets = pcs.OrbQueue.Orbs.OfType<AmuletOrbModel>().Count();
            if (CrestPowerIface != null)
                crests = me.Creature.Powers.Count(p => CrestPowerIface.IsInstanceOfType(p));
            return true;
        }
        catch { return false; }
    }

    /// <summary>提取单张卡牌上的 Shadowverse 组件动态状态（超进化、激奏、结晶、爆能、融合、连击）。</summary>
    public static IEnumerable<(string Key, float F0, float F2, float F4, float F5, float F6)> GetCardModStates(CardModel c, bool inHand)
    {
        if (Vocab.IsRune && c is ShadowverseCard && c.DynamicVars.ContainsKey(ShadowverseCard.SpellboostVar))
            yield return ("CARDMOD:SPELLBOOST", c.DynamicVars[ShadowverseCard.SpellboostVar].IntValue,
                c.DynamicVars.ContainsKey("SpellboostThreshold") ? c.DynamicVars["SpellboostThreshold"].IntValue : 0, 0, 0, 0);
        if (c is ShadowverseCard { IsSuperEvolved: true } sv)
            yield return ("CARDMOD:SUPER_EVOLVED", 1f, 0f, sv.CombatBonusDamage, sv.CombatBonusBlock, 0f);
        if (c is not IComponentsCardModel icm) yield break;
        bool hasEnhance = false;
        foreach (var comp in icm.Components)
        {
            if (comp is Enhance) hasEnhance = true;
            switch (comp)
            {
                case Accelerate { IsActive: true } acc:
                    yield return ("CARDMOD:ACCELERATE_ACTIVE", acc.Cost, 0f, 0f, 0f, 1f);
                    break;
                case Crystallize crys when crys.IsActive || crys.IsResolving:
                    yield return ("CARDMOD:CRYSTALLIZE_ACTIVE", crys.Cost, 0f, 0f, 0f, 1f);
                    break;
                case FusionComponent fus when fus.FusedCount > 0 || fus.HasFusedThisTurn:
                    yield return ("CARDMOD:FUSED", fus.FusedCount, fus.MaxCardsToFuse, 0f, 0f, fus.HasFusedThisTurn ? 1f : 0f);
                    break;
                case Combo { HasThreshold: true } cb when inHand:
                    yield return ("CARDMOD:COMBO_ACTIVE", cb.Value, cb.CurrentAmount, 0f, 0f, cb.CheckCombo() ? 1f : 0f);
                    break;
            }
        }
        // ResolveActiveCost temporarily suppresses enhance and recomputes the full
        // energy cost. No component can contribute when this card has no Enhance.
        if (inHand && EnhanceResolveActiveCost != null && (Vocab.IsRune || hasEnhance))
        {
            int? activeEnhance = null;
            try { activeEnhance = EnhanceResolveActiveCost.Invoke(null, new object[] { c }) as int?; } catch { }
            if (activeEnhance is { } ec)
                yield return ("CARDMOD:ENHANCE_ACTIVE", ec, 0f, 0f, 0f, 1f);
        }
    }
}
