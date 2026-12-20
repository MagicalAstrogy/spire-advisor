// Test-only. Linked to a separate development build of the v0.115.0 reference engine.
// The game mod does not compile or distribute this file.
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using SpireAdvisor.Advisor;
using SpireAdvisor.Decisions;
using SpireAdvisor.Forestcraft.Policy;
using SpireAdvisor.Game;
using U = SpireHost.Driver;
using R = SpireAdvisor.Forestcraft.Obs;

namespace Sts2Headless;

internal static class OverlayProbe
{
    private static int _frames, _bad, _live, _different, _dispatch;
    private static readonly Dictionary<string, int> _issues = new();
    private static readonly Dictionary<string, int> _actions = new();
    private static readonly Dictionary<string, int> _tested = new();
    private static LiveDecision? _last;
    private static readonly bool Dispatch = Environment.GetEnvironmentVariable("R3_VALIDATE_DISPATCH") == "1";
    internal static void Install()
    {
        R.Vocab.Load();
        // Exercise the adapter's reflective bindings before the first combat.
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(R.BossPanelReads).TypeHandle);
        Console.Error.WriteLine("[adapter] TurnDamage: " + R.BossPanelReads.TurnDamage.Method);
        var omen = typeof(R.Observation).GetNestedType("Omen38", System.Reflection.BindingFlags.NonPublic)
            ?? throw new MissingMemberException("Missing Beelzebub observation reader");
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(omen.TypeHandle);
        Console.Error.WriteLine("[adapter] C38 Beelzebub tooltip bindings OK");
        var harmony = new HarmonyLib.Harmony("spireadvisor.test");
        R.Observation.RawPreview.Install(harmony);
        R.Observation.DrawTop.Install(harmony);
        SelectionCapture.Install(harmony);
        SelectionCapture.InstallEvolution(harmony);
        R.Selection33.Install(harmony);
        PreviewCloneGuard.Install(harmony);
        Console.Error.WriteLine($"[adapter] hooks {SelectionCapture.PatchCount}");
    }

    private static string Diff(Observation reference, Frame candidate)
    {
        string Difference<T>(IReadOnlyList<T> a, IReadOnlyList<T> b, string name) where T : IEquatable<T>
        {
            if (a.Count != b.Count) return $"{name} len {a.Count} -> {b.Count}";
            for (int i = 0; i < a.Count; i++)
                if (!a[i].Equals(b[i])) return $"{name}[{i}] {a[i]} -> {b[i]}";
            return "";
        }
        foreach (string why in new[] {
            Difference(reference.Header.Take(12).ToArray(), candidate.Header.Take(12).ToArray(), "header"),
            Difference(reference.Header.Skip(16).ToArray(), candidate.Header.Skip(16).ToArray(), "header"),
            Difference(reference.CI, candidate.CI, "ci"), Difference(reference.CF, candidate.CF, "cf"),
            Difference(reference.TI, candidate.TI, "ti"), Difference(reference.TF, candidate.TF, "tf") })
            if (why != "") return why;
        return "";
    }

    private static void Issue(string type, Decision d, string why)
    {
        string label = type + "." + d.Kind;
        _issues[label] = _issues.GetValueOrDefault(label) + 1;
        if (_issues[label] <= 14) Console.Error.WriteLine($"[adapter] #{_frames} {label} {why}");
    }

    internal static void Verify(RunSession session, Decision d, Observation obs)
    {
        _last = null;
        if (d.Kind is DecisionKind.Stuck or DecisionKind.GameOver)
        {
            if (_net != null)
                Console.Error.WriteLine($"[adapter] scores={_predictions} clear={_clear} compared={_checked} watching={_watching} progress={_progress} " +
                    $"enchant={Purposes[1]} remove={Purposes[2]} transform={Purposes[3]}");
            Console.Error.WriteLine($"[adapter] total frames={_frames} bad={_bad} live={_live} different={_different} executed={_dispatch} " +
                $"issues={string.Join(' ', _issues)} counts={string.Join(' ', _tested)} executedKinds={string.Join(' ', _actions)}");
            return;
        }
        _frames++;
        var run = RunSession.State;
        if (Environment.GetEnvironmentVariable("ADVISOR_TEST_PACKAGE") is { Length: > 0 } package)
        {
            PlayLive(package, run, session, d, obs);
            return;
        }
        var ctx = new R.FrameContext(run)
        {
            Rewards = RewardsFlow.Pending?.Set ?? RewardsFlow.ActiveSet,
            CardRewardsRemaining = obs.Header[30], Sphere = FakeScreens.CrystalSphere,
            Potion = AgentCardSelector.UsingPotion, SelectedIndices = session.SelectedIndices
        };
        if (session.Selecting is { } pc)
        {
            var t = pc.Info;
            var info = t == null ? null : new R.SelectInfo(t.PromptTable,t.PromptKey,t.Method,t.Enchantment,t.Source,t.EnergyBudget)
            {
                Sapling = t.Sapling, Intent = (R.Intent33)t.Intent, Amount = t.Amount, Removal = t.Removal,
                UpgradeAfter = t.UpgradeAfter, ReturnLater = t.ReturnLater
            };
            ctx.Selecting = new R.PendingCardChoice(pc.Options, pc.Min, pc.Max, pc.Cancelable, info);
        }
        var trans = new R.Decision((R.DecisionKind)(int)d.Kind) { Selected = d.Selected };
        foreach(var c in d.Choices) trans.Choices.Add(new((R.ActionKind)(int)c.Kind, c.A, c.B, c.Key, c.F0, c.F1, c.F2));
        foreach(var x in d.Shown) trans.Shown.Add((x.Obj, (R.Zone)(int)x.Zone, x.Price));
        trans.Locked.AddRange(d.Locked);
        var frame = R.Observation.Build(ctx, trans);
        frame.Validate();
        var diff = Diff(obs, frame);
        if (diff.Length > 0) { _bad++; Issue("encoder",d,diff); }
        try
        {
            var live = FromGame(session, d, run);
            if (live == null) { Issue("missing", d, d.Context); return; }
            _live++;
            var key = d.Kind.ToString();
            _tested[key] = _tested.GetValueOrDefault(key)+1;
            if (live.Frame != null) diff = Diff(obs, live.Frame);
            else diff = d.Choices.Count == 1 ? "" : $"only {live.Actions.Length} options vs {d.Choices.Count}";
            if (diff.Length > 0)
            {
                _different++;
                if (d.Kind==DecisionKind.Combat || d.Kind==DecisionKind.CardSelect)
                    diff += $" / {string.Join(',', d.Choices.Select(x=>x.Kind))} vs {string.Join(',',live.Actions.Select(a=>a.Payload is CombatOption co ? co.Choice.Kind.ToString(): a.Verb.ToString()))}";
                Issue("ui",d,diff);
            }
            else _last = live;
        }
        catch (Exception e) { Issue("exception",d, e.ToString()); }
    }

    private static ModelProfile? _active;
    private static IModelBackend? _net;
    private static int _predictions, _clear, _checked, _watching, _progress;
    private static readonly int[] Purposes = new int[4];

    // Test only. Use the real ModStorage reader rooted at the temporary offline package.
    // There is no NGame or real mod registration for the probe inside the headless host.
    private static void PlayLive(string package, RunState run, RunSession session, Decision d, Observation reference)
    {
        var live = FromGame(session, d, run) ?? throw new InvalidDataException($"Missing decision for {d.Kind}");
        var profile = ModelManager.For(run.Players[0].Character) ?? throw new InvalidDataException("Missing profile");
        if (_net == null || profile != _active)
        {
            var storage = (MegaCrit.Sts2.Core.Modding.ModStorage)Activator.CreateInstance(
                typeof(MegaCrit.Sts2.Core.Modding.ModStorage),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
                null, [SpireAdvisor.Entry.Id, package, Environment.GetEnvironmentVariable("STS2_USER_DIR")!], null)!;
            _net = profile.Load(storage.ReadModFolderText("models.json") ?? throw new InvalidDataException("No catalog"),
                storage.ReadModFolderBytes);
            _active = profile;
            Console.Error.WriteLine($"Using {profile.Key} v{_net.Version}");
        }
        if (live.Actions.Length != d.Choices.Count) throw new InvalidDataException(
            $"Different action count at {_frames}: {d.Kind} {d.Context} reference={d.Choices.Count} live={live.Actions.Length}");
        int best = 0;
        if (live.Frame is { } frame)
        {
            if (profile == ModelProfile.Forest)
            {
                string diff = Diff(reference, frame);
                if (diff.Length > 0) throw new InvalidDataException($"C40 frame {_frames} {d.Kind}: {diff}");
                _checked++;
                for (int i = 0; i < frame.Tokens; i++)
                {
                    if (frame.Kind(i) != (int)TokenKind.Relic || frame.Id(i) != 6736) continue;
                    var values = frame.Token(i);
                    if (values[16] == 1) _watching++;
                    if (values[17] > 0 || values[18] > 0 || values[19] > 0) _progress++;
                }
                for (int i = 0; i < frame.Actions; i++)
                    if (frame.Verb(i) == (int)ActionKind.SelectCard) Purposes[frame.Purpose(i)]++;
            }
            var prediction = _net.Evaluate(frame);
            _predictions++;
            best = prediction.Best;
            if (!prediction.Logits.All(float.IsFinite)) throw new InvalidDataException("Nonfinite logits");
            if (profile == ModelProfile.Forest && frame.Macro && frame.Actions > 1)
            {
                if (prediction.WinProbability is not double win || !double.IsFinite(win) || win < 0 || win > 1)
                    throw new InvalidDataException("Invalid clear probability");
                _clear++;
            }
            else if (prediction.WinProbability != null)
                throw new InvalidDataException("Unexpected clear prediction");
        }
        var selected = d.Choices[best];
        if (live.Frame != null && live.Frame.Verb(best) != (int)selected.Kind)
            throw new InvalidDataException($"Wrong verb at {_frames}");
        if (live.Actions[best].Payload is CombatOption option && !ReferenceEquals(option.Choice.A, selected.A))
            throw new InvalidDataException($"Wrong combat source at {_frames}");
        _last = live;
        _live++;
        File.WriteAllText(Environment.GetEnvironmentVariable("ADVISOR_TEST_ANSWER")!, $"{_frames} {profile.Key} {best}");
    }

    private static LiveDecision? FromGame(RunSession session, Decision decision, RunState run)
    {
        Player me = run.Players[0];
        var ui = new U.Decision();
        var e = new U.RunContext(run,new U.EpisodeCounters());
        var scan = new ScanResult { State=ScanState.Ask, Decision=ui, ParentRewards=RewardsFlow.ActiveSet };
        var rm=RunManager.Instance;
        switch (decision.Kind)
        {
            case DecisionKind.Combat:
                var combat = new U.CombatContext();
                ui.Reset(U.DecisionKind.Combat,null,context:combat);
                CombatDecision.Build(me,(CombatState)me.Creature.CombatState!,combat,ui,false);
                break;
            case DecisionKind.Event: RoomDecisions.Event(rm.EventSynchronizer.GetEventForPlayer(me),me,new(),ui); break;
            case DecisionKind.Map: RoomDecisions.Map(run,new(),ui); break;
            case DecisionKind.Shop:
                if(run.CurrentRoom is EventRoom && rm.EventSynchronizer.GetEventForPlayer(me) is FakeMerchant fm)
                    RoomDecisions.FakeMerchantShop(fm,new(),ui);
                else RoomDecisions.Shop(me,run,rm.MerchantSynchronizer.GetInventoryFor(me),new(),ui);
                break;
            case DecisionKind.RestSite: RoomDecisions.Rest(run,me,new(),ui); break;
            case DecisionKind.Rewards:
                var set = RewardsFlow.Pending!.Set;
                RoomDecisions.Reward(run,set,new U.RewardContext { Set=set },ui); break;
            case DecisionKind.CardReward when FakeScreens.CardReward is { } cr && RewardsFlow.ActiveChoice is CardReward active:
                RoomDecisions.CardReward(active,cr.Cards,cr.Alternatives,new(),new(),ui);break;
            case DecisionKind.CardSelect when session.Selecting is { } selection && SelectionCapture.Top() is { } prompt:
                var b = scan.Selection = new CardSelectBuilder(prompt,e,new FrameSource(),0);
                b.Build(ui,session.SelectedIndices.Select(i=>selection.Options[i]).ToArray(),0);break;
            case DecisionKind.Treasure when run.CurrentRoom is TreasureRoom treasure &&
                    rm.TreasureRoomRelicSynchronizer.CurrentRelics is { } relics:
                RoomDecisions.Treasure(treasure, U.TreasurePhase.Relic, relics.ToArray(), false, new(), ui);
                break;
            case DecisionKind.Minigame: RoomDecisions.Crystal(FakeScreens.CrystalSphere!,new(),ui);break;
            default: return null;
        }
        ui.Episode=e;
        if (ui.Kind is U.DecisionKind.Map or U.DecisionKind.Shop or U.DecisionKind.Rest or U.DecisionKind.Event or U.DecisionKind.Reward or U.DecisionKind.Treasure)
            RoomDecisions.ExtendPotions(run,me,ui);
        ui.Seal(false);
        return FrameSource.Capture(scan);
    }

    internal static Func<Task> Action(RunSession session, Decision d, int index)
    {
        var ch = d.Choices[index];
        if (d.Kind == DecisionKind.CardSelect && ch.Kind == ActionKind.Leave)
            SelectionHistory.Cancel(RunSession.State.CurrentRoom);
        if (d.Kind == DecisionKind.Combat && ch.Kind != ActionKind.FuseCard)
            SelectionHistory.Progress(RunSession.State.Players[0]);
        if (!Dispatch || d.Kind != DecisionKind.Combat || (int)ch.Kind < 19 || _last == null ||
            _last.Actions[index].Payload is not CombatOption entry) return ch.Run;
        if (entry.Power is shadowversebydmod.Scripts.Powers.AbstractActPower && entry.Activate) return ch.Run; // requires an actual NCreature
        return () =>
        {
            if ((int)entry.Choice.Kind != (int)ch.Kind || !ReferenceEquals(entry.Choice.A,ch.A))
                throw new InvalidOperationException("Stale action");
            session.Selector.DispatchingFusion = ch.Kind == ActionKind.FuseCard ? (CardModel?)ch.A : null;
            try
            {
                if (!ShadowActions.TryPerform(entry)) throw new InvalidOperationException($"Failed {ch.Kind}");
                _dispatch++;
                string key=ch.Kind.ToString();
                _actions[key]=_actions.GetValueOrDefault(key)+1;
            }
            finally { session.Selector.DispatchingFusion = null; }
            return Task.CompletedTask;
        };
    }
}
