// Adapted from AlphaDefect-Public v0.115.0 RunSession and ShadowverseBridge (MIT).
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MinionLib.Action;
using MinionLib.RightClick;
using MinionLib.RightClick.Easy;
using MinionLib.Targeting;
using shadowversebydmod.Scripts.EvoPoint;
using shadowversebydmod.Scripts.Orbs.Amulets;
using shadowversebydmod.Scripts.Powers;
using SpireAdvisor.Forestcraft.Obs;
using SpireHost.Driver;
using SpireHost.Driver.Combat;
using UiDecision = SpireHost.Driver.Decision;

namespace SpireAdvisor.Decisions
{
    internal sealed record CombatOption(Choice Choice, PowerModel? Power = null, bool Activate = false, int OrbSlot = -1);

    internal static class CombatDecision
    {
        internal static NotReady Enumerate(CombatManager cm, RunManager rm, Player me, CombatContext info, UiDecision ui)
        {
            var ready = CombatReadiness.Engine(cm, rm, out var state);
            if (ready != NotReady.Ready) return ready;
            if (state == null) return NotReady.NoCombat;
            ready = CombatReadiness.Seat(cm, rm, me, true);
            if (ready != NotReady.Ready) return ready;
            Build(me, state, info, ui, rm.IsPotionUseLocked);
            return NotReady.Ready;
        }

        internal static void Build(Player me, CombatState state, CombatContext info, UiDecision ui, bool potionsLocked)
        {
            info.State = state;
            info.Creatures.Clear();
            info.Creatures.AddRange(state._allies);
            info.Creatures.AddRange(state._enemies);
            info.AllyCount = state._allies.Count;
            var pcs = me.PlayerCombatState!;
            var targets = new List<Creature?> { null };
            targets.AddRange(state.Creatures.Where(c => c.IsAlive && !BossPanelReads.IsInactiveMysterianBody(c)));
            IEnumerable<Creature?> Targets(TargetType type) =>
                CustomTargetTypeManager.TryGetCustomTargetType(type, out var custom, false) && !custom.IsSingleTarget
                    ? [null] : targets;
            GameRef CreatureRef(Creature? c) => c == null ? GameRef.None : GameRef.OfCreature(c, info.Creatures.IndexOf(c));

            // Aux stores the training-engine order across the advisor's own canonical sort.
            void Offer(CombatOption option)
            {
                var ch = option.Choice;
                var verb = ch.Kind switch
                {
                    ActionKind.PlayCard or ActionKind.EvolveCard or ActionKind.SuperEvolveCard or ActionKind.FuseCard => Verb.PlayCard,
                    ActionKind.UsePotion or ActionKind.RightClickPotion => Verb.UsePotion,
                    ActionKind.EndTurn => Verb.EndTurn,
                    _ => Verb.ChooseOption
                };
                var source = ch.A switch
                {
                    CardModel c => GameRef.OfCard(c, Index(pcs.Hand.Cards, c)),
                    Creature c => CreatureRef(c),
                    PotionModel p => GameRef.OfPotionSlot(me, Index(me.PotionSlots, p)),
                    RelicModel r => GameRef.OfTreasureRelic(r, Index(me.Relics, r)),
                    _ => GameRef.None
                };
                // LegalAction normalizes RefKind.None. Keep the orb ordinal with its payload.
                if (ch.A is AmuletOrbModel orb) option = option with { OrbSlot = Index(pcs.OrbQueue.Orbs, orb) };
                ui.Add(verb, 0, source, CreatureRef(ch.B as Creature), ui.Actions.Count, payload: option);
            }

            foreach (var card in pcs.Hand.Cards)
            {
                if (!card.CanPlay(out _, out _)) continue;
                foreach (var t in Targets(card.TargetType))
                    if (card.CanPlayTargeting(t)) Offer(new(new(ActionKind.PlayCard, card, t)));
            }
            if (!potionsLocked && me.CanUseOrRemovePotions && me.Creature.IsAlive)
                foreach (var p in me.Potions)
                {
                    if (p.IsQueued || p.HasBeenRemovedFromState || !p.PassesCustomUsabilityCheck ||
                        p.Usage is not (PotionUsage.CombatOnly or PotionUsage.AnyTime)) continue;
                    foreach (var t in Targets(p.TargetType))
                        if (p.IsValidTarget(t)) Offer(new(new(ActionKind.UsePotion, p, t)));
                }
            ShadowverseBridge.OfferActions(me, pcs, state, potionsLocked, Offer);
            Offer(new(new(ActionKind.EndTurn)));
        }

