using System.Diagnostics;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using SpireAdvisor.Decisions;
using SpireAdvisor.Forestcraft.Policy;
using SpireAdvisor.Game;
using SpireAdvisor.Ui;
using SpireHost.Driver;

namespace SpireAdvisor.Advisor;

/// <summary>All live reads and game commands stay on the game thread. Only a detached
/// numeric frame is scored on the worker. An obsolete result can never drive Assist.</summary>
internal sealed class AdvisorLoop : IDisposable
{
    private readonly Config _config;
    private readonly Scanner _scanner = new(new FrameSource());
    private readonly Hud _hud;
    private readonly Highlighter _marks;
    private readonly TopBarWinRate _topBar;
    private double? _lastEstimate;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Queue<LiveDecision> _recent = new();
    private readonly List<(int row, double prob)> _ranked = new();
    private Task<IModelBackend>? _loading;
    private ModelProfile? _profile;
    private Task<(Prediction Result, double Ms)>? _job;
    private long _generation, _submitted;
    private RunState? _run;
    private LiveDecision? _shown, _executed;
    private Prediction? _prediction;
    private bool _auto, _hidden, _settings, _step, _disposed;
    private int _keys, _best = -1;
    private double _nextScan, _readyAt, _executedAt, _lastTick, _nextMarks, _dialogAt;
    private double _inferenceMs, _encodeMs;
    private long _failures;
    private string _notice = "", _lastError = "";
    private NSimpleCardsViewScreen? _summary;

    public ScanResult? LastScan { get; private set; }
    private double Now => _clock.Elapsed.TotalMilliseconds;
    private static string T(string zh, string en) => Labels.Chinese ? zh : en;

    internal AdvisorLoop(Node root, Config config)
    {
        _config = config;
        _hud = new Hud(root, config.Scale, new Vector2(config.X, config.Y), false, config.Detail, config.Collapsed);
        _topBar = new TopBarWinRate(config.ShowTopbarWinrate);
        _marks = new Highlighter(root, config.Scale) { Enabled = config.Highlights };
        _hud.Moved = p => { config.X = p.X; config.Y = p.Y; config.Save(); };
        _hud.DetailToggled = RefreshDetail;
        _hud.OpenSettings = ToggleSettings;
        _hud.CollapsedChanged = folded => { config.Collapsed = folded; config.Save(); };
        _failures = Assist.Failed;
        Buttons();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _auto = false;
        _topBar.Dispose();
        _marks.Dispose();
        _hud.Dispose();
    }

    private void Buttons()
    {
        if (_settings)
        {
            string pace = _config.Pace switch { 0 => T("慢", "Slow"), 2 => T("快", "Fast"), _ => T("标准", "Normal") };
            var actions = new List<(string, Action)>
            {
                (T("速度 ", "Pace ") + pace, () => { _config.Pace = (_config.Pace + 1) % 3; _config.Save(); Buttons(); }),
                ($"Top {_config.Rows}", () => { _config.Rows = _config.Rows switch { 3 => 5, 5 => 8, 8 => 12, _ => 3 }; _config.Save(); Buttons(); Render(); }),
            };
            if (_profile == ModelProfile.Forest)
                actions.Add((_config.ShowTopbarWinrate ? T("顶栏通关率开", "Top bar on") : T("顶栏通关率关", "Top bar off"),
                    () => { _config.ShowTopbarWinrate = !_config.ShowTopbarWinrate; _config.Save(); Buttons(); }));
            actions.Add((T("完成", "Done"), ToggleSettings));
            _hud.SetQuickActions(actions);
        }
        else
        {
            _hud.SetQuickActions([
                (T("F9 单步", "F9 Step"), RequestStep),
                (_auto ? T("F10 停止", "F10 Stop") : T("F10 自动", "F10 Auto"), ToggleAuto),
                (_config.Highlights ? T("F6 高亮开", "F6 Marks on") : T("F6 高亮关", "F6 Marks off"), ToggleMarks)]);
        }
        _hud.SetWarning(_notice.Length != 0 ? _notice : _auto ? T("自动打牌中 · F10 停止", "Auto-play · F10 to stop") : null, _notice.Length != 0);
    }

    private void ToggleSettings()
    {
        Stop();
        _settings = !_settings;
        _hud.SetCollapsed(false, notify: true);
        Buttons();
    }

    private void ToggleMarks()
    {
        _marks.Enabled = _config.Highlights = !_config.Highlights;
        _config.Save();
        _marks.Clear();
        _nextMarks = 0;
        Buttons();
    }

    private void RefreshDetail()
    {
        _config.Detail = _hud.Detailed;
        _config.Save();
        Render();
    }

    private void Stop(string notice = "")
    {
        _auto = _step = false;
        _notice = notice;
        _recent.Clear();
        Buttons();
    }

