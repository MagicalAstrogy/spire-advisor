using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MinionLib.Action;
using MinionLib.Component.Interfaces;
using MinionLib.RightClick;
using MinionLib.RightClick.Easy;
using shadowversebydmod.Scripts.EvoPoint;
using shadowversebydmod.Scripts.Components.Fusion;
using shadowversebydmod.Scripts.Orbs.Amulets;
using shadowversebydmod.Scripts.Powers;
using SpireAdvisor.Forestcraft.Obs;
using SpireAdvisor.Game;
using SpireHost.Driver;
using Decision = SpireHost.Driver.Decision;

namespace SpireAdvisor.Decisions;

internal static class ActionLabels
{
    private static string T(string zh, string en) => Labels.Chinese ? zh : en;
    private static string Title(LocString title, AbstractModel model)
    {
        try { return title.GetFormattedText(); }
        catch { return model.Id.Entry; }
    }

    private static string CreatureLabel(CombatContext info, Creature c)
    {
        if (c.IsPlayer) return T("自己", "self");
        var same = info.Creatures.Where(x => x.Side == c.Side && x.Name == c.Name).ToList();
        return same.Count < 2 ? c.Name : $"{c.Name} #{same.IndexOf(c) + 1}";
    }

    internal static string For(Decision d, int i)
    {
        var a = d.Actions[i];
        if (a.Payload is not CombatOption entry || d.Context is not CombatContext info)
            return Labels.Of(d, i);
        var ch = entry.Choice;
        string card = ch.A is CardModel c ? $"[{a.Source.Index + 1}] {Labels.Card(c)}" : "";
        string target = ch.B is Creature t ? " → " + CreatureLabel(info, t) : "";
        return ch.Kind switch
        {
            ActionKind.PlayCard => T("打出 ", "Play ") + card + target,
            ActionKind.EvolveCard => T("进化 ", "Evolve ") + card,
            ActionKind.SuperEvolveCard => T("超进化 ", "Super-evolve ") + card,
            ActionKind.FuseCard => (ch.A is IComponentsCardModel cm && cm.Components.OfType<FusionComponent>().Any()
                ? T("右键融合 ", "Fuse (right click) ") : T("右键手牌 ", "Right-click ")) + card,
            ActionKind.ClickAmulet => T("启动护符 ", "Activate amulet ") + $"[{entry.OrbSlot + 1}] " +
                (ch.B is CardModel source ? Labels.Card(source) : ((AmuletOrbModel)ch.A!).Id.Entry),
            ActionKind.RightClickRelic when ch.A is RelicModel relic => T("右键遗物 ", "Right-click relic ") + Title(relic.Title, relic),
            ActionKind.RightClickPotion when ch.A is PotionModel potion => T("右键药水 ", "Right-click potion ") + Title(potion.Title, potion),
            ActionKind.RightClickPower when ch.A is Creature actor && entry.Power is { } power =>
                (entry.Activate ? T("发动 ", "Activate ") : T("右键 ", "Right-click ")) +
                CreatureLabel(info, actor) + " · " + Title(power.Title, power) + target,
            _ => Labels.Of(d, i)
        };
    }
}

internal static class ShadowActions
{
    private static readonly MethodInfo? Evolve = AccessTools.Method(typeof(EvoPointViewModel),
        "TryEvolveTarget", [typeof(bool), typeof(CardModel)]);
    private static readonly MethodInfo? Enqueue =
        typeof(ActionModel).Assembly.GetType("MinionLib.Action.CreatureActionQueueService") is { } service
            ? AccessTools.Method(service, "TryEnqueue", [typeof(ActionModel), typeof(Creature)]) : null;

    // Use the mod's own reservations, targeting, synchronization and cost checks. Called
    // on the main thread only after re-scanning the displayed decision.
    internal static bool TryPerform(CombatOption entry)
    {
        var run = RunManager.Instance.DebugOnlyGetState();
        if (run == null || run.Players.Count != 1 || !CombatManager.Instance.IsInProgress ||
            CombatManager.Instance.PlayerActionsDisabled) return false;
        var me = run.Players[0];
        if (SpireAdvisor.Advisor.ModelManager.For(me.Character) == null ||
            me.PlayerCombatState is not { Phase: PlayerTurnPhase.Play } pcs) return false;
        var choice = entry.Choice;
        bool RightClick(AbstractModel model)
        {
            var ctx = new RightClickContext(me, model);
            return model is IEasyRightClickableModel rc && rc.CanHandleRightClickLocal(ctx) &&
                RightClickDispatcher.TryDispatch(ctx);
        }

        switch (choice.Kind)
        {
            case ActionKind.FuseCard when choice.A is CardModel card && pcs.Hand.Cards.Contains(card):
                return RightClick(card);
            case ActionKind.EvolveCard or ActionKind.SuperEvolveCard when choice.A is CardModel card:
                return EvoPointViewModel.Instance is { } vm && pcs.Hand.Cards.Contains(card) &&
                    Evolve?.Invoke(vm, [choice.Kind == ActionKind.SuperEvolveCard, card]) is true;
            case ActionKind.ClickAmulet when choice.A is AmuletOrbModel orb && pcs.OrbQueue.Orbs.Contains(orb):
                return Observe(orb.OnClick(me));
            case ActionKind.RightClickRelic when choice.A is RelicModel relic && me.Relics.Contains(relic):
                return RightClick(relic);
            case ActionKind.RightClickPotion when choice.A is PotionModel potion && me.Potions.Contains(potion):
                return RightClick(potion);
            case ActionKind.RightClickPower when entry.Power is { } power && choice.A is Creature actor &&
                actor.IsAlive && actor.Powers.Contains(power):
                if (!entry.Activate) return RightClick(power);
                if (power is ActionModel action)
                    return Enqueue?.Invoke(null, [action, choice.B as Creature]) is true;
                if (power is AbstractActPower act && actor.Player == me &&
                    NCombatRoom.Instance?.GetCreatureNode(actor) is { } node && GodotObject.IsInstanceValid(node))
                    return Observe(act.OnClick(node));
                break;
        }
        return false;
    }

    // A click can await an inner card selection. Release the outer assist immediately,
    // while surfacing late failures to the main-thread driver.
    private static bool Observe(Task operation)
    {
        if (operation.IsCompleted) operation.GetAwaiter().GetResult();
        else _ = Finish(operation);
        return true;
    }

    private static async Task Finish(Task operation)
    {
        try { await operation; }
        catch (Exception e)
        {
            Log.Warn($"Shadowverse action failed: {e.GetBaseException().Message}");
            Assist.Failed++;
        }
    }
}
