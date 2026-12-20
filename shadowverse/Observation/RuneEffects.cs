// Runecraft v35 public card features. See LICENSE.SpireNet.txt.
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using shadowversebydmod.Scripts.Cards.CardInterface;
using shadowversebydmod.Scripts.Cards.CardPool;
using shadowversebydmod.Scripts.Components.Enhances;
using shadowversebydmod.Scripts.Components.Fusion;
using shadowversebydmod.Scripts.Utils;
using Rune = shadowversebydmod.Scripts.Cards.CardCraft.Runecraft;
using Token = shadowversebydmod.Scripts.Cards.CardCraft.Token;
using Haven = shadowversebydmod.Scripts.Cards.CardCraft.Havencraft;
using Sword = shadowversebydmod.Scripts.Cards.CardCraft.Swordcraft;
using Forest = shadowversebydmod.Scripts.Cards.CardCraft.Elfin;

namespace SpireAdvisor.Forestcraft.Obs;

internal sealed partial class Observation
{
    static int SpellboostCount(CardModel card) => card.DynamicVars[ShadowverseCard.SpellboostVar].IntValue;
    static int IceThreshold(CardModel card, Creature? target) =>
        (int)((CalculatedVar)card.DynamicVars[Rune.AbsoluteZeroblade.CalcThresholdVar]).Calculate(target);

    // Use the remaining card columns only for these models. 26 is reserved for
    // Calge, 28 for Grea and 29 for Madcap on their respective rows.
    void PublicRuneCard(CardModel c, CardModel? from)
    {
        if (c is not ShadowverseCard sv) return;
        switch (c)
        {
            case Rune.AbsoluteZeroblade:
                _f[8] = IceThreshold(c, null);
                break;
            case Rune.SephieDepravedConvict:
                _y[4] = c.DynamicVars[Rune.SephieDepravedConvict.DamageIncreaseVar].IntValue;
                _y[6] = c.DynamicVars[Rune.SephieDepravedConvict.FusionThresholdVar].IntValue;
                _y[7] = c.DynamicVars[Rune.SephieDepravedConvict.VolunteerPlayThresholdVar].IntValue;
                break;
            case Rune.VolunteerTestSubject:
                _y[4] = c.DynamicVars[Rune.VolunteerTestSubject.BonusDamageThresholdVar].IntValue;
                _y[6] = c.DynamicVars.Cards.IntValue;
                break;
            case Rune.GuildAssembly:
                _y[4] = c.DynamicVars.Dexterity.IntValue;
                _y[6] = sv.IsSuperEvolved ? 3 : c.CurrentUpgradeLevel;
                break;
            case Rune.RaioOmenOfTruth:
                _y[4] = c.DynamicVars.Dexterity.IntValue;
                break;
            case Rune.MadcapConjuration:
                _y[4] = c.DynamicVars.Cards.IntValue;
                _y[6] = c.DynamicVars["WeakPower"].IntValue;
                // Vulnerable and Weak use the same printed amount on this model.
                // Leave the third overflow slot to MadcapReady.
                break;
            case Haven.AcademyHijinks:
                _y[4] = c.DynamicVars["TemporaryHealthPower"].IntValue;
                break;
            case Rune.GreaMysterianDragoness grea when from != null:
                _y[6] = grea.WasUpgradedBeforeSuper && grea.IsUpgraded ? 1 : 0;
                break;
        }
        if (from == null || c.Owner?.PlayerCombatState is not { } pcs) return;
        // A preview is a clone outside the hand, hence its own cost hook is
        // absent. Apply only public effects of the original card in this hand.
        if (c is Rune.PhyleneCleansingRevenant or Forest.CuriosityAbounds)
            _f[0] = Math.Max(0, _f[0] + CostAll(from) - from.EnergyCost.GetWithModifiers(CostModifiers.Local));
        if (c is Rune.AnneGreaRoyalDuo or Rune.DevotedResearcher or Rune.BewitchingEldCrystals
            or Rune.YukishimaMasterBiographer)
        {
            if (sv.GetComponent<Enhance>() is { } enhance && _f[0] < enhance.Cost && enhance.Cost <= pcs.Energy)
                _f[0] = enhance.Cost;
        }
        if (c is Rune.WamdusWaterPersonified or Rune.CagliostroGeniusAlchemist)
        {
            // AwaitableUpgradeExtensions applies this after upgrading in hand.
            // Never decrement the actual instance or a deck preview.
            _f[10] = 1;
            if (c is Rune.CagliostroGeniusAlchemist)
            {
                _f[7] = Math.Max(0, _f[7] - 1);
                _f[8] = Math.Max(0, _f[8] - 1);
            }
        }
    }

