// Adapted from AlphaDefect-Public v0.115.0 (MIT). See LICENSE.AlphaDefect.txt.
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace SpireAdvisor.Forestcraft.Obs;

internal sealed record SelectInfo(string? PromptTable, string? PromptKey, string Method,
    EnchantmentModel? Enchantment, AbstractModel? Source = null, int? EnergyBudget = null)
{
    internal shadowversebydmod.Scripts.Cards.CardCraft.Elfin.SaplingSteward? Sapling { get; init; }
    internal Intent33 Intent { get; init; }
    internal int Amount { get; init; }
    internal bool Removal { get; init; }
    internal bool UpgradeAfter { get; init; }
    internal bool ReturnLater { get; init; }
}
internal sealed record PendingCardChoice(IReadOnlyList<CardModel> Options, int Min, int Max, bool Cancelable, SelectInfo? Info);

internal sealed class FrameContext(RunState run)
{
    internal RunState Run { get; } = run;
    internal int CombatsWon, CardRewardsRemaining;
    internal PendingCardChoice? Selecting;
    internal IReadOnlyList<int> SelectedIndices = [];
    internal CrystalSphereMinigame? Sphere;
    internal RewardsSet? Rewards;
    internal PotionModel? Potion;

    // CardModel.UpdateDynamicVarPreview writes UI values, including a hovered target.
    // Preserve the caller's exact values even on a failed encode or a cache hit.
    private readonly Dictionary<DynamicVar, (decimal Preview, decimal Enchanted)> _original =
        new(ReferenceEqualityComparer.Instance);
    internal void Preserve(CardModel card)
    {
        foreach (var v in card.DynamicVars.Values) _original.TryAdd(v, (v.PreviewValue, v.EnchantedValue));
    }
    internal void RestorePreviews()
    {
        foreach (var (v, value) in _original)
        {
            v.PreviewValue = value.Preview;
            v.EnchantedValue = value.Enchanted;
        }
        _original.Clear();
    }
}

internal sealed partial class Observation
{
    // Direct reflection only. No runtime code generation or dynamic assembly resolution.
    static object? GetF(FieldInfo f, object o) => f.GetValue(o);
    static object? GetP(PropertyInfo p, object o) => p.GetValue(o);

    internal static (int actual, int nominal, int extra) RestHealInfo(Player p)
    {
        var cr = p.Creature;
        int nominal = (int)HealRestSiteOption.GetHealAmount(p);
        int actual = Math.Clamp(nominal, 0, Math.Max(0, cr.MaxHp - cr.CurrentHp));
        int extra = 0;
        foreach (var m in p.RunState.IterateHookListeners(null))
        {
            int n = m.ModifyExtraRestSiteHealText(p, Array.Empty<MegaCrit.Sts2.Core.Localization.LocString>()).Count;
            if (n > 0 && m.ModifyRestSiteHealAmount(cr, 100m) == 100m) extra += n;
        }
        return (actual, nominal, extra);
    }
}

internal static class RunSessionMap
{
    public static IEnumerable<MapPoint> Travelable(RunState s)
    {
        var map = s.Map;
        if (s.VisitedMapCoords.Count == 0) return new[] { map.StartingMapPoint };
        MapCoord last = s.VisitedMapCoords[^1];
        if (map.SecondBossMapPoint != null && last == map.BossMapPoint.coord) return new[] { map.SecondBossMapPoint };
        if (last.row == map.GetRowCount() - 1) return new[] { map.BossMapPoint };
        var point = map.GetPoint(last);
        return point == null ? new[] { map.StartingMapPoint } : MapTravel.GetTravelablePointsFrom(s, point);
    }
}
