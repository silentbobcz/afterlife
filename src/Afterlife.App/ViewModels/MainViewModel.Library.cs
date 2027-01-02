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

/// <summary>Enable/disable, conflicts, multi-selection and bulk actions, Scan manual mods actions.</summary>
public sealed partial class MainViewModel
{
    private IReadOnlyList<ModRowVm> _multi = [];

    private async Task OnWantChangedAsync(ModRowVm row, bool want)
    {
        if (IsOperating) { row.ResetWant(!want); return; }
        try
        {
            var ids = await WithRelatedAsync([row.PackageId], want);
            if (ids is null) { row.ResetWant(!want); return; }
            // another version of the same mod is on: offer to switch it off
            var twinsOff = want ? await OtherVersionsToSwitchOffAsync(row.PackageId) : [];
            if (twinsOff is null) { row.ResetWant(!want); return; } // Cancel → nothing changes
            if (twinsOff.Count > 0) await _host.RunAsync(c => c.SetEnabledMany(c.SelectedProfile.Id, twinsOff, false));
            if (ids.Count == 1) await _host.RunAsync(c => c.SetEnabled(row.PackageId, want));
            else
            {
                await _host.RunAsync(c => c.SetEnabledMany(c.SelectedProfile.Id, ids, want));
                Say(want ? I18n.Format($"{row.Name} and {Plural.Of(ids.Count - 1, "mod")} it needs {Plural.Word(ids.Count - 1, "is", "are")} in the profile. Apply to put them in the game.")
                         : I18n.Format($"{row.Name} and {ids.Count - 1} related {Plural.Word(ids.Count - 1, "mod")} {Plural.Word(ids.Count - 1, "is", "are")} switched off. Apply to remove them from the game."), Tone.Info);
            }
            await RefreshAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            row.ResetWant(!want);
            Say(ex.Message, Tone.Block);
        }
    }

    public Task SetWantAsync(string packageId, bool want) => RunUiAsync(async () =>
    {
        var ids = await WithRelatedAsync([packageId], want);
        if (ids is null) return;
        await _host.RunAsync(c => c.SetEnabledMany(c.SelectedProfile.Id, ids, want));
        await RefreshAsync();
    });

    /// <summary>
    /// Switching on asks to switch on the needed mods that are off. Switching off asks to switch off the
    /// switched-on mods that need it and, separately, the mods only it needed; it also lists what it needs and
    /// stays on. Returns the ids to change, or null when cancelled.
    /// </summary>
    /// <param name="offerRequirements">false: switching off asks only about the dependents (collections ask about the rest themselves).</param>
    private async Task<IReadOnlyList<string>?> WithRelatedAsync(IReadOnlyList<string> ids, bool on, bool offerRequirements = true)
    {
        if (_overview is null || IsModsOff) return ids;
        if (!on) return await WithRelatedOffAsync(ids, offerRequirements);
        var related = OverviewBuilder.InactiveRequirements(_overview, ids);
        if (related.Count == 0) return ids;
        var vm = new ConfirmVm(I18n.Text("ALSO SWITCH ON WHAT IT NEEDS?"),
            I18n.Format($"{SubjectOf(ids)} needs {Plural.Of(related.Count, "mod")} that {Plural.Word(related.Count, "is", "are")} in your library but switched off in this profile. Without {Plural.Word(related.Count, "it", "them")} it may not work."),
            I18n.Text("SWITCH ON"), false, related.Select(r => I18n.Format($"{r.Name}   · needed by {r.NeededBy}")).ToList(),
            I18n.Format($"Also switch on the {related.Count} needed {Plural.Word(related.Count, "mod")}"), true, I18n.Text("NEEDED, NOW OFF"));
        if (!await AskAsync(vm)) return null;
        return vm.OptionChecked ? ids.Concat(related.Select(r => r.PackageId)).Distinct().ToList() : ids;
    }

