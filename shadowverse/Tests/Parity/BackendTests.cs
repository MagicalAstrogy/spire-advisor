using SpireAdvisor.Forestcraft.Policy;

internal static class BackendTests
{
    private static void CheckRuneEventPrior()
    {
        // CardSelect, one deck card, one detached preview, and one other action.
        int[] h = new int[34];
        h[0] = 30; h[1] = 2; h[2] = 6; h[3] = 2;
        var f = new Frame(h, [
            1, 0, 0, -1, 0,  12, 0, 0, -1, 90,
            4, 48, 7, -1, 0,  4, 48, 12, -1, 90,
            3, 0, 7, 2, 0,  3, 0, 12, 3, 0
        ], new float[180], [5, 2, 3, 0, 0,  5, 2, -1, 0, 0], new float[40]);
        f.TF[30 + 5] = 1;
        void Expect(bool corrected)
        {
            f.Validate();
            float[][] rows = [new float[17], new float[17]];
            rows[0][0] = 7; rows[0][1] = 8; rows[1][0] = -2;
            RuneFeatures.CorrectEventPrior(f, rows);
            if (rows[0][0] != (corrected ? 0 : 7) || rows[0][1] != 8 || rows[1][0] != -2)
                throw new Exception("Incorrect v36 event upgrade prior");
        }
        Expect(true); // Same tier, prompt enchantment matches the preview.
        f.TI[19] = 91; Expect(false);
        f.TI[19] = 90; f.TF[93] = 1; Expect(false); // Real upgrade
        f.TI[26] = 4830; Expect(false); // Newly super-evolved
        f.TI[21] = 4830; Expect(true); // Already super-evolved
        f.TF[47] = 1; Expect(false); // Dedicated super grid
        f.TF[47] = 0; f.Header[11] = 1; Expect(false);
        f.Header[11] = 0; f.TI[16] = 49; Expect(false);
    }

    internal static int Run(string path)
    {
        CheckRuneEventPrior();
        int[] goldHeader = new int[34];
        goldHeader[0] = 30; goldHeader[1] = 5; goldHeader[2] = 3; goldHeader[3] = 2;
        var offers = new Frame(goldHeader, [1,0,0,-1,0, 9,1866,8,-1,0, 9,1866,8,-1,0],
            new float[90], [10,1,-1,0,0, 10,2,-1,0,0], new float[40]);
        offers.TF[30] = offers.TF[60] = 10;
        var prior = new float[34];
        if (!RuneParity.SameGold(offers, prior, 0, 1)) throw new Exception("Identical gold");
        offers.TF[60] = 30;
        if (RuneParity.SameGold(offers, prior, 0, 1)) throw new Exception("Different amounts");
        offers.TF[60] = 10;
        prior[17] = 1;
        if (RuneParity.SameGold(offers, prior, 0, 1)) throw new Exception("Different context");
        var file = Path.Combine(path, "models.json");
        string catalog = File.ReadAllText(file);
        var forest = ModelProfile.Forest;
        var rune = ModelProfile.Rune;
        var weights = new Dictionary<string, byte[]>
        {
            ["forestcraft-clear.safetensors"] = File.ReadAllBytes(Path.Combine(path, "forestcraft-clear.safetensors")),
            ["forestcraft-r3.safetensors"] = File.ReadAllBytes(Path.Combine(path, "forestcraft-r3.safetensors")),
            ["runecraft-v36.safetensors"] = File.ReadAllBytes(Path.Combine(path, "runecraft-v36.safetensors"))
        };
        static void Reject(Action call)
        {
            try { call(); }
            catch (InvalidDataException) { return; }
            throw new Exception("Invalid backend request accepted");
        }
        var net = rune.Load(catalog, name => name == "runecraft-v36.safetensors" ? weights[name] : null);
        if (net is not RunePolicy || forest.Load(catalog, name => name.StartsWith("forestcraft-") ? weights[name] : null)
            is not ForestPolicy { Clear: not null }) throw new Exception("Incorrect model slot");
        // The appended C34 boss IDs and the last vocabulary entry must be addressable.
        int[] header34 = new int[34];
        header34[0] = 30; header34[1] = 11; header34[2] = 1; header34[3] = 2;
        header34[16] = 7221; header34[17] = 7222;
        var appended = new Frame(header34, [1, 7518, 0, -1, 0], new float[30],
            [14, -1, -1, 7223, 0, 14, -1, -1, 7518, 0], new float[40]);
        var fresh = forest.Load(catalog, name => weights[name]).Evaluate(appended);
        if (fresh.WinProbability is not double p || !double.IsFinite(p) || !fresh.Logits.All(float.IsFinite))
            throw new Exception("Failed to encode C34 vocabulary additions");
        Reject(() => forest.Load(catalog, _ => null));
        Reject(() => forest.Load(catalog, name => name == "forestcraft-clear.safetensors" ? null : weights[name]));
        bool warned = false;
        if (forest.Load(catalog, name => name == "forestcraft-clear.safetensors" ? null : weights[name], _ => warned = true)
            is not ForestPolicy { Clear: null } || !warned)
            throw new Exception("Missing optional clear model broke policy fallback");
        Reject(() => rune.Load(catalog, _ => weights["forestcraft-r3.safetensors"]));
        Reject(() => rune.Load(catalog.Replace("runecraft-v36.safetensors", "../unexpected.safetensors"),
            _ => throw new Exception("Unsafe read")));
        Reject(() => rune.Load(catalog.Replace("runecraft-v36.safetensors", "model.pt"),
            _ => throw new Exception("Checkpoint read")));
        Reject(() => forest.Load(catalog.Replace("alphadefect-r3", "old").Replace("spirenet-v36", "alphadefect-r3"), n => weights[n]));
        Reject(() => rune.Load(catalog.Replace("spirenet-v36", "old").Replace("alphadefect-r3", "spirenet-v36"), n => weights[n]));
        var changed = (byte[])weights["runecraft-v36.safetensors"].Clone();
        changed[^1] ^= 0x01;
        Reject(() => rune.Load(catalog, _ => changed));
        if (rune.Load(catalog.Replace("runecraft-v36.safetensors", "models/rune.safetensors"),
                name => name == "models/rune.safetensors" ? weights["runecraft-v36.safetensors"] : null).Version != net.Version)
            throw new Exception("Valid relative path rejected");
        var pred = Prediction.Argmax([0, 0, .55f, -1]);
        if (pred.Best != 2 || !pred.Classes.SequenceEqual([0, 1, 2, 3]) || Prediction.Argmax([1, 1]).Best != 0)
            throw new Exception("Raw argmax or tie order changed");
        Reject(() => Prediction.Argmax([float.NaN, 0]));
        int[] header = new int[34]; header[0] = 30; header[1] = 1; header[2] = 1; header[3] = 1;
        var f = new Frame(header, [1, 0, 0, -1, 0], new float[30], [1, -1, -1, 0, 0], new float[20]);
        f.TI[1] = rune.Size; Reject(() => net.Evaluate(f));
        f.TI[1] = 0; f.CI[3] = rune.Size; Reject(() => net.Evaluate(f));
        f.CI[3] = 0; f.Header[17] = -1; Reject(() => net.Evaluate(f));
        f.Header[17] = 0; f.CI[1] = 1; Reject(() => net.Evaluate(f));
        Console.WriteLine("Passed independent load, schema, integrity, path, argmax and vocabulary checks.");
        return 0;
    }
}
