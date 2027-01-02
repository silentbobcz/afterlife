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

/// <summary>Apply, recovery and launching the game.</summary>
public sealed partial class MainViewModel
{
    /// <summary>Asks before writing to the game (deck).</summary>
    [RelayCommand]
    private Task ApplyChanges() => RunUiAsync(async () =>
    {
        if (_overview is null) return;
        var name = SelectedProfile?.Name ?? "";
        // a mod without files of its own brings nothing in and takes nothing out
        var added = _overview.Mods.Count(m => m.Wanted && !m.InGame && m.State != ModState.NoOwnFiles);
        var removed = _overview.Mods.Count(m => !m.Wanted && m.InGame && m.State != ModState.Off);
        // another version of a mod: one package in, one out, but one mod for the user
        var swapped = _overview.Mods.Count(m => m.Wanted && !m.InGame && m.State == ModState.PendingUpdate);
        added -= swapped;
        removed -= Math.Min(swapped, removed);
        var lines = new List<string>();
        if (swapped > 0) lines.Add(I18n.Format($"↻ {Plural.Of(swapped, "mod")} in another version"));
        if (added > 0) lines.Add(I18n.Format($"+ {Plural.Of(added, "mod")} into the game"));
        if (removed > 0) lines.Add(I18n.Format($"− {Plural.Of(removed, "mod")} out of the game"));
        // mods held back because a framework they need is off lose their files too; name the reason
        var heldBack = _overview.Preview.Snapshot.Issues
            .Where(i => i.Kind == IssueKind.MissingRequirement && i.Severity == Severity.Blocking && i.PackageId is not null
                        && _overview.Preview.Plan.Steps.Any(s => s.Kind == StepKind.Remove && s.Owner == i.PackageId))
            .GroupBy(i => i.Capability ?? "?").ToList();
        foreach (var g in heldBack)
            lines.Add(I18n.Format($"− {Plural.Of(g.Count(), "mod")} held back: {Capabilities.DisplayName(g.Key)} is off, so their files leave the game too"));
        if (_overview.OrderIsCustom) lines.Add(I18n.Text("load order from the list (modlist.txt)"));
        lines.AddRange(TwinWarnings()); // two versions of one mod would go into the game
        foreach (var n in LeavingCore().Select(c => c.Name)) lines.Add(I18n.Format($"{n}: files it made itself (logs, settings) go to the library, restorable"));
        var msg = IsModsOff
            ? I18n.Text("Every mod AFTERLIFE put in the game will be taken out. Manually installed mods stay.")
            : I18n.Format($"Load {name} to the deck? Only files AFTERLIFE knows are written; every file is verified afterwards.");
        lines.AddRange(_overview.ReviewLines.Skip(1));
        var compare = _overview.Mods.FirstOrDefault(m => m.Wanted && m.Patch.Support != GameSupport.Supported
            && _modRows?.VersionsOf(m.Package.ModId).Count > 1 && !_overview.Status.Selected.IsLocked(m.Package.ModId));
        var dialog = new ConfirmVm(IsModsOff ? I18n.Text("SWITCH THE GAME TO MODS OFF?") : I18n.Format($"LOAD {name.ToUpperInvariant()} TO THE DECK?"),
            msg + " " + GameDetails, IsModsOff ? I18n.Text("MODS OFF") : I18n.Text("LOAD TO DECK"), lines: lines, linesTitle: I18n.Text("CHANGES AND FILE CHECKS"))
            { CancelLabel = compare is null ? I18n.Text("Cancel") : I18n.Text("Compare files"), AbortLabel = compare is null ? null : I18n.Text("Cancel") };
        if (!await AskAsync(dialog))
        {
            if (!dialog.Aborted && compare != null && Mods.FirstOrDefault(m => m.PackageId == compare.Package.PackageId) is { } row)
                OpenVersions(row);
            return;
        }
        await ApplyCoreAsync(PlanDecisions.None);
    });

    [RelayCommand]
    private Task Preview() => RunUiAsync(async () =>
    {
        var r = await _host.RunAsync(c => c.Preview());
        Overlay = new PlanPreviewVm(SelectedProfile?.Name ?? "", r, id => _overview?.Mods.FirstOrDefault(m => m.Package.PackageId == id)?.Package.ModName)
            { CloseCommand = new RelayCommand(() => Overlay = null) };
    });

    /// <summary>Core mods that the next apply takes out of the game; one that only changes its version stays.</summary>
    private List<(string Capability, string Name)> LeavingCore()
    {
        if (_overview is null) return [];
        return _overview.Mods.Where(m => m.IsCore && m.InGame && (!m.Wanted || IsModsOff))
            .SelectMany(m => m.Package.Provides.Where(c => c.StartsWith("framework:", StringComparison.Ordinal)))
            .Where(c => IsModsOff || !_overview.Mods.Any(m => m.Wanted && m.Package.Provides.Contains(c)))
            .Distinct().Select(c => (c, Capabilities.DisplayName(c))).ToList();
    }