    /// <summary>
    /// Three parts: what will stop working (ticked: switch it off too), what is not needed any more (unticked) and
    /// what stays on. The last two are computed from what really goes off, again whenever the first box changes.
    /// </summary>
    private async Task<IReadOnlyList<string>?> WithRelatedOffAsync(IReadOnlyList<string> ids, bool offerRequirements)
    {
        var o = _overview!;
        var dependents = OverviewBuilder.ActiveDependents(o, ids);
        SwitchOffParts Compute(bool withDependents) => offerRequirements
            ? SwitchOffPlanner.Parts(o, ids, dependents, withDependents)
            : new SwitchOffParts([], []);
        var parts = Compute(true);
        if (dependents.Count == 0 && parts.Unneeded.Count == 0 && parts.Kept.Count == 0) return ids;
        var subject = SubjectOf(ids);
        var many = NamesOf(ids).Count != 1;
        var n = dependents.Count;
        var it = many ? I18n.Text("them") : I18n.Text("it");
        ConfirmVm? vm = null;
        vm = new ConfirmVm(I18n.Format($"SWITCH OFF {TitleSubjectOf(ids)}?"), I18n.Format($"{subject} will be switched off in this profile."), I18n.Text("SWITCH OFF"), false,
            dependents.Select(r => I18n.Format($"{r.Name}   · needs {r.NeededBy}")).ToList(),
            n == 0 ? null : n == 1 ? I18n.Text("Switch off this mod too") : I18n.Format($"Switch off these {n} mods too"), true,
            n > 0 ? I18n.Text("WILL STOP WORKING") : null)
        {
            LinesNote = n == 0 ? null
                : n == 1 ? I18n.Format($"This mod needs {subject}. Without {it}, it may not work or may show errors in game.")
                : I18n.Format($"These {n} mods need {subject}. Without {it}, they may not work or may show errors in game."),
            ExtraTitle = I18n.Text("NOT NEEDED ANY MORE"),
            InfoTitle = I18n.Text("STAYS ON"),
            OptionChanged = () =>
            {
                parts = Compute(vm!.OptionChecked);
                ShowSwitchOffParts(vm!, parts, subject, many);
            },
        };
        ShowSwitchOffParts(vm, parts, subject, many);
        if (!await AskAsync(vm)) return null;
        parts = Compute(vm.OptionChecked); // exactly what the dialog showed when confirmed
        IEnumerable<string> result = ids;
        if (vm.OptionChecked) result = result.Concat(dependents.Select(r => r.PackageId));
        if (vm.ExtraOptionChecked) result = result.Concat(parts.Unneeded.Select(r => r.PackageId));
        return result.Distinct().ToList();
    }

    /// <summary>Fills the parts NOT NEEDED ANY MORE and STAYS ON of the switch-off dialog.</summary>
    private static void ShowSwitchOffParts(ConfirmVm vm, SwitchOffParts parts, string subject, bool many)
    {
        var u = parts.Unneeded.Count;
        var k = parts.Kept.Count;
        vm.ExtraLines = parts.Unneeded.Select(r => I18n.Format($"{r.Name}   · only needed by {r.NeededBy}")).ToList();
        vm.ExtraOptionLabel = u == 1 ? I18n.Text("Also switch off this mod") : I18n.Format($"Also switch off these {u} mods");
        vm.ExtraNote = (many ? I18n.Format($"{subject} were the only switched-on mods that needed ") : I18n.Format($"{subject} was the only switched-on mod that needed "))
            + (u == 1 ? I18n.Text("this mod. Nothing else needs it now.") : I18n.Format($"these {u} mods. Nothing else needs them now."))
            + I18n.Text(" Core mods always stay on.");
        vm.InfoLines = parts.Kept.Select(r => $"{r.Name}   · {r.What}").ToList();
        vm.InfoNote = $"{subject} {(many ? I18n.Text("need") : I18n.Text("needs"))} "
            + (k == 1 ? I18n.Text("this mod, but other switched-on mods use it too, so it stays on.")
                      : I18n.Format($"these {k} mods, but other switched-on mods use them too, so they stay on."));
    }

