using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using SpireAdvisor.Decisions;
using SpireAdvisor.Forestcraft.Obs;
using SpireAdvisor.Forestcraft.Policy;
using SpireAdvisor.Game;
using SpireHost.Driver;
using Decision = SpireHost.Driver.Decision;
using Kind = SpireHost.Driver.DecisionKind;
using R3Kind = SpireAdvisor.Forestcraft.Obs.DecisionKind;
using R3Decision = SpireAdvisor.Forestcraft.Obs.Decision;
using Zone = SpireAdvisor.Forestcraft.Obs.Zone;

namespace SpireAdvisor.Advisor;

internal sealed record LiveDecision(Kind Kind, int[] SourceIndices, LegalAction[] Actions, string[] Labels, Frame? Frame,
    CardSelectBuilder? Selection, CardModel[] Picked, string Context)
{
    internal bool Matches(LiveDecision? old)
    {
        if (old == null || old.Kind != Kind || Context != old.Context || old.Actions.Length != Actions.Length ||
            !ReferenceEquals(Selection, old.Selection) || !Labels.AsSpan().SequenceEqual(old.Labels) ||
            (Frame == null ? old.Frame != null : old.Frame == null || !Frame.SameAs(old.Frame))) return false;
        for (int i = 0; i < Actions.Length; i++)
        {
            var a = Actions[i];
            var b = old.Actions[i];
            if (LegalAction.Compare(a, b) != 0 || !ReferenceEquals(a.Source.Object, b.Source.Object) ||
                !ReferenceEquals(a.Target.Object, b.Target.Object) || !Equals(a.Payload, b.Payload)) return false;
        }
        return true;
    }
}

/// <summary>Translate a SpireAdvisor scan to AlphaDefect IDs. Keep a UI reference per candidate.
/// Both backends use public v30 frames with distinct vocabulary and preview rules.</summary>
public sealed class FrameSource
{
    public FrameSource ClassProvider => this;

    private static readonly HashSet<string> FreeRelics = LoadRelics();

    private static HashSet<string> LoadRelics()
    {
        using var file = typeof(FrameSource).Assembly.GetManifestResourceStream("Forestcraft.relics.txt")
            ?? throw new InvalidDataException("Missing Forestcraft relic list");
        using var reader = new StreamReader(file);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(x => !x.StartsWith('#')).ToHashSet(StringComparer.Ordinal);
    }

    // The Forestcraft evaluation engine handles gold and its curated no-downside relics before
    // calling the policy. Show these as UI steps, never claim a network prediction.
    private static int PriorityStep(ScanResult scan)
    {
        if (scan.UiOnly) return scan.AutoIndex;
        var d = scan.Decision;
        if (d.Kind == Kind.Reward)
        {
            int gold = d.Actions.FindIndex(a => a.Source.Object is GoldReward);
            if (gold >= 0) return gold;
            return d.Actions.FindIndex(a => a.Source.Object is RelicReward { ParentRewardSet: null, Relic: { } relic }
                && FreeRelics.Contains(relic.Id.Entry));
        }
        if (d.Context is TreasureContext { Relics.Count: 1 } treasure &&
            !BranchMap.ChestOffer(d.Episode.Run) && FreeRelics.Contains(treasure.Relics[0].Id.Entry))
            return d.Actions.FindIndex(a => a.Source.Kind == RefKind.TreasureRelic);
        return -1;
    }

    // Preserve each displayed instance through scoring. Merging by the old card class
    // here would lose probability mass and ignore differences in Shadowverse components.
    public void CanonicalClasses(RunContext ctx, IReadOnlyList<CardModel> raw, PileType pile,
        int seat, bool unpowered, List<CardModel> representatives, List<int> counts)
    {
        foreach (var card in raw) { representatives.Add(card); counts.Add(1); }
    }