    // Extend the existing SPELLBOOST attachment. Raw boosts stay in 0, the
    // native explicit threshold stays in 2. No extra row or vocabulary ID.
    void SpellboostDetails(CardModel c, bool handUpgrade)
    {
        int n = (int)_f[0];
        switch (c)
        {
            case Rune.WamdusWaterPersonified:
                _f[7] = c.DynamicVars["StrengthCount"].IntValue;
                _f[8] = c.DynamicVars["DexterityCount"].IntValue;
                _f[9] = Math.Max(0, c.DynamicVars[SkyBoundVariable.Key].IntValue - (handUpgrade ? 1 : 0));
                _f[10] = _f[9] == 0 ? 1 : 0;
                break;
            case Rune.TetraLadicaForestBffs:
                _f[11] = c.DynamicVars[Rune.TetraLadicaForestBffs.DeltaCannonSpellboostRemainingVar].IntValue;
                _f[12] = c.DynamicVars[Rune.TetraLadicaForestBffs.SendEmPackingSpellboostRemainingVar].IntValue;
                _f[13] = n >= 12 ? 2 : n >= 6 ? 1 : 0;
                break;
            case Rune.RunieResoluteDiviner:
                _f[11] = Math.Max(0, 3 - n);
                _f[12] = Math.Max(0, 6 - n);
                _f[13] = Math.Clamp(n / 3, 0, 4);
                _f[14] = Math.Max(0, 9 - n);
                _f[15] = Math.Max(0, 12 - n);
                break;
            case Rune.AbsoluteZeroblade:
                _f[11] = IceThreshold(c, null);
                _f[12] = c.DynamicVars.CalculationExtra.IntValue;
                break;
            case Rune.EdictOfTruth edict:
                _f[11] = edict.IsSuperEvolved ? 0 : Math.Max(0, _f[2] - n);
                _f[13] = _f[11] == 0 ? 1 : 0;
                _f[14] = c.DynamicVars.Energy.IntValue;
                break;
            case Rune.GhiosSparklingPrism ghios:
                _f[11] = Math.Max(0, 1 - n);
                _f[12] = ghios.IsSuperEvolved ? 0 : Math.Max(0, 12 - n);
                _f[13] = n == 0 ? 0 : _f[12] == 0 ? 2 : 1;
                break;
            case Rune.Eir or Rune.AmethystsNaptime or Rune.SorceryInSolidarity or Rune.HomeworkTime:
                _f[11] = Math.Max(0, 5 - n);
                _f[13] = n >= 5 ? 1 : 0;
                if (c is Rune.AmethystsNaptime) _f[14] = c.DynamicVars.Energy.IntValue;
                if (c is Rune.Eir) _f[15] = n / 2;
                break;
            case Sword.SliceOfDomesticity:
                _f[11] = Math.Max(0, c.DynamicVars[Sword.SliceOfDomesticity.RequiredSpellboostsVar].IntValue - n);
                _f[13] = _f[11] == 0 ? 1 : 0;
                break;
            case Rune.DimensionClimb:
                _f[14] = c.DynamicVars["BlurPower"].IntValue;
                _f[15] = c.DynamicVars["ShadowStepPower"].IntValue;
                break;
            case Rune.RosyCourtMagician:
                _f[14] = c.DynamicVars.Cards.IntValue;
                break;
        }
    }

