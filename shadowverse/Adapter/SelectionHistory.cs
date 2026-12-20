using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using shadowversebydmod.Scripts.Cards.CardInterface;
using shadowversebydmod.Scripts.EvoPoint;
using SpireHost.Driver;

namespace SpireAdvisor.Game;

// UI observations only. State is scoped to a player/combat or a particular offered reward.
internal static class SelectionHistory
{
    private const string FusionPrompt = "shadowversebydmod.FusionComponent.selectionScreenPrompt";
    private sealed class Fusions
    {
        internal readonly HashSet<CardModel> Cancelled = new(ReferenceEqualityComparer.Instance);
        internal readonly List<(CardModel Card, Task<IEnumerable<CardModel>> Result)> Pending = new();
        internal int? Signature;
    }
    private static readonly ConditionalWeakTable<PlayerCombatState, Fusions> Battles = new();
    private static readonly ConditionalWeakTable<Reward, object> Offered = new();
    private static readonly ConditionalWeakTable<RewardsSet, object> Maps = new();
    internal static void Proceeded(RewardsSet set) => Maps.GetOrCreateValue(set);
    internal static bool OpenedMap(RewardsSet set) => Maps.TryGetValue(set, out _);
    internal static void Returned(RewardsSet set) => Maps.Remove(set);
    private static readonly ConditionalWeakTable<object, object> CancelledRooms = new();
    internal static bool HasCancelled(object? room) => room != null && CancelledRooms.TryGetValue(room, out _);
    internal static void Cancel(object? room)
    {
        if (room != null) CancelledRooms.GetOrCreateValue(room);
    }

    internal static void Track(SelectionPrompt prompt)
    {
        if (!prompt.HasPrefs || prompt.Prefs.Prompt?.LocEntryKey != FusionPrompt ||
            prompt.ExplicitSource is not CardModel card || prompt.Player.PlayerCombatState is not { } pcs ||
            prompt.Task is not Task<IEnumerable<CardModel>> result) return;
        Battles.GetOrCreateValue(pcs).Pending.Add((card, result));
    }

    internal static void Progress(Player player)
    {
        if (player.PlayerCombatState is { } pcs && Battles.TryGetValue(pcs, out var tracker))
            tracker.Cancelled.Clear();
    }

    // Hand fusion is a two-step action. If the player (or policy) confirms zero
    // materials the engine suppresses just that source until a different action.
    internal static IReadOnlySet<CardModel>? Cancelled(PlayerCombatState pcs)
    {
        if (!Battles.TryGetValue(pcs, out var tracker)) return null;
        var hash = new HashCode();
        hash.Add(pcs.TurnNumber);
        hash.Add(pcs.Energy);
        foreach (var c in pcs.Hand.Cards)
        {
            hash.Add(RuntimeHelpers.GetHashCode(c));
            hash.Add(c.CurrentUpgradeLevel);
            hash.Add(c is ShadowverseCard { IsSuperEvolved: true });
        }
        int signature = hash.ToHashCode();
        if (tracker.Signature != signature) tracker.Cancelled.Clear();
        tracker.Signature = signature;
        foreach (var (card, result) in tracker.Pending)
        {
            if (!result.IsCompletedSuccessfully) continue;
            if (!result.Result.Any()) tracker.Cancelled.Add(card);
            else tracker.Cancelled.Clear();
        }
        tracker.Pending.RemoveAll(p => p.Result.IsCompleted);
        return tracker.Cancelled;
    }

    internal static bool WasOffered(Reward reward) => Offered.TryGetValue(reward, out _);
    internal static void MarkOffered(Reward reward) => Offered.GetOrCreateValue(reward);
}

// EvoPointCmd and DeckSuperEvolution bypass CardSelectCmd. Observe their real tasks
// and candidate sets so the ordinary hand/grid highlighter and Assist can be reused.
public static partial class SelectionCapture
{
    internal static void InstallEvolution(Harmony h)
    {
        var hand = new HarmonyMethod(AccessTools.Method(typeof(SelectionCapture), nameof(AfterEvolution)));
        foreach (string name in new[] { "SelectLocalEvolutionCard", "FromHandForEvolve", "FromHandForSuperEvolve" })
        {
            var target = typeof(EvoPointCmd).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .Single(m => m.Name == name && m.GetParameters().Any(p => p.Name == "candidates"));
            h.Patch(target, postfix: hand);
        }
        Type deck = typeof(EvoPointCmd).Assembly.GetType("shadowversebydmod.Scripts.Utils.DeckSuperEvolution", true)!;
        h.Patch(AccessTools.Method(deck, "Select"),
            postfix: new HarmonyMethod(AccessTools.Method(typeof(SelectionCapture), nameof(AfterDeckEvolution))));
    }

    private static void AfterEvolution(Player player, IReadOnlyList<CardModel> candidates, Task<CardModel?> __result)
    {
        if (__result.IsCompleted || candidates.Count < 2) return;
        AddEvolution(player, candidates, __result, false);
    }

    private static void AfterDeckEvolution(Player owner, Task<CardModel?> __result)
    {
        if (__result.IsCompleted) return;
        var candidates = owner.Deck.Cards.Where(c => c is ShadowverseCard { IsSuperEvolved: false }
            && c.MaxUpgradeLevel > 0 && c.Rarity != CardRarity.Ancient).ToArray();
        AddEvolution(owner, candidates, __result, true);
    }

    private static void AddEvolution(Player player, IReadOnlyList<CardModel> options, Task result, bool deck)
    {
        if (SpireAdvisor.Advisor.ModelManager.For(player.Character) == null) return;
        var entry = deck ? CardSelectEntry.DeckForUpgrade : CardSelectEntry.HandForUpgrade;
        _open.Add(new SelectionPrompt
        {
            Entry = entry, InnerEntry = entry, Kind = deck ? CardSelectKind.DeckUpgrade : CardSelectKind.HandUpgrade,
            Player = player, PileType = deck ? PileType.Deck : PileType.Hand, GivenCards = options,
            ExpectMin = 1, ExpectMax = 1, Task = result, Serial = ++_serial, DirectEvolution = true,
            HasPrefs = true, Prefs = new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(
                new MegaCrit.Sts2.Core.Localization.LocString("gameplay_ui", "CHOOSE_CARD_UPGRADE_HEADER"), 1)
        });
    }
}
