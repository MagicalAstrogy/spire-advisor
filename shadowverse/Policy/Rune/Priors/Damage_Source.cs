// Managed port of the public v35 legal-action features. See LICENSE.SpireNet.txt.
namespace SpireAdvisor.Forestcraft.Policy;

internal static partial class RuneCombat
{
    // damage_source.cc
    // During a normal fight keep a basic attack when it is the remaining
    // repeatable source of direct damage. An obsolete prior penalises playing
    // Ethereal starters to promote thinner cycles. Do not trust that estimate
    // when we have no functioning engine and the enemy is already covered.

    internal static partial class Preserve
    {
        internal static bool basic(int id) { return id == C_DORO_STRIKE || id == C_BLAZE_DESTROYER; }
    }

    internal static int damage_source(int n, int m, int[] h, int[][] ti, float[][] tf,
                                int[][] ci, float[][] cf, float[][] meta,
                                float[][] @out, float[][]? debug)
    {
        int rc = guard_first(n, m, h, ti, tf, ci, cf, meta, @out, null);
        if ((rc != 0) || h[1] != 1 || m < 2 || tf[0][14] >= 2 || tf[0][9] < 2 || m > Planning.MaxActions) return rc;
        bool late = false, desired = false, covered = false;
        for (int j = 0; j < m; j++)
        {
            int r = ci[j][1];
            if (ci[j][0] == End && cf[j][10] == 0) covered = true;
            if (ci[j][0] != Play || r < 0 || ci[j][2] < 0 || cf[j][10] > 0 || cf[j][6] <= 0) continue;
            if (!Preserve.basic(ti[r][1]) || (tf[r][9] == 0) || (cf[j][14] != 0)) continue;
            desired = true;
            late |= (tf[r][0] == 0);
        }
        if (!desired || !covered || (!late && tf[0][9] < 3)) return 0;
        int attackers = 0;
        for (int i = 0; i < n; i++)
        {
            int q = ti[i][1], k = ti[i][0], z = ti[i][2];
            if (z == Enemy && k == Power && (q == B_THORNS_POWER || q == B_PERSONAL_HIVE_POWER)) return 0;
            if (z == Ally && k == Power && (q == B_PANACHE_POWER || q == X_ARCANE_ITEM_SHOP_POWER ||
               q == X_YUKISHIMA_MASTER_BIOGRAPHER_POWER)) return 0;
            if (k != Card || !(z == Hand || z == 4 || z == 5 || (z >= 16 && z <= 18))) continue;
            if (q == C_MR_BERTRAND_SCHOOL_MAGUS || (tf[i][11] != 0) || (tf[i][9] != 0)) continue;
            if (tf[i][5] > 0 || (meta[q][Attack] != 0) || q == C_ARCANE_ITEM_SHOP ||
               q == C_HUMANE_LOVE || q == C_MYSTERIAN_KNOWLEDGE || q == C_MAGIC_MISSILE) ++attackers;
        }
        if ((attackers != 0)) return 0;
        for (int j = 0; j < m; j++)
        {
            int r = ci[j][1], t = ci[j][2];
            if (ci[j][0] != Play || r < 0 || t < 0 || ti[t][0] != Creature || ti[t][2] != Enemy ||
               !Preserve.basic(ti[r][1]) || (tf[r][9] == 0) || cf[j][10] > 0 || (cf[j][14] != 0) ||
               cf[j][6] <= tf[t][2]) continue;
            float old = @out[j][Score];
            float estimate = (tf[r][0] == 0 ? 50f : 27f) + Math.Min(20f, cf[j][6] - tf[t][2]);
            @out[j][Score] = Math.Max(old, estimate);
            if ((debug != null)) debug[j][3] = @out[j][Score] - old;
        }
        return 0;
    }
}