    private List<string> NamesOf(IReadOnlyList<string> ids) =>
        _overview!.Mods.Where(m => ids.Contains(m.Package.PackageId)).Select(m => m.Package.ModName).ToList();

    private string SubjectOf(IReadOnlyList<string> ids)
    {
        var names = NamesOf(ids);
        return names.Count == 1 ? names[0] : I18n.Format($"{names.Count} mods");
    }

    /// <summary>The subject for a dialog title: upper case, a long mod name cut to about 30 characters.</summary>
    private string TitleSubjectOf(IReadOnlyList<string> ids)
    {
        var names = NamesOf(ids);
        if (names.Count != 1) return I18n.Format($"{names.Count} MODS");
        var name = names[0].Length <= 30 ? names[0] : names[0][..29].TrimEnd() + "…";
        return name.ToUpperInvariant();
    }

    public Task OverrideRequirementsAsync(string packageId, IReadOnlyList<string> capabilities) => RunUiAsync(async () =>
    {
        var ok = await AskAsync(new ConfirmVm(I18n.Text("ENABLE ANYWAY?"),
            I18n.Text("The mod will be deployed although a requirement is missing. It may not work and can show errors in game. This is shown as a warning until the requirement is in the profile."),
            I18n.Text("ENABLE ANYWAY")));
        if (!ok) return;
        await _host.RunAsync(c => c.UpdateSelected(p => capabilities.Aggregate(p, (q, cap) => q.WithOverride(packageId, cap))));
        await RefreshAsync();
    });

    /// <summary>This mod wins the given conflicts (all of them, or the files of one winner), with one click.</summary>
    public Task SetWinnersAsync(IReadOnlyList<string> paths, string packageId, string name, string? status = null) => RunUiAsync(async () =>
    {
        await _host.RunAsync(c => c.UpdateSelected(p => paths.Aggregate(p, (acc, path) => acc.WithWinner(GamePath.Parse(path).Key, packageId))));
        await RefreshAsync();
        var text = status ?? I18n.Format($"{name} now wins {paths.Count} conflicting {Plural.Word(paths.Count, "file")}. Apply to update the game.");
        var left = StillInConflict(packageId);
        if (left is null) Say(text, Tone.Info);
        else Say(text + " " + ConflictGrouping.StillUndecided(left.Package.ModName, left.Conflicts), Tone.Warn);
    });

    public Task SetWinnerAsync(string path, string packageId) => RunUiAsync(async () =>
    {
        await _host.RunAsync(c => c.UpdateSelected(p => p.WithWinner(GamePath.Parse(path).Key, packageId)));
        await RefreshAsync();
        var left = StillInConflict(packageId);
        if (left is null) Say(ConflictGrouping.WinnerChosen, Tone.Info);
        else Say(ConflictGrouping.WinnerChosenStatus(left.Package.ModName, left.Conflicts, stillInConflict: true), Tone.Warn);
    });

    /// <summary>The mod when it is still in conflict after a winner choice, so the status can say what is left.</summary>
    private ModOverview? StillInConflict(string packageId) =>
        _overview?.Mods.FirstOrDefault(m => m.Package.PackageId == packageId && ModFilter.NeedsConflict(m));

    public Task RemoveFromLibraryAsync(string packageId, string name) => DeleteManyAsync([packageId]);

    /// <summary>DISCARD IMPORT: this one version only; the other versions of the mod stay.</summary>
    public Task DiscardVersionAsync(string packageId) => DeleteManyAsync([packageId], allVersions: false);