    internal static LiveDecision? Capture(ScanResult scan, ModelProfile? profile = null)
    {
        var ui = scan.Decision;
        var run = ui.Episode.Run;
        if (run.Players.Count != 1 || scan.MapPeek || ui.Kind == Kind.Confirm) return null;
        var actual = ModelManager.For(run.Players[0].Character);
        if (actual == null || (profile != null && profile != actual)) return null;
        using var vocabulary = Vocab.Use(actual);
        var me = run.Players[0];
        using var guard = PreviewCloneGuard.Enter(ui);
        var context = new FrameContext(run) { CombatsWon = (int)ui.Episode.Counters.CombatsWon, Rewards = scan.ParentRewards };
        var kind = ui.Kind switch
        {
            Kind.Combat => R3Kind.Combat, Kind.CardSelect => R3Kind.CardSelect,
            Kind.CardReward => R3Kind.CardReward, Kind.Reward => R3Kind.Rewards,
            Kind.Map => R3Kind.Map, Kind.Shop => R3Kind.Shop, Kind.Event => R3Kind.Event,
            Kind.Treasure => R3Kind.Treasure, Kind.Rest => R3Kind.RestSite,
            Kind.Bundle => R3Kind.Bundle, Kind.Crystal => R3Kind.Minigame, _ => R3Kind.Stuck
        };
        if (kind == R3Kind.Stuck) return null;
        var selection = ui.Context as CardSelectContext;
        var d = new R3Decision(kind) { Selected = selection?.Picked.Count ?? 0 };
        var rows = new List<(int Index, Choice? Choice)>();
        int immediate = scan.UiOnly || actual.AutoRewards ? PriorityStep(scan) : -1;
        if (immediate >= 0)
        {
            rows.Add((immediate, null));
        }
        else
        {
            bool canDiscard = PopulateContext(ui, d, context, me, scan.Selection);
            for (int i = 0; i < ui.Actions.Count; i++)
            {
                var ch = Translate(ui, ui.Actions[i], context, me, canDiscard);
                if (ch != null) rows.Add((i, ch));
            }
            // Training enumerates hand first, then potions, SV actions and EndTurn.
            // Outside combat the regular choices precede potion extras.
            if (ui.Kind == Kind.Crystal)
                rows = rows.OrderBy(row => row.Choice!.F0).ThenBy(row => row.Choice!.F1).ThenBy(row => row.Choice!.F2).ToList();
            else rows = rows.OrderBy(row => ui.Kind == Kind.Combat ? ui.Actions[row.Index].Aux :
                Order(row.Choice!.Kind)).ToList();
        }

        if (rows.Count == 0) return null;
        Frame? frame = null;
        if (rows.Count > 1)
        {
            foreach (var row in rows)
            {
                var choice = row.Choice!;
                if (choice.A is CardModel c)
                {
                    if (choice.Kind == ActionKind.SuperEvolveCard) choice = choice with { B = ShadowverseBridge.SuperEvolvedCopy(c) };
                    else if (choice.Kind == ActionKind.EvolveCard || (choice.Kind == ActionKind.SelectCard &&
                        context.Selecting?.Info?.Method.Contains("ForUpgrade", StringComparison.Ordinal) == true))
                        choice = choice with { B = Observation.UpgradedCopy(c) };
                    else if (choice.Kind == ActionKind.SelectCard)
                        choice = choice with { B = actual == ModelProfile.Rune
                            ? Observation.RuneSelectionPreview(context, c)
                            : Selection33.Preview(c, context.Selecting?.Info, run) };
                }
                d.Choices.Add(choice);
            }
            frame = Observation.Build(context, d);
            if (frame.Actions != rows.Count) throw new InvalidDataException("Lost v30 candidate mapping");
        }
        string title = Labels.Kind(ui.Kind);
        if (ui.Kind == Kind.Combat && me.PlayerCombatState is { } pcs)
            title += Labels.Chinese ? $" · 第 {pcs.TurnNumber} 回合 · 能量 {pcs.Energy}" : $" · Turn {pcs.TurnNumber} · {pcs.Energy} energy";
        if (selection != null) title += $" · {selection.Picked.Count}/{selection.MaxSelect}";
        return new(ui.Kind, rows.Select(r => r.Index).ToArray(), rows.Select(r => ui.Actions[r.Index]).ToArray(),
            rows.Select(r => ActionLabels.For(ui, r.Index)).ToArray(), frame,
            scan.Selection, selection?.Picked.ToArray() ?? [], title);
    }

    private static int Order(ActionKind kind) => kind switch
    {
        ActionKind.DiscardPotion => 3, ActionKind.UsePotion => 2,
        ActionKind.Leave or ActionKind.CardRewardAlt or ActionKind.SkipRelic => 1, _ => 0
    };