    private void ToggleAuto()
    {
        if (_auto) { Stop(); return; }
        if (_hidden || _run == null || _loading is not { IsCompletedSuccessfully: true } || _settings) return;
        if (SelectionCapture.PatchCount < 15)
        {
            Stop(T("选牌捕获不完整，自动操作已停用", "Auto-play unavailable: incomplete selection hooks"));
            return;
        }
        _step = false;
        _auto = true;
        _notice = "";
        _readyAt = Now + Delay();
        _nextScan = 0;
        Buttons();
    }

    private void RequestStep()
    {
        if (_auto) { Stop(); return; }
        if (_hidden || _settings || _run == null || Assist.Running) return;
        _notice = "";
        _step = true;
        _nextScan = 0;
        Buttons();
    }

    private void Keys()
    {
        int mask = 0;
        if (Input.IsKeyPressed(Key.F6)) mask |= 1;
        if (Input.IsKeyPressed(Key.F7)) mask |= 2;
        if (Input.IsKeyPressed(Key.F8)) mask |= 4;
        if (Input.IsKeyPressed(Key.F9)) mask |= 8;
        if (Input.IsKeyPressed(Key.F10)) mask |= 16;
        if (Input.IsKeyPressed(Key.F11)) mask |= 32;
        int pressed = mask & ~_keys;
        _keys = mask;
        if ((pressed & 4) != 0)
        {
            Stop();
            _hidden = !_hidden;
            _hud.SetVisible(!_hidden);
            Invalidate();
            _nextScan = 0;
        }
        if (_hidden) return;
        if ((pressed & 1) != 0) ToggleMarks();
        if ((pressed & 2) != 0) { _hud.ToggleDetail(); RefreshDetail(); }
        if ((pressed & 32) != 0) ToggleSettings();
        if ((pressed & 16) != 0) ToggleAuto();
        else if ((pressed & 8) != 0) RequestStep();
    }

    public void OnFrame()
    {
        if (_disposed) return;
        double now = Now;
        try
        {
            var run = RunManager.Instance?.DebugOnlyGetState();
            var profile = run?.Players.Count == 1 ? ModelManager.For(run.Players[0].Character) : null;
            bool active = run != null && profile != null &&
                !run.IsGameOver && NRun.Instance != null && RunManager.Instance!.NetService?.Type ==
                    MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Singleplayer;
            if (!active || profile == null)
            {
                if (_run != null)
                {
                    Stop();
                    ResetEstimate();
                    _run = null;
                    _profile = null;
                    _loading = null;
                    _settings = false;
                    _executed = null;
                    LastScan = null;
                    Invalidate();
                    _hud.SetVisible(false);
                    if (run == null) _scanner.Scan(); // release completed prompts, never inspect a different hero
                }
                return;
            }
            if (!ReferenceEquals(run, _run) || profile != _profile)
            {
                Stop();
                ResetEstimate();
                _run = run;
                _executed = null;
                _settings = _hidden = false;
                _failures = Assist.Failed;
                _hud.SetVisible(true);
                _profile = profile;
                LastScan = null;
                _lastError = "";
                _hud.SetModel(profile.Title);
                _hud.SetBackend(T(profile.ShortZh, profile.TitleEn));
                _loading = Task.Run(() => ModelManager.Load(profile));
                Invalidate();
                _nextScan = 0;
                Buttons();
            }
            Keys();
            _topBar.Enabled = !_hidden && _config.ShowTopbarWinrate && _lastEstimate.HasValue;
            _topBar.Sync(profile == ModelProfile.Forest);
            if (_hidden) return;
            _marks.Update(Math.Clamp((now - _lastTick) / 1000, 0, 0.1));
            _lastTick = now;
            if (_loading is not { IsCompletedSuccessfully: true })
            {
                if (_loading?.Exception is { } loadError)
                    throw loadError.GetBaseException();
                _hud.SetStatus(T($"正在载入{profile.ShortZh}…", $"Loading {profile.TitleEn}…"));
                return;
            }
            if (_failures != Assist.Failed)
            {
                _failures = Assist.Failed;
                Stop(T("操作未完成，请检查当前界面", "Action failed. Check the current screen."));
                Invalidate();
            }
            if (now < _nextScan && !_step && !(_submitted == _generation && (_job?.IsCompleted ?? false))) return;
            _nextScan = now + 160;
            bool step = _step;
            _step = false;
            if (Assist.Running || _settings || !DisplayServer.WindowIsFocused())
            {
                if (!_settings && !DisplayServer.WindowIsFocused() && _auto)
                    Stop(T("窗口失去焦点，自动打牌已暂停", "Window unfocused. Auto-play stopped."));
                if (!_settings) Invalidate();
                return;
            }
            if (NModalContainer.Instance?.OpenModal != null)
            {
                if (_auto) Stop(T("请先处理弹窗", "Resolve the dialog first."));
                Invalidate();
                _hud.SetStatus(T("等待弹窗关闭", "Waiting for dialog"));
                return;
            }
            if (HandleSummary(now, step)) return;
            var scan = LastScan = _scanner.Scan();
            if (scan.State is not (ScanState.Ask or ScanState.Auto) || scan.MapPeek ||
                (NMapScreen.Instance?.IsOpen == true && scan.Decision.Kind != DecisionKind.Map))
            {
                if (_auto && (scan.State is ScanState.NoRun or ScanState.Multiplayer ||
                    scan.MapPeek || scan.Note is "popup" or "paused" or "overlay"))
                    Stop(T("已暂停，请检查当前界面", "Paused. Check the current screen."));
                Invalidate();
                return;
            }
            if (AdvanceDialogue(scan, now, step)) return;
            double start = Now;
            var fresh = FrameSource.Capture(scan, profile);
            if (fresh == null) { Invalidate(); return; }
            var same = fresh.Matches(_shown);
            bool wasReady = _best >= 0;
            if (!same)
            {
                Invalidate();
                _shown = fresh;
                _encodeMs = Now - start;
                _hud.SetContext(fresh.Context);
                _hud.SetStatus(T("计算中…", "Scoring…"));
                _hud.SetModel($"{profile.Title} · v{_loading.Result.Version} · CPU");
                if (fresh.Frame == null)
                {
                    _best = 0;
                    _inferenceMs = 0;
                    _readyAt = Now + Delay();
                    Render();
                }
            }
            Poll(_loading.Result, fresh);
            if (_best < 0) return;
            if (_marks.Enabled && now >= _nextMarks)
            {
                Mark(fresh);
                _nextMarks = now + 450;
            }
            // The mutable scanner has just enumerated a new decision. Only act if both the
            // numeric frame and every underlying source/target match the shown recommendation.
            if (same && ((step && wasReady) || (_auto && now >= _readyAt)))
                Execute(scan, fresh, now, step);
            _lastError = "";
        }
        catch (Exception e)
        {
            var message = e.GetBaseException().Message;
            if (message != _lastError) Log.Error($"Advisor: {e}");
            _lastError = message;
            Invalidate();
            Stop(T("顾问已暂停 · ", "Advisor paused · ") + message);
            _nextScan = now + 1500;
        }
    }

