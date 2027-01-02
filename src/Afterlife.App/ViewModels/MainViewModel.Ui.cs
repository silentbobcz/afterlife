using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using Afterlife.App.Services;
using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>Overlays, notices, toasts and the BREACH progress panel.</summary>
public sealed partial class MainViewModel
{
    private System.Windows.Threading.DispatcherTimer? _toastTimer;

    /// <summary>Short notice at the bottom of the window that disappears after 2 seconds.</summary>
    public void ShowToast(string text)
    {
        Toast = text;
        _toastTimer ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _toastTimer.Stop();
        _toastTimer.Tick -= ToastTick;
        _toastTimer.Tick += ToastTick;
        _toastTimer.Start();
    }

    private void ToastTick(object? sender, EventArgs e) { _toastTimer?.Stop(); Toast = null; }

    public void CopyToClipboard(string text) => CopyToClipboard(text, I18n.Format($"Copied to clipboard: {text}"));

    /// <summary>Copies <paramref name="text"/> and shows <paramref name="shown"/> instead of the text (for long texts).</summary>
    public void CopyToClipboard(string text, string shown)
    {
        try { System.Windows.Clipboard.SetText(text); ShowToast(shown); }
        catch (System.Runtime.InteropServices.ExternalException) { ShowToast(I18n.Text("The clipboard is busy; try again.")); }
    }

    [RelayCommand] private void DismissNotice() { Notice = null; NoticeLines.Clear(); }
    private async Task<T> AskAsync<T>(OverlayVm vm, Func<OverlayVm, Task<T>> result)
    {
        var previous = Overlay;
        Overlay = vm;
        try { return await result(vm); }
        finally { Overlay = previous; }
    }

    private Task<bool> AskAsync(ConfirmVm vm) => AskAsync(vm, v => ((ConfirmVm)v).Result);

    private Task<string?> AskAsync(TextPromptVm vm) => AskAsync(vm, v => ((TextPromptVm)v).Result);

    private Task<string?> AskAsync(VariantChoiceVm vm) => AskAsync(vm, v => ((VariantChoiceVm)v).Result);

    private Task<IReadOnlyList<FomodChoice>?> AskAsync(FomodVm vm) => AskAsync(vm, v => ((FomodVm)v).Result);

    private Task<IReadOnlyList<DecisionItemVm>?> AskAsync(DecisionsVm vm) => AskAsync(vm, v => ((DecisionsVm)v).Result);

    private void Say(string text, Tone tone) => SayLines([text], tone);

    /// <summary>Each item on its own line; long reports are cut to 12 lines.</summary>
    private void SayLines(IReadOnlyList<string> lines, Tone tone)
    {
        NoticeLines.Clear();
        var shown = lines.Count > 12 ? lines.Take(11).Append(I18n.Format($"  … and {lines.Count - 11} more")).ToList() : lines.ToList();
        foreach (var l in shown) NoticeLines.Add(l);
        Notice = string.Join("\n", shown);
        NoticeTone = tone;
        ActivityLog.Write(tone == Tone.Block ? "error" : "notice", string.Join("\n", lines));
    }

    private void BeginBreach(string title, int total)
    {
        _breachRun++;
        BreachLines.Clear();
        BreachTitle = title;
        BreachTone = Tone.Info;
        BreachDone = 0;
        BreachTotal = Math.Max(total, 1);
        BreachActive = true;
        ShowBreach = true;
        AddBreachLine(I18n.Text("> JACKING INTO GAME FOLDER"), Tone.Neutral);
    }

    private void AddBreachLine(string text, Tone tone)
    {
        BreachLines.Add(new LineVm(text, "", tone));
        while (BreachLines.Count > 9) BreachLines.RemoveAt(0);
    }

    private async void EndBreach(bool ok, string detail)
    {
        var run = _breachRun;
        BreachActive = false;
        BreachDone = BreachTotal;
        BreachTone = ok ? Tone.Ok : Tone.Block;
        BreachTitle = ok ? I18n.Format($"ACCESS GRANTED · {detail}") : I18n.Format($"BREACH INTERRUPTED · {detail}");
        AddBreachLine(ok ? I18n.Text("✓ VERIFIED") : I18n.Text("× STOPPED · nothing unknown was overwritten"), ok ? Tone.Ok : Tone.Block);
        await Task.Delay(ok ? 1600 : 4500);
        if (run == _breachRun) ShowBreach = false;
    }

    private void CancelBreach()
    {
        _breachRun++;
        BreachActive = false;
        ShowBreach = false;
    }

    private static string Verb(StepKind? k) => k switch
    {
        StepKind.Add => I18n.Text("WRITE  "),
        StepKind.Replace => I18n.Text("INJECT "),
        StepKind.Remove => I18n.Text("PURGE  "),
        _ => I18n.Text("SYNC   "),
    };