    private static bool PopulateContext(Decision ui, R3Decision d, FrameContext ctx, Player me, CardSelectBuilder? builder)
    {
        switch (ui.Context)
        {
            case CardSelectContext sel:
                string method = sel.Entry switch
                {
                    CardSelectEntry.CombatPileFiltered => "FromCombatPile",
                    CardSelectEntry.DeckForEnchantmentCards or CardSelectEntry.DeckForEnchantmentFiltered => "FromDeckForEnchantment",
                    _ => "From" + sel.Entry
                };
                var involved = builder?.Prompt.ChoiceContext?.LastInvolvedModel;
                int? budget = sel.PromptKey == "shadowversebydmod.RunecraftSelectExhaustPile.selectionScreenPrompt"
                    && involved?.GetType().Name == "JewelDressUp" ? me.PlayerCombatState?.Energy : null;
                // HeadlessFixes captures SelectInfo only on commands with CardSelectorPrefs.
                // FromHandForUpgrade and the mod's direct evolution picker have none.
                var info = builder?.Prompt.DirectEvolution == true || sel.Entry == CardSelectEntry.HandForUpgrade ? null :
                    new SelectInfo(sel.PromptTable, sel.PromptKey, method, sel.Enchantment, builder?.Prompt.ExplicitSource, budget);
                ctx.Potion = involved as PotionModel;
                if (!Vocab.IsRune)
                {
                    var prompt = builder?.Prompt;
                    if (info != null)
                        info = info with
                        {
                            Sapling = method == "FromSimpleGrid" &&
                                sel.PromptKey == "shadowversebydmod.AbysscraftDestroy.selectionScreenPrompt"
                                ? involved as shadowversebydmod.Scripts.Cards.CardCraft.Elfin.SaplingSteward : null,
                            Removal = sel.Entry == CardSelectEntry.DeckForRemoval,
                            Amount = prompt?.EnchantmentAmount ?? 0,
                            Method = prompt?.InnerEntry == CardSelectEntry.DeckGeneric ? "FromDeckGeneric" : method
                        };
                    info = Selection33.Describe(sel.Options, info, ctx.Run, ctx.Potion, prompt?.Pickup);
                }
                ctx.Selecting = new(sel.Options, sel.MinSelect, sel.MaxSelect,
                    builder?.Prompt.DirectEvolution != true && (sel.Prefs?.Cancelable ?? sel.Cancelable), info);
                ctx.SelectedIndices = sel.PickedOrdinals;
                break;
            case RewardContext reward:
                ctx.Rewards = reward.Set;
                foreach (var card in reward.Set.Rewards.OfType<CardReward>())
                    if (!card.SuccessfullySelected && !SelectionHistory.WasOffered(card)) ShowCards(ctx, d, reward.Set, card);
                if (!me.HasOpenPotionSlots)
                    foreach (var p in reward.Set.Rewards.OfType<PotionReward>())
                        if (p.Potion != null && !p.SuccessfullySelected) d.Shown.Add((p, Zone.Offer, 0));
                return !me.HasOpenPotionSlots && reward.Set.Rewards.Any(r => r is PotionReward && !r.SuccessfullySelected);
            case CardRewardContext active:
                var set = ctx.Rewards;
                if (set == null || !set.Rewards.Contains(active.Reward)) break;
                SelectionHistory.MarkOffered(active.Reward);
                foreach (var r in set.Rewards)
                {
                    if (r.SuccessfullySelected || SelectionHistory.WasOffered(r)) continue;
                    d.Shown.Add((r, Zone.Offer, 0));
                    if (r is CardReward other) ShowCards(ctx, d, set, other);
                }
                break;
            case ShopContext shop:
                bool canDiscard = false;
                foreach (var e in shop.Inventory.AllEntries)
                {
                    if (!e.IsStocked || e is MerchantCardRemovalEntry { Used: true }) continue;
                    if (!e.EnoughGold) d.Locked.Add((Product(e), e.Cost));
                    if (!shop.FakeMerchant && !me.HasOpenPotionSlots && e is MerchantPotionEntry { Model: { } p })
                    {
                        d.Shown.Add((p, Zone.Offer, e.Cost));
                        canDiscard |= e.EnoughGold;
                    }
                }
                return canDiscard;
            case BundleContext bundles:
                for (int i = 0; i < bundles.Bundles.Count; i++)
                    foreach (var c in bundles.Bundles[i]) d.Shown.Add((c, i == 0 ? Zone.Pack1 : Zone.Pack2, 0));
                break;
            case CrystalContext crystal:
                ctx.Sphere = crystal.Minigame;
                break;
        }
        return false;
    }

    private static void ShowCards(FrameContext ctx, R3Decision d, RewardsSet set, CardReward reward)
    {
        ctx.CardRewardsRemaining++;
        var zone = Observation.RewardZone(set, reward);
        foreach (var card in reward.Cards) d.Shown.Add((card, zone, 0));
    }

    private static object Product(MerchantEntry entry) => entry switch
    {
        MerchantCardEntry { CreationResult: { } card } => card.Card,
        MerchantRelicEntry { Model: { } r } => r,
        MerchantPotionEntry { Model: { } p } => p,
        _ => entry
    };

    private static object? HoverObject(EventOption option)
    {
        if (option.HoverTips == null) return null;
        foreach (var tip in option.HoverTips)
        {
            object? model = tip is CardHoverTip card ? card.Card : tip is HoverTip ht ? ht.CanonicalModel : null;
            if (model is CardModel or PotionModel || (model is RelicModel r && r.Id != option.Relic?.Id))
                return model;
        }
        return null;
    }

