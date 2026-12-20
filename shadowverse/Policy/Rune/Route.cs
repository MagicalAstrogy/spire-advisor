using static SpireAdvisor.Forestcraft.Policy.RuneTables;

namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RuneMacro
{
    private static readonly double[][] DefaultPlan = [[3.8, 7.4, .75, 4.1, 2.9], [2.8, 6.8, 1, 4.8, 3.2], [1.9, 4.5, 2.6, 5, 4.1]];
    private static readonly double[][] Gather = [[5.3, 6.5, .5, 4.7, 1.9], [4.6, 6.6, .9, 5.7, 2.4], [3.4, 3.7, 2.2, 5.7, 3.7]];
    private static readonly double[][] Balanced = [[3, 1.7, 1.3, 4.6, 3.1], [1.8, 1.9, 1.9, 4.6, 3.6], [.8, .2, 2.5, 4.4, 4.2]];
    private static readonly double[][] Stores = [[3.1, 1.2, 1, 6.8, 2.4], [2.5, 1.1, 1.4, 6.1, 3.4], [1.5, .4, 2.2, 5.9, 4.2]];
    private int Anchor => Paid + D(SEPHIE);
    private bool Ready => Anchor + Free >= 2 || Anchor > 0 && Count(SCHOLAR, GUILD, BREW) > 0;

    // Dynamic programming over the public map. Keep one best suffix for each
    // possible number of stores so repeated visits receive the correct cost.
    private void Route()
    {
        var moves = Verb(15).ToDictionary(f.Source);
        if (moves.Count < 2)
        {
            foreach (int i in moves.Values) score[i] = 0;
            return;
        }
        var plan = !Ready && Anchor == 0 ? Balanced : !Ready && act == 0 ? Gather : DefaultPlan;
        if (act == 2 && (!Ready || hp < 44) && !Has("PANTOGRAPH") && !Has("LIZARD_TAIL")) plan = gold >= 165 ? Stores : Balanced;
        if (Has("PAELS_WING") || Has("DRIFTWOOD")) plan = Gather;
        var weights = plan[Math.Clamp(act, 0, 2)];
        double common = weights[0], hard = weights[1], unknown = weights[2], store = weights[3], fire = weights[4];
        int near = moves.Keys.Min(j => (int)f.Token(j)[0]);
        bool food = ItineraryRestock.Any(Has);
        int savings = Has(Seal) ? 100 : 0, income = Has("ECTOPLASM") ? 0 : savings != 0 ? 5 : 11;
        double discount = Has("MEMBERSHIP_CARD") ? 1.67 : 1;
        if (Has("PRAYER_WHEEL")) common += 1.9;
        if (Has("BLACK_STAR")) hard += 3;
        if (Has("PUMPKIN_CANDLE")) fire += 1.4;
        if (!Ready) { common += act != 2 ? 1.25 : .45; hard -= 2.6; }
        if (Anchor + Free == 0 && act == 0) common += 1.8;
        if (Ready && (food || Has("SHURIKEN") || Has("KUNAI") || Has("BRILLIANT_SCARF"))) hard += 1.5;
        if (Has("PANTOGRAPH") && missing <= 22) fire -= .5;
        Dictionary<(int, int), Dictionary<int, double>> best = new();
        var route = Tokens.Where(j => f.Kind(j) == 8 && (f.Token(j)[3] > 0 || f.Token(j)[5] > 0))
            .OrderByDescending(j => f.Token(j)[0]).ThenByDescending(j => f.Token(j)[1]).ThenByDescending(j => j);
        int handled = 0;
        foreach (int j in route)
        {
            var x = f.Token(j);
            int row = (int)x[0], col = (int)x[1], distance = Math.Max(0, row - near);
            double cash = (gold + distance * income - savings) * discount;
            bool now = moves.TryGetValue(j, out int i);
            double v = 0;
            int shops = 0;
            switch (Key(j))
            {
                case "MAPNODE:Monster":
                    v = common;
                    if (now)
                    {
                        if (Health < .52) v -= Math.Min(7, (.52 - Health) * 21);
                        if (row < 5 && act == 0) v += 1.3;
                        if (act == 2 && row >= 9 && !food) v -= 1.6;
                    }
                    break;
                case "MAPNODE:Elite":
                    v = hard - 4.4 * B(x[19] != 0);
                    if (now)
                    {
                        v -= Math.Max(0, (.77 - Health) * 21);
                        if (Health < .4) v -= 5;
                        if (act == 0 && row <= 6) v -= 3;
                        if (Anchor + Free == 0) v -= 3.8;
                        if (act == 2 && row >= 9) v -= 2;
                    }
                    else if (distance < 4 && Health < .56) v -= 2;
                    break;
                case "MAPNODE:Unknown":
                    v = unknown;
                    if (now)
                    {
                        if (Health < .44) v += 2.6;
                        if (x[16] >= 0) v += x[16] * (common - unknown) + x[17] * (3.2 - unknown) + x[18] * ((cash > 120 ? store : 0) - unknown);
                    }
                    break;
                case "MAPNODE:RestSite":
                    v = fire;
                    if (now)
                    {
                        v += Math.Clamp((.72 - Health) * 18, -.8, 9);
                        if (act == 0 && !Ready && Health > .85) v -= 1.4;
                    }
                    break;
                case "MAPNODE:Shop":
                    shops = 1;
                    v = store * Math.Clamp((cash - 35) / 138, 0, 1);
                    if (cash < 64) v -= now ? 4 : 1.4;
                    if (now)
                    {
                        if (cash >= 240) v += 2.7;
                        if (cash >= 370) v += 2;
                        if (act == 2 && floor >= 40 && cash >= 74) v += 1.8;
                    }
                    break;
                case "MAPNODE:Treasure": v = 3.5; break;
            }
            Dictionary<int, double> tail = new(), options = new();
            for (int k = 6; k <= 8; k++)
            {
                int edge = (int)x[k];
                if (edge <= 0 || !best.TryGetValue((row + 1, edge - 1), out var next)) continue;
                foreach (var (count, cost) in next) tail[count] = Math.Max(tail.GetValueOrDefault(count, -1e6), cost);
            }
            if (tail.Count == 0) tail[0] = 0;
            foreach (var (future, cost) in tail)
            {
                int count = future + shops;
                double candidate = v + .93 * cost;
                if (shops > 0 && future > 0) candidate -= store * Math.Clamp((165 * count - cash) / 240, 0, .95);
                options[count] = candidate;
            }
            best[(row, col)] = options;
            if (now) { score[i] = options.Values.Max(); handled++; }
        }
        if (handled != moves.Count) throw new InvalidDataException("Incomplete public map");
        double peak = moves.Values.Max(i => score[i]);
        foreach (int i in moves.Values) score[i] = Math.Max(-48, 3.6 * (score[i] - peak));
    }
}