    /// <summary>
    /// One question, then everything: switched off in every profile, taken out of the game (deck) and deleted
    /// From the library. Core mods also list the mods that need them.
    /// </summary>
    /// <param name="allVersions">Every version of the mods, as the question lists them; false deletes exactly the given packages.</param>
    private Task DeleteManyAsync(IReadOnlyCollection<string> given, bool allVersions = true) => RunUiAsync(async () =>
    {
        if (_overview is null || given.Count == 0) return;
        var rows = allVersions ? WithAllVersions(_overview, given) : _overview.Mods.Where(m => given.Contains(m.Package.PackageId)).ToList();
        if (rows.Count == 0) return;
        var ids = rows.Select(r => r.Package.PackageId).ToList();
        // the versions of one mod are one mod in the texts
        var mods = rows.GroupBy(r => ModKey(r.Package), StringComparer.Ordinal).ToList();
        if (allVersions && mods.Count == 1 && rows[0].Package.LayerOfModId is null &&
            rows[0].Package.ModId.StartsWith("fixer-", StringComparison.Ordinal))
        {
            var profile = _overview.Status.Selected;
            var protection = await _host.RunAsync(c => RestorePoints.ExplainProtection(c.Store, ids));
            if (protection.Reason is { } why)
            {
                if (protection.Hunting)
                    Say(I18n.Format($"{why} Finish the Crash Hunter test before removing this mod."), Tone.Warn);
                else if (profile.IsLocked(rows[0].Package.ModId))
                    Say(I18n.Format($"{why} Unlock the mod in VERSION LOCKS before removing it from this profile."), Tone.Warn);
                else if (!CanEditProfile || _overview?.Status.Selected.Id != profile.Id || rows.All(r => r.RemovedFromProfile))
                    Say(I18n.Format($"{why} To remove the mod from the game, select a profile containing it and use REMOVE FROM THIS PROFILE."), Tone.Warn);
                else
                    await RemoveFromThisProfileAsync(ids, I18n.Format($"{why} Deleting every version would break recovery. "));
                return;
            }
        }
        var subject = mods.Count > 1 ? I18n.Format($"{mods.Count} mods") : allVersions ? rows[0].Package.ModName : $"{rows[0].Package.ModName} {rows[0].Package.Version}";
        var inGame = mods.Count(g => g.Any(r => r.InGame));
        var profiles = _overview.Profiles.Where(p => !p.IsSystem).Select(p => p.Name).ToList();
        var lines = FileReview.RemovalAdvice(rows);
        var caps = rows.SelectMany(r => r.Package.Provides).Where(c => c.StartsWith("framework:", StringComparison.Ordinal)).ToList();
        var dependents = caps.Count == 0 ? [] : await _host.RunAsync(c => c.DependentsOf(caps, ids));
        var msg = I18n.Format($"{subject} will be removed from every profile ({string.Join(", ", profiles)}), ")
            + (inGame == 0 ? "" : mods.Count == 1 ? I18n.Text("taken out of the game ") : I18n.Format($"taken out of the game ({inGame} in game now) "))
            + I18n.Format($"and deleted from the AFTERLIFE library{(rows.Count == mods.Count ? "" : mods.Count == 1 ? I18n.Text(" with all its versions") : I18n.Text(" with all their versions"))}. Your original archives on disk are not touched.");
        if (dependents.Count > 0)
        {
            lines.Add("");
            lines.Add(I18n.Text("NEEDED BY:"));
            lines.AddRange(dependents.Select(d => $"{d.Name}   · {(d.InGame ? I18n.Text("deployed") : string.Join(", ", d.Profiles))}"));
        }
        var vm = new ConfirmVm(I18n.Text("DELETE EVERYWHERE?"), msg, I18n.Text("DELETE EVERYWHERE"), danger: true, lines,
            dependents.Count == 0 ? null : dependents.Count == 1 ? I18n.Text("Switch off this mod too") : I18n.Format($"Switch off these {dependents.Count} mods too"), true,
            I18n.Text("WHAT HAPPENS")) { Pairs = DeleteLines(rows) };
        if (!await AskAsync(vm)) return;
        var switchOff = vm.OptionChecked ? dependents : null;

        IsOperating = true;
        if (inGame > 0) BeginBreach(I18n.Format($"PURGE · {subject}"), rows.Sum(r => r.InstallMap.Count));
        try
        {
            var progress = DeployProgressSink();
            var r = await _host.RunAsync(c => c.LibraryService.DeleteEverywhere(ids, progress, switchOff));
            if (inGame > 0) EndBreach(r.Kept.Count == 0, r.Kept.Count == 0 ? I18n.Text("removed from game") : I18n.Text("needs attention"));
            if (r.Execution is not null && r.Kept.Count == 0) SetPhase(DeployPhase.Done, 0, 0);
            var report = new List<string>();
            if (r.Deleted.Count > 0) report.Add(I18n.Format($"Deleted everywhere ({r.Deleted.Count}):"));
            report.AddRange(r.Deleted.GroupBy(n => n).Select(g => "  · " + g.Key + (g.Count() > 1 ? I18n.Format($" ({g.Count()} versions)") : "")));
            if (r.Kept.Count > 0) report.Add(I18n.Format($"Not deleted ({r.Kept.Count}):"));
            report.AddRange(r.Kept.Select(k => $"  · {k.Name}: {k.Reason}"));
            if (r.SwitchedOff > 0) report.Add(I18n.Format($"Switched off {Plural.Of(r.SwitchedOff, "mod")} that needed it."));
            if (r.Leftovers > 0) report.Add(I18n.Format($"{Plural.Of(r.Leftovers, "file")} the deleted mods had created themselves (logs, settings) moved to Removed."));
            if (r.Kept.Count == 0) report.AddRange(await CleanLeftoversAsync(caps));
            SayLines(report, r.Kept.Count > 0 ? Tone.Warn : Tone.Ok);
        }
        catch { if (inGame > 0) EndBreach(false, I18n.Text("stopped")); throw; }
        finally
        {
            IsOperating = false;
            await RefreshAsync();
        }
    });

