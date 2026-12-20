// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // guard_first.cc

    // Volunteer Test Subject gains its block before striking a thorned target.
    // Recompute the covered attack with only that target's response prepaid.
    // Preserve its original end-turn forecast (which includes the block cost),
    // all other feature columns, and every other action's original estimate.

    internal static int guard_first(int n, int m, int[] h, int[][] ti, float[][] tf,
                              int[][] ci, float[][] cf, float[][] meta,
                              float[][] @out, float[][]? debug)
    {
        int rc = ordered_pass(n, m, h, ti, tf, ci, cf, meta, @out, null);
        if ((rc != 0) || h[1] != 1 || m < 2 || m > Planning.MaxActions) return rc;
        bool candidate = false;
        for (int j = 0; j < m; j++)
        {
            int s = ci[j][1];
            if (ci[j][0] == Play && s >= 0 && ti[s][1] == C_VOLUNTEER_TEST_SUBJECT &&
               ci[j][2] >= 0 && cf[j][6] > 0 && cf[j][8] > 0) { candidate = true; break; }
        }
        if (!candidate) return 0;
        float block = -1;
        for (int i = 0; i < n; i++) if (ti[i][0] == Creature && ti[i][2] == Ally && (tf[i][5] != 0))
            {
                block = tf[i][2];
                break;
            }
        if (block < 0) return 0;
        float[][]? view = null;
        float[][] offsets = Rows<float>(m, 17);
        for (int i = 0; i < n; i++)
        {
            if (ti[i][0] != Power || ti[i][1] != B_THORNS_POWER || ti[i][2] != Enemy ||
               ti[i][3] < 0 || tf[i][0] <= 0) continue;
            bool priced = false;
            for (int j = 0; j < m; j++)
            {
                int s = ci[j][1];
                if (ci[j][0] != Play || s < 0 || ti[s][1] != C_VOLUNTEER_TEST_SUBJECT ||
                   ci[j][2] != ti[i][3] || cf[j][6] <= 0 || cf[j][8] <= 0) continue;
                float cost = tf[i][0] * Math.Max(1f, cf[j][5]);
                if (cost <= block || cost > block + cf[j][8]) continue;
                if (!priced)
                {
                    view ??= tf.Select(row => (float[])row.Clone()).ToArray();
                    view[i][0] = 0;
                    rc = ordered_pass(n, m, h, ti, view, ci, cf, meta, offsets, null);
                    view[i][0] = tf[i][0];
                    if ((rc != 0)) return rc;
                    priced = true;
                }
                float old = @out[j][Score];
                @out[j][Score] = Math.Max(old, offsets[j][Score]);
                if ((debug != null))
                {
                    debug[j][0] = block;
                    debug[j][1] = cost;
                    debug[j][2] = cf[j][8];
                    debug[j][3] = @out[j][Score] - old;
                }
            }
        }

        return 0;
    }
}