    /// <summary>After a core mod left the game, its own runtime files are moved aside (restorable).</summary>
    private async Task<List<string>> CleanLeftoversAsync(IEnumerable<string> capabilities)
    {
        var lines = new List<string>();
        foreach (var cap in capabilities.Distinct())
        {
            try
            {
                var r = await _host.RunAsync(c => c.CleanLeftovers(cap));
                if (r is { Moved: > 0 }) lines.Add(I18n.Format($"{Capabilities.DisplayName(cap)}: moved {Plural.Of(r.Moved, "file")} it made itself to the library (restore in Scan manual mods)."));
            }
            catch (Exception ex) when (IsExpected(ex)) { lines.Add(I18n.Format($"{Capabilities.DisplayName(cap)}: its own files stayed in the game ({ex.Message}).")); }
        }
        return lines;
    }

    private async Task ApplyCoreAsync(PlanDecisions decisions)
    {
        var leaving = LeavingCore().Select(c => c.Capability).ToList();
        IsOperating = true;
        CanApply = false;
        CanLaunch = false;
        BeginBreach(I18n.Format($"WRITING · {SelectedProfile?.Name}"), _overview?.PendingChanges ?? 0);
        SetPhase(DeployPhase.Preparing, 0, 0);
        try
        {
            var progress = DeployProgressSink();
            var r = await _host.RunAsync(c => c.Apply(null, decisions, progress));
            if (r.Succeeded)
            {
                SetPhase(DeployPhase.Done, 0, 0);
                EndBreach(true, r.Execution is null ? I18n.Text("nothing to write") : I18n.Format($"{Plural.Of(r.Execution.StepsApplied, "change")} verified"));
                var done = new List<string> { r.Message == "already deployed" ? I18n.Text("The game already matches this profile.") : I18n.Text("Done. The game matches the profile and every file was verified.") };
                done.AddRange(await CleanLeftoversAsync(leaving));
                await FixerAfterApplyAsync();
                if (await _host.RunAsync(CrashHunter.FinishReturn)) done.Add(I18n.Text("Crash Hunter · original profile restored."));
                SayLines(done, Tone.Ok);
                ScanCompleted?.Invoke();
            }
            else if (r.Execution is not null)
            {
                PhaseFailed();
                EndBreach(false, I18n.Text("recovery needed"));
                Say(I18n.Text("The change did not finish: ") + r.Message, Tone.Block);
            }
            else
            {
                PhaseIdle();
                CancelBreach();
                var modified = r.Preview?.Plan.Blockers.Where(b => b.Kind == IssueKind.ModifiedManagedFile && b.Path is not null).ToList() ?? [];
                if (modified.Count > 0 && decisions.DiscardChangesPathKeys.Count == 0)
                {
                    string NameOf(string? id) => _overview?.Mods.FirstOrDefault(m => m.Package.PackageId == id)?.Package.ModName ?? I18n.Text("Other files");
                    var items = await AskAsync(new DecisionsVm(modified.Select(b => (b.Path!, NameOf(b.PackageId)))));
                    if (items is null) { Say(I18n.Text("Nothing was changed."), Tone.Neutral); return; }
                    var keep = items.Where(i => i.Keep).Select(i => i.Path).ToList();
                    var discard = items.Where(i => !i.Keep).Select(i => GamePath.Parse(i.Path).Key).ToHashSet();
                    if (keep.Count > 0) await _host.RunAsync(c => c.CaptureChanges(keep));
                    await ApplyCoreAsync(new PlanDecisions(discard));
                    return;
                }
                Say(I18n.Text("Nothing was changed: ") + r.Message.Replace("blocked: ", ""), Tone.Block);
            }
        }
        catch (InstallBusyException ex)
        {
            PhaseIdle();
            CancelBreach();
            Say(ex.Message, Tone.Warn);
        }
        catch
        {
            PhaseFailed();
            EndBreach(false, I18n.Text("stopped"));
            throw;
        }
        finally
        {
            IsOperating = false;
            await RefreshAsync();
        }
    }

    [RelayCommand]
    private Task RecoverFinish() => RecoverAsync(RecoveryChoice.Finish);

    [RelayCommand]
    private Task RecoverReturn() => RecoverAsync(RecoveryChoice.ReturnToPreviousGeneration);

