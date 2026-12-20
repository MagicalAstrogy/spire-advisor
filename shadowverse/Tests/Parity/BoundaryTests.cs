using System.Security.Cryptography;
using SpireAdvisor.Forestcraft.Policy;

internal static class BoundaryTests
{
    internal static void Run(byte[] model)
    {
        // corrupt files, wrong file, invalid format and broken source pointers must not give advice
        Reject(() => new ForestPolicy(model, new string('0', 64)));
        var truncated = model[..64];
        Reject(() => new ForestPolicy(truncated, Convert.ToHexString(SHA256.HashData(truncated))));

        int[] h = new int[34];
        h[0] = 30; h[1] = 1; h[2] = 9; h[3] = 5; h[11] = 1;
        int[] tokens = [
            1, 4849, 0, -1, 0,
            4, 2001, 3, -1, 0, 4, 2001, 3, -1, 0,
            2, 2900, 2, -1, 0, 2, 2900, 2, -1, 0,
            3, 3020, 3, 1, 0, 3, 3030, 3, 1, 0,
            3, 3030, 3, 2, 0, 3, 3020, 3, 2, 0
        ];
        int[] actions = [
            2, 1, 3, 0, 0, 2, 2, 3, 0, 0, 2, 2, 4, 0, 0,
            24, 3, -1, 4000, 0, 24, 4, -1, 4000, 0
        ];
        var f = new Frame(h, tokens, new float[9 * 30], actions, new float[5 * 20]);
        f.Validate();
        if (f.Macro) throw new Exception("Combat head");
        var ranking = Prediction.Rank(f, [0, 0, 0.55f, -2, -2]);
        // Same card and attachment multiset, identical target. Distinct targets and
        // actors are separate even if their IDs, HP and feature values all match.
        if (!ranking.Classes.SequenceEqual([0, 0, 2, 3, 4]) || ranking.Best != 0)
            throw new Exception("Merged-greedy decision or actor identity mismatch");
        f.TF[8 * 30 + 1] = 1;
        if (f.EquivalenceClasses()[1] != 1) throw new Exception("Lost attachment state");
        f.TF[8 * 30 + 1] = 0;
        f.CF[20 + 8] = 1;
        if (f.EquivalenceClasses()[1] != 1) throw new Exception("Lost candidate state");
        h[1] = 2; // nested selection in combat is still scored by the combat head
        if (f.Macro) throw new Exception("In-combat selection");
        h[11] = 0;
        if (!f.Macro) throw new Exception("Outside combat selection");
        h[0] = 29;
        Reject(f.Validate);
        h[0] = 30;
        actions[1] = f.Tokens;
        Reject(f.Validate);
        actions[1] = 1;
        f.TF[5] = float.NaN;
        Reject(f.Validate);
        Console.WriteLine("Passed format, corruption, grouping, target and head-selection checks.");
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Invalid data was accepted");
    }
}