        private static int Index<T>(IReadOnlyList<T> list, T item)
        {
            for (int i = 0; i < list.Count; i++) if (ReferenceEquals(list[i], item)) return i;
            return -1;
        }
    }
}

namespace SpireAdvisor.Forestcraft.Obs
{
    using SpireAdvisor.Decisions;

    internal static partial class ShadowverseBridge
    {
        // Only eligibility checks. No right-click dispatch, energy reservations or action queues.
        internal static void OfferActions(Player me, PlayerCombatState pcs, ICombatState state, bool potionsLocked,
            Action<CombatOption> offer)
        {
            bool CanClick(AbstractModel model)
            {
                try
                {
                    return model is IEasyRightClickableModel rc &&
                        rc.CanHandleRightClickLocal(new RightClickContext(me, model));
                }
                catch { return false; }
            }

            var cancelled = Game.SelectionHistory.Cancelled(pcs);
            foreach (var c in pcs.Hand.Cards)
                if (cancelled?.Contains(c) != true && CanClick(c)) offer(new(new(ActionKind.FuseCard, c)));
            if (EvoPointViewModel.Instance is { } vm)
            {
                if (safeIsLocalValid(vm, false) &&
                    CmdNormalEvolveCandidates?.Invoke(null, [me, vm.LocalRemainingEvo <= 0]) is IReadOnlyList<CardModel> normal)
                    foreach (var c in normal) offer(new(new(ActionKind.EvolveCard, c)));
                if (safeIsLocalValid(vm, true) &&
                    CmdSuperEvolveCandidates?.Invoke(null, [me]) is IReadOnlyList<CardModel> supers)
                    foreach (var c in supers) offer(new(new(ActionKind.SuperEvolveCard, c)));
            }

            foreach (var orb in pcs.OrbQueue.Orbs.OfType<AmuletOrbModel>())
                if (CanClickAmulet(orb, me)) offer(new(new(ActionKind.ClickAmulet, orb, orb.DisplaySourceCard ?? orb.SourceCard)));
            foreach (var r in me.Relics)
                if (CanClick(r)) offer(new(new(ActionKind.RightClickRelic, r)));
            foreach (var actor in state.Creatures.Where(c => c.IsAlive))
            {
                foreach (var pw in actor.Powers)
                {
                    void PowerAction(bool activate, Creature? target = null)
                    {
                        var ordinal = actor.Powers.TakeWhile(p => !ReferenceEquals(p, pw)).Count(p => p.Id == pw.Id);
                        offer(new(new(ActionKind.RightClickPower, actor, target, Vocab.Model(pw),
                            pw.Amount, ordinal, actor.CombatId ?? 0), pw, activate));
                    }
                    if (CanClick(pw)) PowerAction(false);
                    if (pw is ActionModel act && (actor.Player == me || actor.PetOwner == me) && actor.CombatId != null &&
                        ActionThresholdIsExhausted?.Invoke(null, [act]) is not true && act.CanAct(state))
                    {
                        if (act.TargetType == TargetType.None) PowerAction(true);
                        else
                        {
                            var valid = act.GetValidTargets(state).Where(c => c.Side == actor.Side || c.IsHittable);
                            if (act.TargetType.IsSingleTarget())
                                foreach (var target in valid) PowerAction(true, target);
                            else if (valid.Any()) PowerAction(true);
                        }
                    }
                    if (pw is AbstractActPower actPw && actor.Player == me && actor.CombatId != null &&
                        CombatManager.Instance.IsInProgress && !CombatManager.Instance.PlayerActionsDisabled &&
                        CanActivate(actPw, me, pcs)) PowerAction(true);
                }
            }
            if (!potionsLocked)
                foreach (var p in me.Potions)
                    if (!p.IsQueued && CanClick(p)) offer(new(new(ActionKind.RightClickPotion, p)));
        }
    }
}
