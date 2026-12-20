namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    private static float RoundAway(double x) => (float)Math.Round(x, MidpointRounding.AwayFromZero);
    internal static T[][] Rows<T>(int n, int width)
    {
        var rows = new T[n][];
        for (int i = 0; i < n; i++) rows[i] = new T[width];
        return rows;
    }

    // Freeze the same per-card representative as the public host. Restore input
    // order after the feature passes; the raw score must still address the UI row.
    private static int ordered_pass(int n, int m, int[] h, int[][] ti, float[][] tf,
        int[][] ci, float[][] cf, float[][] meta, float[][] output, float[][]? debug)
    {
        int Compare(int a, int b)
        {
            int x = ci[a][0], y = ci[b][0];
            if (x != y) return x == End ? 1 : y == End ? -1 : x.CompareTo(y);
            for (int j = 1; j < 5; j++)
                if (ci[a][j] != ci[b][j]) return ci[a][j].CompareTo(ci[b][j]);
            return cf[a].AsSpan().SequenceCompareTo(cf[b]);
        }
        if (h[1] != 1 || !Enumerable.Range(1, m - 1).Any(i => Compare(i, i - 1) < 0))
            return chemistry_pass(n, m, h, ti, tf, ci, cf, meta, output, debug);
        var order = Enumerable.Range(0, m).ToArray();
        Array.Sort(order, Compare);
        return chemistry_pass(n, m, h, ti, tf, order.Select(i => ci[i]).ToArray(),
            order.Select(i => cf[i]).ToArray(), meta, order.Select(i => output[i]).ToArray(), null);
    }

    internal static partial class Planning
    {
        // Median-of-three partitioning keeps the training pass's tie behavior.
        private static void Prune(Line[] lines, int count, int keep)
        {
            void Swap(int a, int b) => (lines[a], lines[b]) = (lines[b], lines[a]);
            bool Better(int a, int b) => lines[a].merit > lines[b].merit;
            int lo = 0, hi = count;
            while (hi - lo > 3)
            {
                int a = lo + 1, b = (lo + hi) / 2, c = hi - 1;
                int mid = Better(a, b) ? (Better(b, c) ? b : Better(a, c) ? c : a)
                    : (Better(a, c) ? a : Better(b, c) ? c : b);
                Swap(lo, mid);
                int left = lo + 1, right = hi;
                while (true)
                {
                    while (Better(left, lo)) left++;
                    do { right--; } while (Better(lo, right));
                    if (left >= right) break;
                    Swap(left++, right);
                }
                if (left <= keep) lo = left;
                else hi = left;
            }
            for (int i = lo + 1; i < hi; i++)
                for (int j = i; j > lo && Better(j, j - 1); j--) Swap(j, j - 1);
        }
    }
}