    private static Choice? Translate(Decision ui, LegalAction a, FrameContext ctx, Player me, bool canDiscard)
    {
        if (a.Payload is CombatOption combat) return combat.Choice;
        GameRef src = a.Source;
        switch (a.Verb)
        {
            case Verb.UsePotion:
            case Verb.DiscardPotion:
                if (a.Verb == Verb.DiscardPotion && !canDiscard) return null;
                if (ui.Context is TreasureContext { Finished: true } or EventContext { Finished: true } || ui.SubKind == (int)TreasurePhase.Chest && ui.Kind == Kind.Treasure)
                    return null;
                return new(a.Verb == Verb.UsePotion ? ActionKind.UsePotion : ActionKind.DiscardPotion, me.PotionSlots[src.Index]);
            case Verb.Travel: return new(ActionKind.MapMove, src.MapPoint);
            case Verb.Proceed: return new(ActionKind.Leave);
            case Verb.OpenChest: return new(ActionKind.Leave); // sole UI step
            case Verb.ConfirmSelection: return new(ActionKind.ConfirmSelection);
            case Verb.Skip when ui.Kind == Kind.CardSelect: return new(ActionKind.ConfirmSelection);
            case Verb.Skip when ui.Kind == Kind.Treasure: return new(ActionKind.SkipRelic);
            case Verb.Skip: return new(ActionKind.Leave);
            case Verb.Cancel:
                if (ctx.SelectedIndices.Count > 0 || ctx.Selecting?.Info?.Method == "FromDeckForUpgrade" ||
                    SelectionHistory.HasCancelled(ctx.Run.CurrentRoom)) return null;
                return new(ActionKind.Leave);
            case Verb.SelectCard:
                if (ctx.Selecting?.Info?.EnergyBudget is int budget &&
                    Math.Max(0, src.Card.EnergyCost.GetResolved()) > budget - ctx.SelectedIndices.Sum(i =>
                        Math.Max(0, ctx.Selecting.Options[i].EnergyCost.GetResolved()))) return null;
                return new(ActionKind.SelectCard, src.Card);
            case Verb.PickOfferCard: return new(ActionKind.PickCardReward, src.Card);
            case Verb.CrystalClick:
                var cell = (CrystalSphereCell)src.Object!;
                return new(ActionKind.MinigameCell, F0: cell.X, F1: cell.Y,
                    F2: a.Aux == (int)CrystalSphereMinigame.CrystalSphereToolType.Big ? 1 : 0);
            case Verb.ChooseOption:
                switch (src.Kind)
                {
                    case RefKind.EventOption:
                        if (src.EventOption.TextKey == "TRIAL.pages.REJECT.options.DOUBLE_DOWN") return null;
                        if (!Vocab.IsRune && ctx.Run.AscensionLevel == 10 && BranchMap.OnKingRoute(ctx.Run) &&
                            ctx.Run.CurrentRoom is MegaCrit.Sts2.Core.Rooms.EventRoom room &&
                            room.CanonicalEvent.GetType().FullName == "shadowversebydmod.Scripts.TheWorld.RiftOfPageZeroEvent" &&
                            src.EventOption.TextKey.EndsWith(".pages.INITIAL.options.ENTER_SANDBOX", StringComparison.Ordinal))
                            return null;
                        return new(ActionKind.EventOption, src.EventOption, HoverObject(src.EventOption));
                    case RefKind.RestOption:
                        if (src.RestOption is HealRestSiteOption && ui.Context is RestContext rc &&
                            rc.Options.Any(r => r is SmithRestSiteOption && r.IsEnabled) &&
                            Observation.RestHealInfo(me) is { actual: 0, extra: 0 }) return null;
                        return new(ActionKind.RestOption, src.RestOption);
                    case RefKind.Reward:
                        if (SelectionHistory.WasOffered(src.Reward)) return null;
                        if (src.Reward is PotionReward && !me.HasOpenPotionSlots) return null;
                        return new(ActionKind.TakeReward, src.Reward);
                    case RefKind.CardRewardAlt: return new(ActionKind.CardRewardAlt, Key: Vocab.Alt(src.CardRewardAlt.OptionId));
                    case RefKind.ShopEntry:
                        if (src.ShopEntry is MerchantCardRemovalEntry { Used: true } ||
                            src.ShopEntry is MerchantPotionEntry && !me.HasOpenPotionSlots) return null;
                        return new(ActionKind.Buy, Product(src.ShopEntry), F0: src.ShopEntry.Cost);
                    case RefKind.TreasureRelic: return new(ActionKind.PickRelic, src.Relic);
                    case RefKind.Bundle: return new(ActionKind.PickBundle, ((IReadOnlyList<CardModel>)src.Object!).FirstOrDefault(), F0: src.Index);
                }
                break;
        }
        throw new InvalidDataException($"Unhandled v30 action {ui.Kind}/{a.Verb}/{src.Kind}");
    }
}