    /// <summary>
    /// Progress of a deployment for the footer and the BREACH panel. Call on the UI thread. A step is reported at
    /// most twenty times a second (thousands of files would otherwise queue thousands of redraws); the change of a
    /// phase and the last step always get through.
    /// </summary>
    private IProgress<DeployProgress> DeployProgressSink() =>
        new ThrottledDeployProgress(new Progress<DeployProgress>(p => SetPhase(p.Phase, p.Done, p.Total, p.Path, p.Kind)));

    private sealed class ThrottledDeployProgress(IProgress<DeployProgress> inner) : IProgress<DeployProgress>
    {
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private long _next;

        public void Report(DeployProgress p)
        {
            var always = p.Phase != DeployPhase.Applying || p.Done >= p.Total;
            if (!always && _clock.ElapsedMilliseconds < _next) return;
            _next = _clock.ElapsedMilliseconds + 50;
            inner.Report(p);
        }
    }

    private void SetPhase(DeployPhase phase, int done, int total, string? path = null, StepKind? kind = null)
    {
        if (ShowBreach)
        {
            if (total > 0) { BreachTotal = total; BreachDone = done; }
            if (path is not null) AddBreachLine($"> {Verb(kind)} {path}", kind == StepKind.Remove ? Tone.Warn : Tone.Info);
            else if (phase == DeployPhase.Verifying) AddBreachLine(I18n.Text("> VERIFY  hashes of every written file"), Tone.Neutral);
        }
        var profile = SelectedProfile?.Name ?? "";
        switch (phase)
        {
            case DeployPhase.Preparing:
                PhaseTitle = I18n.Format($"PREPARING · {profile}"); PhaseTone = Tone.Info;
                Seg1 = Tone.Info; Seg2 = Tone.Neutral; Seg3 = Tone.Neutral; Seg2Label = I18n.Text("Applying");
                break;
            case DeployPhase.Applying:
                PhaseTitle = I18n.Format($"APPLYING · {profile}"); PhaseTone = Tone.Info;
                Seg1 = Tone.Ok; Seg2 = Tone.Info; Seg3 = Tone.Neutral; Seg2Label = total > 0 ? I18n.Format($"Applying {done}/{total}") : I18n.Text("Applying");
                break;
            case DeployPhase.Verifying:
                PhaseTitle = I18n.Format($"VERIFYING · {profile}"); PhaseTone = Tone.Info;
                Seg1 = Tone.Ok; Seg2 = Tone.Ok; Seg3 = Tone.Info;
                break;
            case DeployPhase.Done:
                PhaseTitle = I18n.Format($"VERIFIED · {profile}"); PhaseTone = Tone.Ok;
                Seg1 = Tone.Ok; Seg2 = Tone.Ok; Seg3 = Tone.Ok; Seg2Label = I18n.Text("Applying");
                break;
        }
    }

    private void PhaseIdle()
    {
        PhaseTitle = I18n.Text("READY"); PhaseTone = Tone.Neutral;
        Seg1 = Seg2 = Seg3 = Tone.Neutral; Seg2Label = I18n.Text("Applying");
    }

    private void PhaseFailed()
    {
        PhaseTitle = I18n.Text("STOPPED · recovery needed"); PhaseTone = Tone.Block;
        if (Seg2 == Tone.Info) Seg2 = Tone.Block; else if (Seg3 == Tone.Info) Seg3 = Tone.Block; else Seg1 = Tone.Block;
    }

    private BusyCounter? _busy;

    /// <summary>True while at least one action started through <see cref="RunUiAsync"/> runs; overlapping actions count.</summary>
    public bool IsBusy => _busy?.IsBusy == true;

    /// <summary>Marks the window busy until the returned scope is disposed; use with <c>using</c>.</summary>
    private IDisposable BusyScope()
    {
        if (_busy is null)
        {
            _busy = new BusyCounter();
            _busy.Changed += OnBusyChanged;
        }
        return _busy.Enter();
    }

    /// <summary>Raised only when the first action starts or the last one ends; always delivered on the UI thread.</summary>
    private void OnBusyChanged()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) OnPropertyChanged(nameof(IsBusy));
        else dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(IsBusy)));
    }

    private async Task RunUiAsync(Func<Task> work)
    {
        using var busy = BusyScope();
        try { await work(); }
        catch (Exception ex) when (IsExpected(ex)) { Say(ex.Message, Tone.Block); }
    }

    /// <summary>Footer link to the website with the full guide, kept in plain sight.</summary>
    [RelayCommand]
    private void OpenWebsite() => AppLinks.Open(AppLinks.Website);
}