    /// <summary>Selection is the checkboxes only: clicking a row shows its details and keeps the selection.</summary>
    private void UpdateChecked()
    {
        if (_building) return;
        _multi = Mods.Where(m => m.IsChecked).ToList();
        SelectedCount = _multi.Count;
        HasMultiSelection = _multi.Count > 0;
        var visible = Mods.Where(m => !m.IsRemoved && Visible(m)).ToList(); // what select all takes
        AllChecked = visible.Count > 0 && visible.All(m => m.IsChecked);
        UpdateHiddenChecked(); // MainViewModel.Selection.cs
    }

    /// <summary>The row passes the search filter, so "select all" (list header, chapter header, Ctrl+A) takes it.</summary>
    private bool Visible(ModRowVm row) => ModsView.Filter?.Invoke(row) ?? true;

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    /// <summary>
    /// Select all = exactly the rows the search shows (hidden rows are cleared), without the mods removed from the profile,
    /// which are checked by hand; false clears everything.
    /// </summary>
    public void SetAllChecked(bool value)
    {
        _building = true;
        try { foreach (var m in Mods) m.IsChecked = value && !m.IsRemoved && Visible(m); }
        finally { _building = false; }
        UpdateChecked();
    }

    private static string OnlyRemovedChecked => I18n.Text("The checked mods are not in this profile. ADD brings a mod back.");

    [RelayCommand]
    private Task BulkActivate() => RunUiAsync(async () =>
    {
        if (_multi.Count == 0 || _overview is null) return;
        IReadOnlyList<string>? ids = Switchable(_multi); // never brings back a removed mod
        if (ids.Count == 0) { Say(OnlyRemovedChecked, Tone.Info); return; }
        ids = await WithRelatedAsync(ids, true);
        if (ids is null) return;
        await _host.RunAsync(c => c.SetEnabledMany(_overview.Status.Selected.Id, ids, true));
        await RefreshAsync();
        Say(I18n.Format($"{ids.Count} mods in profile {_overview.Status.Selected.Name}. Apply to put them in the game."), Tone.Info);
    });

