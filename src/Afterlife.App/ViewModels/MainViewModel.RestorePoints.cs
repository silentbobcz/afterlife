using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

/// <summary>Working profiles and comparison share the same review, checks and copy-only confirmation.</summary>
public sealed partial class MainViewModel
{
    private Task RestorePointsAsync() => RunUiAsync(async () =>
    {
        if (_overview is not { } o || IsOperating) return;
        if (o.Status.Unfinished is not null) { Say(I18n.Text("Finish recovery first."), Tone.Warn); return; }
        var points = await _host.RunAsync(c => RestorePoints.List(c.Store));
        var retained = ByteSize.Format(RestorePoints.RetainedBytes(points));
        var options = points.Select((p, i) =>
            I18n.Format($"{i + 1}. {p.Label} · {p.Profile.Name} · {p.Saved.LocalDateTime:g} · {p.Build?.Display ?? I18n.Text("unknown build")} · {ByteSize.Format(p.Size)}")).ToList();
        options.Insert(0, I18n.Format($"Save {o.Status.Selected.Name} as working"));
        var selected = await PickRestoreOptionAsync(I18n.Text("RESTORE POINTS"),
            I18n.Format($"After playing, save the applied profile with its exact versions, edits, order and choices. Restore points protect {retained} of library files, counting shared packages once. They do not back up the game or saves."),
            options);
        if (selected is null) return;
        if (selected == 0) { await SaveWorkingProfileAsync(o); return; }

        var point = points[selected.Value - 1];
        var choice = await PickRestoreOptionAsync(I18n.Text("RESTORE POINT"),
            $"{point.Label} · {point.Profile.Name} · {point.Build?.Display ?? I18n.Text("unknown build")} · {ByteSize.Format(point.Size)}",
            [I18n.Text("Check files and preview a new copy"), I18n.Text("Forget this restore point")]);
        if (choice == 0)
            await ReviewProfileCopyAsync(o.Status.Selected, point.Profile, point.Profile.Name + I18n.Text(" restored"), point);
        if (choice == 1 && await AskAsync(new ConfirmVm(I18n.Text("FORGET RESTORE POINT?"),
            I18n.Format($"Forget {point.Label}? Packages kept only by this restore point will be eligible for cleanup. No files or profiles are deleted now."),
            I18n.Text("FORGET"), true)))
        {
            await _host.RunAsync(c => RestorePoints.Forget(c.Store, point.Id));
            Say(I18n.Format($"Forgot {point.Label}. Your profiles and game are unchanged."), Tone.Info);
        }
    });

    private Task<int?> PickRestoreOptionAsync(string title, string message, IReadOnlyList<string> options) =>
        AskAsync(new ChoiceVm(title, message, options, I18n.Text("NEXT")), vm => ((ChoiceVm)vm).Result);

    private async Task SaveWorkingProfileAsync(InstallOverview o)
    {
        var current = o.Status.Selected;
        if (current.IsSystemModsOff || o.Status.LastGeneration?.ProfileId != current.Id)
        {
            Say(I18n.Text("Select the applied mod profile you played with first."), Tone.Warn);
            return;
        }
        var label = await AskAsync(new TextPromptVm(I18n.Text("SAVE WORKING PROFILE"),
            I18n.Text("Name · checks all files, even disabled mods"),
            I18n.Format($"{current.Name} · {DateTime.Now:g}")) { ConfirmLabel = I18n.Text("VERIFY AND SAVE"), MaxLength = 100 });
        if (label is null) return;
        Say(I18n.Text("Checking the profile and its library files…"), Tone.Info);
        var point = await _host.RunAsync(c => RestorePoints.Save(c, label));
        Say(I18n.Format($"Saved {point.Label} · {point.Build?.Display ?? I18n.Text("unknown build")} · {ByteSize.Format(point.Size)} protected in the library."), Tone.Ok);
    }

