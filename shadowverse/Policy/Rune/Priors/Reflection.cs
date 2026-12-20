// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // reflection.cc
    // Last resort against an attacking enemy after losing every renewable hit.
    // No hidden state, no prediction of draw order, no additional legal option.

    internal static int reflection(int n, int m, int[] h, int[][] ti, float[][] tf,
                              int[][] ci, float[][] cf, float[][] meta,
                              float[][] @out, float[][]? debug)
    {
        int rc = damage_source(n, m, h, ti, tf, ci, cf, meta, @out, null);
        if ((rc != 0) || h[1] != 1 || (h[11] == 0) || m < 2 || tf[0][14] >= 2 || tf[0][9] < 4) return rc;
        bool available = false;
        for (int i = 0; i < m; ++i)
        {
            if (ci[i][0] == Potion && ci[i][1] >= 0 && ti[ci[i][1]][1] == P_LIQUID_BRONZE)
                available = true;
            if (ci[i][0] == Play && cf[i][6] > 0) return 0;
        }
        if (!available) return 0;
        int tutors = 0, live = 0, hits = 0;
        for (int i = 0; i < n; ++i)
        {
            int k = ti[i][0], id = ti[i][1], z = ti[i][2];
            if (k == Creature && z == Enemy && tf[i][3] > 0 && tf[i][8] > 0) hits += (int)tf[i][7];
            if (k == Power && z == Ally && (id == B_THORNS_POWER || id == B_PANACHE_POWER ||
                 id == X_ARCANE_ITEM_SHOP_POWER || id == X_YUKISHIMA_MASTER_BIOGRAPHER_POWER)) return 0;
            if (k != Card || !(z == Hand || z == 4 || z == 5 || (z >= 16 && z <= 18))) continue;
            // A single Bertrand has no other Mysteria card to tutor. Two
            // copies, any uncertain card or a paid attack invalidate the test.
            if (id == C_MR_BERTRAND_SCHOOL_MAGUS) ++tutors;
            else if (!(id == C_DORO_DEFENSE || id == C_FORESIGHT ||
                       (meta[id][Curse] != 0) || (meta[id][Status] != 0)) || tf[i][5] > 0) return 0;
            ++live;
        }
        if (hits <= 0 || tutors > 1 || (live == 0)) return 0;
        for (int i = 0; i < m; ++i)
        {
            if (ci[i][0] != Potion || ci[i][1] < 0 || ti[ci[i][1]][1] != P_LIQUID_BRONZE) continue;
            if ((debug != null))
            {
                debug[i][0] = (float)(live);
                debug[i][1] = (float)(hits);
                debug[i][2] = @out[i][Score];
            }
            @out[i][Score] = Math.Max(87f, @out[i][Score]);
        }
        return 0;
    }
}