    [RelayCommand]
    private Task BulkDeactivate() => RunUiAsync(async () =>
    {
        if (_multi.Count == 0 || _overview is null) return;
        IReadOnlyList<string>? ids = Switchable(_multi);
        if (ids.Count == 0) { Say(OnlyRemovedChecked, Tone.Info); return; }
        ids = await WithRelatedAsync(ids, false);
        if (ids is null) return;
        await _host.RunAsync(c => c.SetEnabledMany(_overview.Status.Selected.Id, ids, false));
        await RefreshAsync();
        Say(I18n.Format($"{ids.Count} mods switched off in {_overview.Status.Selected.Name}. Apply to remove them from the game."), Tone.Info);
    });

    [RelayCommand]
    private Task BulkDelete()
    {
        var ids = _multi.Select(m => m.PackageId).ToList();
        return ids.Count == 0 ? Task.CompletedTask : DeleteManyAsync(ids);
    }

    [RelayCommand]
    private void ClearSelection() => SetAllChecked(false);

    [RelayCommand]
    private Task ResetOrder() => RunUiAsync(async () =>
    {
        if (_overview is null || IsModsOff) return;
        await _host.RunAsync(c => c.ResetOrder(_overview.Status.Selected.Id));
        await RefreshAsync();
        Say(I18n.Text("Back to the game's default order (alphabetical). Apply to update the game."), Tone.Info);
    });

    public Task RemoveDetectedAsync(IReadOnlyList<DetectedMod> mods) => RunUiAsync(async () =>
    {
        if (mods.Count == 0) return;
        var files = mods.SelectMany(m => m.Files.Select(f => f.Path)).ToList();
        var label = mods.Count == 1 ? mods[0].Name : I18n.Format($"{mods.Count} mods");
        var lines = mods.Select(m => $"{m.Name}   · {Plural.Of(m.Files.Count, "file")}{(m.IsFramework ? I18n.Text(" · core mod") : "")}").ToList();
        var caps = mods.Select(m => m.Capability).OfType<string>().ToList();
        var dependents = caps.Count == 0 ? [] : await _host.RunAsync(c => c.DependentsOf(caps));
        if (caps.Count > 0)
        {
            lines.Add("");
            lines.Add(dependents.Count == 0 ? I18n.Text("No AFTERLIFE mod needs these core mods. Manually installed mods may still need them.") : I18n.Text("NEEDED BY:"));
            lines.AddRange(dependents.Select(d => $"{d.Name}   · {(d.InGame ? I18n.Text("deployed") : string.Join(", ", d.Profiles))}"));
        }
        var vm = new ConfirmVm(I18n.Text("REMOVE FROM GAME?"),
            I18n.Format($"{label} ({files.Count} files) will be moved out of the game into the AFTERLIFE library (folder \"removed\"). Nothing is deleted; you can restore it at any time from Scan manual mods."),
            I18n.Text("REMOVE FROM GAME"), danger: true, lines,
            dependents.Count == 0 ? null : dependents.Count == 1 ? I18n.Text("Switch off this mod too") : I18n.Format($"Switch off these {dependents.Count} mods too"), true, I18n.Text("WHAT HAPPENS"));
        if (!await AskAsync(vm)) return;
        if (dependents.Count > 0 && vm.OptionChecked)
        {
            await _host.RunAsync(c => c.DeactivateEverywhere(dependents.Select(d => d.PackageId).ToList()));
            if (dependents.Any(d => d.InGame)) Say(I18n.Text("The mods that need it are switched off in every profile. Apply to take them out of the game."), Tone.Info);
        }
        Overlay = null; // show the breach panel; Inbox can be reopened
        BeginBreach(I18n.Format($"PURGE · {label}"), files.Count);
        try
        {
            var r = await _host.RunAsync(c => c.RemoveUnmanaged(files, label));
            foreach (var f in files.Take(9)) AddBreachLine(I18n.Format($"> PURGE   {f}"), Tone.Warn);
            EndBreach(r.Skipped.Count == 0, I18n.Format($"{Plural.Of(r.Moved, "file")} moved out"));
            await RefreshAsync();
            Say(r.Skipped.Count == 0
                ? I18n.Format($"Removed {label} from the game. Restore it from Scan manual mods if you need it back.")
                : I18n.Format($"Removed {Plural.Of(r.Moved, "file")}; {r.Skipped.Count} changed meanwhile and stayed in the game."), r.Skipped.Count == 0 ? Tone.Ok : Tone.Warn);
        }
        catch { EndBreach(false, I18n.Text("stopped")); throw; }
    });