    private Task CompareProfilesAsync() => RunUiAsync(async () =>
    {
        if (_overview is not { } o || IsOperating) return;
        if (!CanEditProfile) { Say(I18n.Text("Select a mod profile and finish any pending recovery first."), Tone.Warn); return; }
        var current = o.Status.Selected;
        var others = o.ProfileStates.Where(p => !p.IsSystemModsOff && p.Id != current.Id)
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (others.Count == 0) { Say(I18n.Text("Create another profile to compare with this one."), Tone.Info); return; }
        var selected = await PickRestoreOptionAsync(I18n.Text("COMPARE PROFILES"),
            I18n.Format($"Compare {current.Name} with another profile. You can transfer selected changes into a new copy of {current.Name}."),
            others.Select((p, i) => I18n.Format($"{i + 1}. {p.Name} · {p.Entries.Count(e => e.Enabled)} on")).ToList());
        if (selected is null) return;
        var other = others[selected.Value];
        var comparison = new ProfileComparison(current, other, o.Mods.Select(m => m.Package));
        var groups = comparison.Changes;
        if (groups.Count == 0) { Say(I18n.Format($"{current.Name} and {other.Name} have the same mod settings."), Tone.Ok); return; }
        var lines = groups.SelectMany((g, i) => g.Lines.Select(line => $"{i + 1} · {line}")).ToList();
        if (!await AskAsync(new ConfirmVm(I18n.Text("PROFILE DIFFERENCES"),
            I18n.Format($"{current.Name}  →  {other.Name}. Changes are grouped by number. Nothing has been changed."),
            I18n.Text("CHOOSE CHANGES"), lines: lines) { CancelLabel = I18n.Text("Close") })) return;
        var picker = new UpdateProfilesVm(I18n.Format($"Choose changes from {other.Name} to preview in a copy of {current.Name}."),
            groups.Select((g, i) => (g.Key, $"{i + 1} · {g.Label}", "", false)))
        {
            Heading = I18n.Text("CHOOSE CHANGES"), ActionLabel = I18n.Text("PREVIEW"),
            Hint = I18n.Text("A mod brings its versions, on/off state, edits and lock. Choose order, winners and requirement exceptions separately."),
        };
        var chosen = await AskAsync(picker);
        if (chosen is null) return;
        var copy = comparison.Transfer(chosen.ToHashSet(StringComparer.Ordinal));
        await ReviewProfileCopyAsync(current, copy, current.Name + I18n.Text(" copy"));
    });

    private async Task ReviewProfileCopyAsync(ProfileState current, ProfileState target, string suggested, RestorePoint? point = null)
    {
        Say(I18n.Text("Checking the library files and previewing changes…"), Tone.Info);
        var review = await _host.RunAsync(c => RestorePoints.Review(c, target, point));
        if (review.Problems.Count > 0)
        {
            await AskAsync(new ConfirmVm(I18n.Text("PROFILE NEEDS REPAIR"),
                I18n.Text("No copy was made. Check the library and repair missing or damaged packages before trying again."),
                I18n.Text("CLOSE"), lines: review.Problems));
            return;
        }
        var packages = _overview!.Mods.Select(m => m.Package);
        var changes = new ProfileComparison(current, target, packages).Changes;
        var lines = review.Warnings.Select(w => "! " + w).Concat(changes.SelectMany(g => g.Lines)).ToList();
        var summary = point is null ? I18n.Text("Selected changes") : $"{point.Label} · {point.Build?.Display ?? I18n.Text("unknown build")}";
        var confirmation = new ConfirmVm(I18n.Text("PREVIEW PROFILE COPY"),
            I18n.Format($"{summary} compared with {current.Name}. {review.FileChanges} planned file changes relative to the game. Your original profiles stay as they are. Only APPLY can change the game."),
            I18n.Text("NAME COPY"), lines: lines, linesTitle: I18n.Text("WARNINGS AND DIFFERENCES"))
        {
            NoteBelow = target.ArchiveOrder.Custom
                ? I18n.Text("The copy keeps its archive order even if shared categories now group the list differently. Changing the list can recalculate the order.") : null,
        };
        if (!await AskAsync(confirmation)) return;
        var names = _overview.ProfileStates.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var basis = suggested[..Math.Min(34, suggested.Length)];
        var name = basis;
        for (var n = 2; names.Contains(name); n++) name = $"{basis} {n}";
        name = await AskAsync(new TextPromptVm(I18n.Text("CREATE PROFILE COPY"), I18n.Text("New profile name"), name));
        if (name is null) return;
        var created = await _host.RunAsync(c => RestorePoints.CreateCopy(c, review, name));
        await RefreshAsync();
        Say(I18n.Format($"Created and selected {created.Name}. Review the profile before APPLY. The game has not changed."),
            review.Warnings.Count == 0 ? Tone.Ok : Tone.Warn);
    }
}