    private void Poll(IModelBackend net, LiveDecision fresh)
    {
        if (_job is { IsCompleted: true } completed)
        {
            _job = null;
            if (_submitted == _generation)
            {
                (_prediction, _inferenceMs) = completed.GetAwaiter().GetResult();
                if (_prediction.WinProbability is { } estimate)
                    _lastEstimate = estimate;
                _best = _prediction.Best;
                _readyAt = Now + Delay();
                Render();
            }
            else if (completed.Exception != null) Log.Warn(completed.Exception.GetBaseException().Message);
        }
        if (_job != null || _best >= 0 || fresh.Frame is not { } frame) return;
        _submitted = _generation;
        _job = Task.Run(() =>
        {
            long start = Stopwatch.GetTimestamp();
            var prediction = net.Evaluate(frame);
            return (prediction, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        });
    }

    private void ResetEstimate()
    {
        _lastEstimate = null;
        _topBar.SetWinRate(null);
        _topBar.Sync(false);
        _hud.SetRunMetrics(null, false, null);
    }

    private void ShowMetrics(double? ms)
    {
        // R36 was supervised only on non-combat decisions with multiple
        // choices. Preserve the last valid estimate across animations and fights.
        bool previous = _lastEstimate.HasValue && _prediction?.WinProbability == null;
        _topBar.SetWinRate(_lastEstimate, previous);
        _hud.SetRunMetrics(_lastEstimate, previous, ms);
    }

    private void Invalidate()
    {
        _generation++;
        _prediction = null;
        _best = -1;
        _nextMarks = 0;
        if (_shown == null) return;
        _shown = null;
        _ranked.Clear();
        _marks.Clear();
        _hud.ClearRows();
        _hud.SetContext("");
        ShowMetrics(null);
        _hud.SetStatus(T("等待下一步", "Waiting for a decision"));
    }

    private double Delay()
    {
        double ms = _shown?.Kind switch
        {
            DecisionKind.Combat when _best >= 0 && _shown.Actions[_best].Verb == Verb.EndTurn => 850,
            DecisionKind.Combat => 540,
            DecisionKind.CardSelect => 650,
            DecisionKind.Map => 1050,
            _ => 940
        };
        return ms * (_config.Pace switch { 0 => 1.7, 2 => 0.55, _ => 1.0 });
    }

    private void Execute(ScanResult scan, LiveDecision fresh, double now, bool manual)
    {
        if (fresh.Matches(_executed))
        {
            if (now - _executedAt < 3500) return;
            if (!manual)
            {
                Stop(T("操作后局面未变化，已暂停", "No change after action. Auto-play stopped."));
                return;
            }
        }
        if (!manual && _recent.Count(d => fresh.Matches(d)) >= 2)
        {
            Stop(T("检测到重复操作，已暂停", "Repeated decisions. Auto-play stopped."));
            return;
        }
        int index = fresh.SourceIndices[_best];
        if (index < 0 || index >= scan.Decision.Actions.Count || !ReferenceEquals(_run, RunManager.Instance.DebugOnlyGetState()))
            return;
        _executed = fresh;
        _executedAt = now;
        if (!manual)
        {
            _recent.Enqueue(fresh);
            if (_recent.Count > 8) _recent.Dequeue();
        }
        if (fresh.Kind == DecisionKind.Combat && fresh.Actions[_best].Payload is CombatOption selected &&
            selected.Choice.Kind != Forestcraft.Obs.ActionKind.FuseCard)
            SelectionHistory.Progress(_run!.Players[0]);
        Assist.Apply(scan.Decision, index);
        if (fresh.Kind == DecisionKind.CardSelect && fresh.Actions[_best].Verb == Verb.Cancel)
            SelectionHistory.Cancel(_run!.CurrentRoom);
        Invalidate();
        _nextScan = now + 220;
    }

    private void Render()
    {
        if (_best < 0 || _shown is not { } view) return;
        bool forced = _prediction == null;
        _hud.SetStatus(forced ? T("按评测规则直接处理", "Direct step under evaluation rules") : null);
        ShowMetrics(forced ? null : _inferenceMs);
        var totals = _prediction?.Totals ?? [1.0];
        int[] order = Enumerable.Range(0, totals.Length).Where(i => _prediction == null || _prediction.Classes[i] == i)
            .OrderByDescending(i => i == _best).ThenByDescending(i => totals[i]).ThenBy(i => i).ToArray();
        _ranked.Clear();
        var rows = new List<HudRow>();
        foreach (int i in order.Take(_config.Rows))
        {
            int count = _prediction?.Classes.Count(c => c == i) ?? 1;
            string label = view.Labels[i] + (count > 1 ? $" ×{count}" : "");
            double delta = Math.Log(Math.Max(1e-30, totals[i])) - Math.Log(totals[_best]);
            rows.Add(new HudRow { Text = label, Best = i == _best, Prob = totals[i], DeltaLogit = delta });
            if (_ranked.Count < 3 && totals[i] > 0.001) _ranked.Add((i, totals[i]));
        }
        string footer = _profile == ModelProfile.Rune
            ? T($"共 {view.Actions.Length} 项 · 观测 {_encodeMs:F1} ms", $"{view.Actions.Length} actions · encode {_encodeMs:F1} ms")
            : T($"共 {view.Actions.Length} 项 · 合并后 {order.Length} 项 · 观测 {_encodeMs:F1} ms",
            $"{view.Actions.Length} actions · {order.Length} groups · encode {_encodeMs:F1} ms");
        _hud.SetRows(rows, [], "", footer);
        _nextMarks = 0;
    }

    private void Mark(LiveDecision view) =>
        _marks.Set(view.Kind, view.Actions, view.Selection?.Context.Kind ?? CardSelectKind.Unknown,
            view.Picked, view.Selection, _ranked, false);

    private bool AdvanceDialogue(ScanResult scan, double now, bool step)
    {
        if (scan.Decision.Kind != DecisionKind.Event || NRun.Instance?.EventRoom?.Layout is not NAncientEventLayout ancient ||
            ancient._dialogueHitbox is not NClickableControl hit || !Assist.Clickable(hit)) return false;
        Invalidate();
        _hud.SetStatus(T("继续对话", "Advance dialogue"));
        if ((step || _auto) && now >= _dialogAt)
        {
            _dialogAt = now + 650;
            hit.EmitSignal(NClickableControl.SignalName.Released, hit);
        }
        return true;
    }

    private bool HandleSummary(double now, bool step)
    {
        if (NCapstoneContainer.Instance?.CurrentCapstoneScreen is not NSimpleCardsViewScreen view)
        {
            _summary = null;
            return false;
        }
        Invalidate();
        _hud.SetStatus(T("确认卡牌展示", "Confirm card summary"));
        if (!ReferenceEquals(view, _summary))
        {
            _summary = view;
            _dialogAt = now + 1600;
        }
        if ((step || (_auto && now >= _dialogAt)) &&
            view.GetNodeOrNull<NButton>("ConfirmButton") is { } button && Assist.Clickable(button))
        {
            _dialogAt = now + 2500;
            button.ForceClick();
        }
        return true;
    }
}