    /// <summary>
    /// REPLACE: the files in the way are moved into the library ("removed", restorable in Scan manual mods);
    /// Then the usual apply question installs the mod.
    /// </summary>
    public Task ReplaceForeignAsync(string packageId, string name, IReadOnlyList<string> paths) => RunUiAsync(async () =>
    {
        var vm = new ConfirmVm(I18n.Text("REPLACE FILES IN THE GAME?"),
            I18n.Format($"These files are in the game but were not written by AFTERLIFE. They will be moved into the library (folder \"removed\") and {name} takes their place. You can put them back any time in Scan manual mods."),
            I18n.Text("REPLACE"), danger: true, paths, linesTitle: I18n.Text("MOVED ASIDE"));
        if (!await AskAsync(vm)) return;
        BeginBreach(I18n.Format($"PURGE · in the way of {name}"), paths.Count);
        try
        {
            var r = await _host.RunAsync(c => c.MoveAsideFor(packageId));
            foreach (var f in paths.Take(9)) AddBreachLine(I18n.Format($"> PURGE   {f}"), Tone.Warn);
            EndBreach(r.Skipped.Count == 0, I18n.Format($"{Plural.Of(r.Moved, "file")} moved aside"));
            await RefreshAsync();
            var lines = new List<string> { I18n.Format($"Moved aside {Plural.Of(r.Moved, "file")} for {name} (restorable in Scan manual mods).") };
            if (r.Skipped.Count > 0) lines.Add(I18n.Format($"Skipped {r.Skipped.Count}: {string.Join(", ", r.Skipped.Take(3))}"));
            lines.Add(_overview?.Mods.FirstOrDefault(m => m.Package.PackageId == packageId)?.Wanted == true
                ? I18n.Text("Apply to install it.") : I18n.Format($"Switch {name} on and apply to install it."));
            SayLines(lines, r.Skipped.Count == 0 ? Tone.Ok : Tone.Warn);
        }
        catch { EndBreach(false, I18n.Text("stopped")); throw; }
    });

    public Task RestoreRemovedAsync(RemovedBatch batch) => RunUiAsync(async () =>
    {
        Overlay = null;
        BeginBreach(I18n.Format($"RESTORE · {batch.Label}"), batch.Pending);
        try
        {
            var r = await _host.RunAsync(c => c.RestoreRemoved(batch.Id));
            foreach (var f in batch.Files.Take(9)) AddBreachLine(I18n.Format($"> RESTORE {f.Path}"), Tone.Info);
            EndBreach(r.Skipped.Count == 0, I18n.Format($"{Plural.Of(r.Moved, "file")} restored"));
            await RefreshAsync();
            Say(r.RestoreMessage(batch.Label), r.Skipped.Count == 0 ? Tone.Ok : Tone.Warn);
        }
        catch { EndBreach(false, I18n.Text("stopped")); throw; }
    });

    public Task RenameModAsync(string packageId) => RunUiAsync(async () =>
    {
        var m = _overview?.Mods.FirstOrDefault(x => x.Package.PackageId == packageId);
        if (m is null) return;
        var name = await AskAsync(new TextPromptVm(I18n.Text("RENAME MOD"), I18n.Text("Name"), m.Package.ModName) { ConfirmLabel = I18n.Text("RENAME"), MaxLength = 120, AllowEmpty = true });
        if (name is null || name == m.Package.ModName) return;
        await _host.RunAsync(c => c.RenamePackage(packageId, name));
        await RefreshAsync();
    });
}