    // Keep 13 as the gross number entering the hand. For effects which
    // also remove cards, 18 shows how many other cards leave and 19 is the
    // resulting hand delta excluding the played card. On turn-ending
    // cards 19 identifies a forced end (-1) or bonus turn (+1) instead.
    void RuneHandDelta(CardModel c, PlayerCombatState pcs, float gross)
    {
        int leaving;
        switch (c)
        {
            case Rune.MadcapConjuration or Rune.DariaDimensionalWitch:
                leaving = OthersInHand(pcs, c);
                break;
            case Rune.KoshikariNoRokumeidenMana mana:
                leaving = mana.IsSuperEvolved || OthersInHand(pcs,c) > 0 ? 1 : 0;
                break;
            case Rune.MysterianWisdom or Rune.StoryOfALifetime:
                leaving = Math.Min(1, OthersInHand(pcs,c));
                break;
            case Rune.DimensionClimb:
                _cy[5] = 1;
                return;
            case Sword.NahtVinceForceAndOrder when !c.IsUpgraded:
                _cy[5] = -1;
                return;
            default: return;
        }
        _cy[4] = leaving;
        _cy[5] = gross - leaving;
    }

    static bool RuneCraftCard(CardModel x) => x.Pool is RunecraftCardPool ||
        x is ISplitCraftFrameCard hybrid && hybrid.SplitFrameCrafts.Contains(FrameCraft.Runecraft);

    static bool IsManaFuel(CardModel x) => x.Type is CardType.Status or CardType.Curse;
    static bool GreaTarget(CardModel x) => x is Rune.GreaMysterianDragoness
        or Rune.AnneGreaMysterianDuo or Token.GreasEmber or Token.GreasInferno;
    static bool IsCheapRuneSpell(CardModel x) => x.Type == CardType.Skill && !x.EnergyCost.CostsX
        && x.EnergyCost.Canonical is >= 0 and <= 1 && RuneCraftCard(x);

    static int SuperPlays(ShadowverseCard sv, int plays) =>
        !sv.IsSuperEvolved ? 0 : sv.Enchantment is shadowversebydmod.Scripts.Enchants.UndyingLove
            ? plays : Math.Min(plays, 1);

