// Sort identical unobserved copies by public token data. No physical draw indices.
using MegaCrit.Sts2.Core.Models;

namespace SpireAdvisor.Forestcraft.Obs;

internal sealed partial class Observation
{
    readonly record struct DrawBlock(CardModel Card, int Row, int Length);

    int CompareDraw(DrawBlock a, DrawBlock b)
    {
        int order = a.Length.CompareTo(b.Length);
        if (order != 0) return order;
        for (int offset = 0; offset < a.Length; offset++)
        {
            int x = a.Row + offset, y = b.Row + offset;
            for (int k = 0; k < TokInts; k++)
            {
                if (k == 3) continue; // Every child belongs to this same card.
                order = TI[x * TokInts + k].CompareTo(TI[y * TokInts + k]);
                if (order != 0) return order;
            }
            for (int k = 0; k < TokFeats29; k++)
            {
                int u = BitConverter.SingleToInt32Bits(TF[x * TokFeats29 + k]);
                int v = BitConverter.SingleToInt32Bits(TF[y * TokFeats29 + k]);
                order = u.CompareTo(v);
                if (order != 0) return order;
            }
        }
        return 0;
    }

    void OrderCopies(List<DrawBlock> group)
    {
        bool ordered = true;
        for (int i = 1; i < group.Count && ordered; i++)
            ordered = CompareDraw(group[i - 1], group[i]) <= 0;
        if (ordered) return;
        int start = group[0].Row, size = NumTokens - start;
        group.Sort(CompareDraw);
        var ints = TI.GetRange(start * TokInts, size * TokInts);
        var values = TF.GetRange(start * TokFeats29, size * TokFeats29);
        int row = start;
        foreach (var g in group)
        {
            int owner = row;
            _index[g.Card] = owner;
            for (int i = 0; i < g.Length; i++, row++)
            {
                int from = g.Row - start + i;
                for (int k = 0; k < TokInts; k++) TI[row * TokInts + k] = ints[from * TokInts + k];
                if (i != 0)
                {
                    if (TI[row * TokInts + 3] != g.Row)
                        throw new InvalidOperationException("Unexpected card attachment in draw pile");
                    TI[row * TokInts + 3] = owner;
                }
                for (int k = 0; k < TokFeats29; k++) TF[row * TokFeats29 + k] = values[from * TokFeats29 + k];
            }
        }
    }

    void AddSortedDraw(IReadOnlyList<CardModel> draw, int known)
    {
        List<DrawBlock>? group = null;
        DrawBlock last = default;
        foreach (var c in draw.Skip(known)
                     .OrderBy(t => Vocab.Model(t), StringComparer.Ordinal).ThenBy(t => t.CurrentUpgradeLevel))
        {
            bool tie = last.Card != null && c.Id == last.Card.Id && c.CurrentUpgradeLevel == last.Card.CurrentUpgradeLevel;
            if (!tie && group is { Count: > 0 })
            {
                OrderCopies(group);
                group.Clear();
            }
            int start = NumTokens;
            AddCard(c, Zone.Draw);
            var current = new DrawBlock(c, start, NumTokens - start);
            if (tie)
            {
                group ??= new();
                if (group.Count == 0) group.Add(last);
                group.Add(current);
            }
            last = current;
        }
        if (group is { Count: > 0 }) OrderCopies(group);
    }

}
