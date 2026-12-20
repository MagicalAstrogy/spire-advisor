using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;
using SpireAdvisor.Advisor;
using SpireAdvisor.Decisions;
using SpireAdvisor.Forestcraft.Obs;
using SpireAdvisor.Game;
using SpireAdvisor.Ui;

namespace SpireAdvisor
{
    [ModInitializer("Init")]
    public static class Entry
    {
        internal const string Id = "SpireAdvisorForestcraft";
        internal const string Version = "1.6.0";
        internal static bool IsBetaVersion => false;
        internal static string BetaBadgeText => "";
        internal static AdvisorLoop? Loop { get; private set; }
        internal static ModStorage Storage { get; private set; } = null!;

        public static void Init()
        {
            try
            {
                Storage = ModStorage.For(Id);
                Vocab.Load();
                var h = new Harmony("spireadvisor.forestcraft");
                SelectionCapture.Install(h);
                SelectionCapture.InstallEvolution(h);
                Selection33.Install(h);
                PreviewCloneGuard.Install(h);
                AsyncActivityTracker.Install(h);
                Observation.RawPreview.Install(h);
                Observation.DrawTop.Install(h);
                Log.Info($"Forestcraft C40 / Runecraft v36 ready. Selection hooks {SelectionCapture.PatchCount}/15");
                Callable.From(() => { _ = Attach(); }).CallDeferred();
            }
            catch (Exception e) { Log.Error($"Initialization failed: {e}"); }
        }

        private static async Task Attach()
        {
            try
            {
                // A headless test host has no native canvas for the HUD.
                if (DisplayServer.GetName() == "headless") return;
                if (Engine.GetMainLoop() is not SceneTree tree) return;
                for (int i = 0; i < 120 && NGame.Instance == null; i++)
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                var game = NGame.Instance ?? throw new InvalidOperationException("Game did not initialize");
                await game.GameStartupComplete;
                var config = Config.Read();
                Labels.Detect(config.Language);
                try
                {
                    string lang = LocManager.Instance?.Language ?? "";
                    if (Labels.Chinese || FontManager.NeedsFontSubstitution(lang))
                    {
                        var set = Labels.Chinese && !lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zhs" : lang;
                        Hud.BodyFont = set == "zhs" ? ResourceLoader.Load<Font>("res://themes/fonts/zhs/source_han_serif_sc_medium_shared.tres")
                            : FontManager.GetSubstituteFont(set, FontType.Regular);
                        Hud.BoldFont = FontManager.GetSubstituteFont(set, FontType.Bold);
                    }
                    else Hud.BodyFont = Assist.FindAll<Label>(game).Find(l => l.GetThemeFont("font")?.ResourcePath is { Length: > 0 })?.GetThemeFont("font");
                }
                catch (Exception e) { Log.Warn(e.Message); }
                Loop = new AdvisorLoop(tree.Root, config);
                tree.ProcessFrame += Loop.OnFrame;
                tree.Root.TreeExiting += () =>
                {
                    if (Loop == null) return;
                    tree.ProcessFrame -= Loop.OnFrame;
                    Loop.Dispose();
                    Loop = null;
                };
                Log.Info("HUD ready. F9 single step, F10 auto-play (off)");
            }
            catch (Exception e) { Log.Error($"Could not attach HUD: {e}"); }
        }
    }

    // Only display and timing preferences persist. Auto-play always starts off.
    internal sealed class Config
    {
        public string Language { get; set; } = "auto";
        public bool ShowTopbarWinrate { get; set; } = true;
        public bool Highlights { get; set; } = true;
        public bool Detail { get; set; }
        public bool Collapsed { get; set; }
        public int Rows { get; set; } = 5;
        public int Pace { get; set; } = 1;
        public float Scale { get; set; } = 1;
        public float X { get; set; } = -1;
        public float Y { get; set; } = 90;

        internal static string NormalizeLanguage(string? value) => value?.ToLowerInvariant() switch
        {
            "zh" or "zhs" or "zh-cn" => "zh", "en" or "eng" => "en", _ => "auto"
        };

        internal static Config Read()
        {
            try
            {
                if (Entry.Storage.ReadText("settings.json") is { Length: > 0 } json &&
                    JsonSerializer.Deserialize<Config>(json) is { } c)
                {
                    c.Scale = Math.Clamp(c.Scale, 0.65f, 1.8f);
                    c.Rows = Math.Clamp(c.Rows, 1, 16);
                    c.Pace = Math.Clamp(c.Pace, 0, 2);
                    return c;
                }
            }
            catch (Exception e) { Log.Warn($"Settings: {e.Message}"); }
            return new();
        }

        internal void Save()
        {
            try { Entry.Storage.WriteText("settings.json", JsonSerializer.Serialize(this)); }
            catch (Exception e) { Log.Warn($"Settings: {e.Message}"); }
        }
    }

    internal static class Log
    {
        public static void Info(string message) => GD.Print($"[{Entry.Id}] {message}");
        public static void Warn(string message) => GD.PushWarning($"[{Entry.Id}] {message}");
        public static void Error(string message) => GD.PushError($"[{Entry.Id}] {message}");
    }
}

namespace SpireHost.Driver
{
    // The shared scanner records the variables printed on the current event. The public v30
    // encoder reads the game models directly and needs no external localization catalog.
    internal static class LocText
    {
        internal static void PrintedVars(DynamicVarSet? vars, LocString? text, List<KeyValuePair<string, int>> into)
        {
            if (vars == null || text == null) return;
            foreach (var (name, v) in vars)
                if (text.Variables.ContainsKey(name) && v is not (BoolVar or StringVar))
                    into.Add(new(name, (int)v.PreviewValue));
        }
    }
}