    // Gross cards entering hand. The common path applies draw prevention,
    // empty pile and hand size limits. Count only known sets and multiplicities.
    static bool RuneHandEffects(ShadowverseCard c, PlayerCombatState pcs, int hand, int plays,
                                ref float draw, ref float gen)
    {
        switch (c)
        {
            case Rune.ConjureTwosome or Rune.GingerDisastrousWord:
                gen += c.DynamicVars.Cards.IntValue * plays - (c.IsSuperEvolved ? plays - SuperPlays(c, plays) : 0);
                break;
            case Rune.MaiserNeighborhoodHero:
                gen += (1 + c.DynamicVars.Cards.IntValue) * plays;
                break;
            case Rune.CagliostroGeniusAlchemist or Rune.DemonicCall or Rune.RaioOmenOfTruth:
                gen += plays;
                break;
            case Rune.IsabelleIntrepidMage:
                gen += plays + SuperPlays(c, plays);
                break;
            case Rune.EmmylouWitchOfWonder:
                gen += plays + 2 * SuperPlays(c, plays);
                break;
            case Rune.KuonFivefoldMaster:
                gen += SuperPlays(c, plays);
                break;
            case Rune.VincentThePeacekeeper:
                gen += 3 * SuperPlays(c, plays);
                break;
            case Rune.BergentRejectedArtes:
                gen += c.IsSuperEvolved ? Math.Max(0, 10-hand) : c.IsUpgraded ? 2*plays : 0;
                break;
            case Rune.AnneMysterianProdigy:
                gen += plays;
                if (!pcs.Hand.Cards.Any(GreaTarget) &&
                    pcs.AllPiles.Any(p => p.Type != PileType.Play && p.Cards.Any(GreaTarget))) gen++;
                break;
            case Rune.OwenKnightOfMysteria:
                bool Eligible(CardModel x) =>
                    x.Id != c.Id && x.Type == CardType.Attack && MysteriaCard(x);
                int drawCount = pcs.DrawPile.Cards.Count(Eligible);
                int moved = Math.Min(plays, drawCount);
                if (c.IsSuperEvolved && drawCount == 0)
                    moved = Math.Min(SuperPlays(c, plays), pcs.DiscardPile.Cards.Count(Eligible));
                gen += moved;
                break;
            case Rune.MideloSeekerOfTruths midelo:
                int picks = c.DynamicVars.Cards.IntValue +
                    (midelo.GetComponent<DelegatedFusion>()?.FusedCardIds.Count > 0 ? 1 : 0);
                int available = pcs.DrawPile.Cards.Count(RuneCraftCard) +
                    (c.IsSuperEvolved ? pcs.ExhaustPile.Cards.Count(RuneCraftCard) : 0);
                gen += Math.Min(plays * picks, available);
                break;
            case Rune.GhiosSparklingPrism:
                // Only one play can be predicted exactly when duplicates are
                // randomly distributed across the three eligible piles.
                if (SpellboostCount(c) > 0)
                    gen += Math.Min(SpellboostCount(c), pcs.DrawPile.Cards.Concat(pcs.DiscardPile.Cards)
                        .Concat(pcs.ExhaustPile.Cards).Where(IsCheapRuneSpell).Select(x => x.Id).Distinct().Count());
                break;
            case Rune.TetraLadicaForestBffs:
                gen += (SpellboostCount(c) >= 12 ? 2 : SpellboostCount(c) >= 6 ? 1 : 0) * plays;
                break;
            case Rune.RunieResoluteDiviner:
                // At 12 the new copies are immediately auto-played.
                if (SpellboostCount(c) is >= 9 and < 12) gen += 3 * plays;
                break;
            case Rune.SorceryInSolidarity:
                // Even if the skill's identity would affect the refund,
                // never look at which of the unknown cards is drawn first.
                gen += Math.Min(plays, pcs.DrawPile.Cards.Count(x => x.Type == CardType.Skill)
                    + pcs.DiscardPile.Cards.Count(x => x.Type == CardType.Skill));
                break;
            case Rune.KoshikariNoRokumeidenMana:
                if (c.IsSuperEvolved) gen++;
                if (c.IsUpgraded && (hand > 0 || c.IsSuperEvolved || pcs.ExhaustPile.Cards.Count > 0)) gen++;
                if ((hand > 0 || c.IsSuperEvolved) && !pcs.Hand.Cards.Any(IsManaFuel)) draw++;
                break;
            default: return false;
        }
        return true;
    }

    Rune.KoshikariNoRokumeidenMana? ManaSelection(Choice ch, Player me) =>
        ch.Kind == ActionKind.SelectCard && _sel?.Max == 1 && ch.A is CardModel { Pile.Type: PileType.Hand }
        ? me.PlayerCombatState!.PlayPile.Cards.LastOrDefault() as Rune.KoshikariNoRokumeidenMana : null;

    Rune.WamdusWaterPersonified? WamdusSelection(Choice ch, Player me) =>
        ch.Kind == ActionKind.SelectCard && _sel?.Max == 1 && ch.A is Token.WamdusOptionAoe or Token.WamdusOptionBuffer
        ? me.PlayerCombatState!.PlayPile.Cards.LastOrDefault() as Rune.WamdusWaterPersonified : null;