    private Task RecoverAsync(RecoveryChoice choice) => RunUiAsync(async () =>
    {
        IsOperating = true;
        BeginBreach(choice == RecoveryChoice.Finish ? I18n.Text("RECOVERY · finishing") : I18n.Text("RECOVERY · returning"), 0);
        try
        {
            var progress = DeployProgressSink();
            var (outcome, follow) = await _host.RunAsync(c => c.Recover(choice, progress));
            EndBreach(follow.Succeeded && outcome.UnknownPaths.Count == 0, follow.Succeeded ? I18n.Text("state verified") : I18n.Text("needs attention"));
            if (outcome.UnknownPaths.Count > 0)
                Say(I18n.Format($"Recovered the record, but {Plural.Of(outcome.UnknownPaths.Count, "file")} {Plural.Word(outcome.UnknownPaths.Count, "has unknown content and was", "have unknown content and were")} left untouched: {string.Join(", ", outcome.UnknownPaths.Take(3))}. Check them in Inbox."), Tone.Warn);
            else if (follow.Succeeded) { SetPhase(DeployPhase.Done, 0, 0); Say(I18n.Text("Recovered. The game is in a known, verified state."), Tone.Ok); }
            else { PhaseFailed(); Say(I18n.Text("Recovery needs attention: ") + follow.Message, Tone.Block); }
        }
        finally
        {
            IsOperating = false;
            await RefreshAsync();
        }
    });

    [RelayCommand]
    private Task Launch() => LaunchCoreAsync(false);

    [RelayCommand]
    private Task LaunchAnyway() => RunUiAsync(async () =>
    {
        var ok = await AskAsync(new ConfirmVm(I18n.Text("LAUNCH ANYWAY?"),
            I18n.Text("The game was updated since you last reviewed it. Mods may crash or behave oddly until they are updated. Nothing will be switched off."),
            I18n.Text("LAUNCH ANYWAY")));
        if (ok) await LaunchCoreAsync(true);
    });

    private Task LaunchCoreAsync(bool allowChangedBuild) => RunUiAsync(async () =>
    {
        // REDmods are compiled by redMod.exe and need -modded
        var mods = await _host.RunAsync(c => c.DeployedRedMods());
        var args = "--launcher-skip";
        string? note = null;
        if (mods.Count > 0)
        {
            Say(I18n.Format($"Deploying {Plural.Of(mods.Count, "REDmod")}… this can take a few minutes the first time."), Tone.Info);
            IsOperating = true;
            RedModResult r;
            try { r = await _host.RunAsync(c => c.DeployRedMods()); }
            finally { IsOperating = false; }
            if (r.LaunchModded) args += " -modded";
            else if (r.Outcome == RedModOutcome.Failed)
            {
                var go = await AskAsync(new ConfirmVm(I18n.Text("REDMOD DEPLOY FAILED"), r.Message + I18n.Text(" Start the game without the REDmods?"), I18n.Text("START WITHOUT REDMODS"), false,
                    mods.Select(m => "mods/" + m).ToList(), null, true, "REDMODS"));
                if (!go) { Say(r.Message, Tone.Block); return; }
            }
            note = r.Outcome == RedModOutcome.ToolMissing ? r.Message : r.Outcome == RedModOutcome.Deployed ? r.Message + "." : null;
        }
        await _host.RunAsync(c => c.LaunchGame(args, allowChangedBuild));
        _redscriptLaunchedAt = DateTimeOffset.UtcNow; // the script log of this session is checked on return (MainViewModel.Redscript.cs)
        if (note is null) Say(I18n.Text("Wake up, choom. The game is starting."), Tone.Ok);
        else SayLines([I18n.Text("Wake up, choom. The game is starting."), note], Tone.Ok);
    });

    [RelayCommand]
    private Task AcknowledgeBuild() => RunUiAsync(async () =>
    {
        var ok = await AskAsync(new ConfirmVm(I18n.Text("MARK BUILD AS REVIEWED?"),
            I18n.Text("Confirm that you checked your mods for the new game version (for example on their Nexus pages). This only removes the warning; nothing else changes."),
            I18n.Text("MARK AS REVIEWED")));
        if (!ok) return;
        await _host.RunAsync(c => c.AcknowledgeBuild());
        await RefreshAsync();
    });

    [RelayCommand]
    private Task SwitchToModsOff() => RunUiAsync(async () =>
    {
        if (_overview != null && FileReview.RemovalAdvice(_overview.Mods) is { Count: > 0 } advice &&
            !await AskAsync(new ConfirmVm(I18n.Text("BEFORE MODS OFF"), I18n.Text("Check location instructions before taking these files out."), I18n.Text("MODS OFF"), lines: advice))) return;
        await _host.RunAsync(c => c.SelectProfile(ProfileState.ModsOffId));
        await RefreshAsync();
        await ApplyCoreAsync(PlanDecisions.None);
    });
}