    // Several cards attack without a visible DamageVar or attack only after
    // making a choice. Use the native damage and HP-loss hooks for each target.
    bool PublicRuneDamage(Choice ch, Player me, ref float peak, ref float hits, ref float total,
                          ref float kills, ref List<Creature>? dead, Dictionary<Creature, float>? loss)
    {
        CardModel card;
        Creature? first = null;
        int plays = 1;
        if (ch.Kind == ActionKind.PlayCard && ch.A is CardModel original)
        {
            switch (original)
            {
                case Rune.AbsoluteZeroblade when ch.B is Creature victim:
                    // Threshold eligibility is known. A revive or death guard
                    // can still prevent the kill, so do not mark it as certain.
                    _cy[4] = HavencraftExecuteHelper.GetExecuteThreshold(victim, IceThreshold(original, victim), me.Creature);
                    _cy[5] = victim.CurrentHp <= _cy[4] ? 1 : 0;
                    return true;
                case Rune.StaffOfWhirlwinds when ch.B is Creature:
                    first = (Creature)ch.B;
                    break;
                case Rune.KoshikariNoRokumeidenMana mana:
                    var hand = me.PlayerCombatState!.Hand.Cards;
                    if (mana.IsSuperEvolved || !hand.Any(x => x != mana)
                        || hand.Any(x => x != mana && !IsManaFuel(x))) return true;
                    break;
                case Rune.EmmylouWitchOfWonder when original.IsUpgraded: break;
                case Rune.YukishimaMasterBiographer y when y.IsEnhanced(): break;
                default: return false;
            }
            card = original;
            plays = PlayCount(card, first);
        }
        else if (ch.A is Token.WamdusOptionAoe && WamdusSelection(ch, me) is { } wamdus) card = wamdus;
        else if (ManaSelection(ch, me) is { } mana && IsManaFuel((CardModel)ch.A!)) card = mana;
        else return false;

        var cs = me.Creature.CombatState!;
        var pcs = me.PlayerCombatState!;
        var sv = (ShadowverseCard)card;
        int boosted = SuperPlays(sv, plays);
        int golems = 0, space = 0, drawn = 0;
        if (card is Rune.EmmylouWitchOfWonder)
        {
            golems = pcs.Hand.Cards.Count(x => x is ShadowverseCard s && s.HasRace(CardRace.Golem));
            space = Math.Max(0, MaxHandSize(me) - OthersInHand(pcs, card));
        }
        if (card is Rune.YukishimaMasterBiographer) drawn = RunecraftHelper.GetCardsDrawnThisCombat(me);
        foreach (var foe in Hittable(cs))
        {
            if (!foe.IsAlive) continue;
            var seq = new List<Hit>(plays * 2);
            for (int i = 0; i < plays; i++)
            {
                void Strike(decimal amount, ValueProp props)
                {
                    float d = HitDmg(cs, foe, me.Creature, amount, props, card);
                    seq.Add(new Hit(d, true, props, me.Creature, card));
                }
                switch (card)
                {
                    case Rune.StaffOfWhirlwinds:
                        if (ReferenceEquals(foe, first)) Strike(card.DynamicVars.Damage.BaseValue, ValueProp.Move);
                        decimal area = card.DynamicVars[Rune.StaffOfWhirlwinds.AreaDamageVar].BaseValue;
                        Strike(area - (sv.IsSuperEvolved && i >= boosted ? 4 : 0), ValueProp.Move);
                        break;
                    case Rune.EmmylouWitchOfWonder:
                        int count = golems + Math.Min(space, i+1 + 2*Math.Min(boosted,i+1));
                        if (count > 0) Strike(count * card.DynamicVars["DamageMultiplier"].IntValue, ValueProp.Move);
                        break;
                    case Rune.YukishimaMasterBiographer:
                        if (drawn > 0) Strike(drawn, ValueProp.Unpowered);
                        break;
                    case Rune.WamdusWaterPersonified:
                        Strike(card.DynamicVars.CalculatedDamage.Calculate(foe), card.DynamicVars.CalculatedDamage.Props);
                        break;
                    case Rune.KoshikariNoRokumeidenMana:
                        Strike(card.DynamicVars.Damage.BaseValue, ValueProp.Move);
                        break;
                }
            }
            if (seq.Count == 0) continue;
            foreach (var hit in seq)
            {
                peak = Math.Max(peak, hit.Dmg);
                total += hit.Dmg;
            }
            hits = Math.Max(hits, seq.Count / plays);
            float lost = SeqHpLoss(foe, seq);
            if (loss != null) loss[foe] = lost;
            if (lost >= foe.CurrentHp) (dead ??= new()).Add(foe);
        }
        kills = dead?.Count ?? 0;
        return true;
    }
}
