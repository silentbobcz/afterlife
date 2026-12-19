using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

/// <summary>Working profiles and comparison share the same review, checks and copy-only confirmation.</summary>
public sealed partial class MainViewModel
{
    private Task RestorePointsAsync() => RunUiAsync(async () =>
    {
        if (_overview is not { } o || IsOperating) return;
        if (o.Status.Unfinished is not null) { Say("Finish recovery first.", Tone.Warn); return; }
        var points = await _host.RunAsync(c => RestorePoints.List(c.Store));
        var retained = ByteSize.Format(RestorePoints.RetainedBytes(points));
        var options = points.Select((p, i) =>
            $"{i + 1}. {p.Label} · {p.Profile.Name} · {p.Saved.LocalDateTime:g} · {p.Build?.Display ?? "unknown build"} · {ByteSize.Format(p.Size)}").ToList();
        options.Insert(0, $"Save {o.Status.Selected.Name} as working");
        var selected = await PickRestoreOptionAsync("RESTORE POINTS",
            $"After playing, save the applied profile with its exact versions, edits, order and choices. Restore points protect {retained} of library files, counting shared packages once. They do not back up the game or saves.",
            options);
        if (selected is null) return;
        if (selected == 0) { await SaveWorkingProfileAsync(o); return; }

        var point = points[selected.Value - 1];
        var choice = await PickRestoreOptionAsync("RESTORE POINT",
            $"{point.Label} · {point.Profile.Name} · {point.Build?.Display ?? "unknown build"} · {ByteSize.Format(point.Size)}",
            ["Check files and preview a new copy", "Forget this restore point"]);
        if (choice == 0)
            await ReviewProfileCopyAsync(o.Status.Selected, point.Profile, point.Profile.Name + " restored", point);
        if (choice == 1 && await AskAsync(new ConfirmVm("FORGET RESTORE POINT?",
            $"Forget {point.Label}? Packages kept only by this restore point will be eligible for cleanup. No files or profiles are deleted now.",
            "FORGET", true)))
        {
            await _host.RunAsync(c => RestorePoints.Forget(c.Store, point.Id));
            Say($"Forgot {point.Label}. Your profiles and game are unchanged.", Tone.Info);
        }
    });

    private Task<int?> PickRestoreOptionAsync(string title, string message, IReadOnlyList<string> options) =>
        AskAsync(new ChoiceVm(title, message, options, "NEXT"), vm => ((ChoiceVm)vm).Result);

    private async Task SaveWorkingProfileAsync(InstallOverview o)
    {
        var current = o.Status.Selected;
        if (current.IsSystemModsOff || o.Status.LastGeneration?.ProfileId != current.Id)
        {
            Say("Select the applied mod profile you played with first.", Tone.Warn);
            return;
        }
        var label = await AskAsync(new TextPromptVm("SAVE WORKING PROFILE",
            "Name · checks all files, even disabled mods",
            $"{current.Name} · {DateTime.Now:g}") { ConfirmLabel = "VERIFY AND SAVE", MaxLength = 100 });
        if (label is null) return;
        Say("Checking the profile and its library files…", Tone.Info);
        var point = await _host.RunAsync(c => RestorePoints.Save(c, label));
        Say($"Saved {point.Label} · {point.Build?.Display ?? "unknown build"} · {ByteSize.Format(point.Size)} protected in the library.", Tone.Ok);
    }

    private Task CompareProfilesAsync() => RunUiAsync(async () =>
    {
        if (_overview is not { } o || IsOperating) return;
        if (!CanEditProfile) { Say("Select a mod profile and finish any pending recovery first.", Tone.Warn); return; }
        var current = o.Status.Selected;
        var others = o.ProfileStates.Where(p => !p.IsSystemModsOff && p.Id != current.Id)
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (others.Count == 0) { Say("Create another profile to compare with this one.", Tone.Info); return; }
        var selected = await PickRestoreOptionAsync("COMPARE PROFILES",
            $"Compare {current.Name} with another profile. You can transfer selected changes into a new copy of {current.Name}.",
            others.Select((p, i) => $"{i + 1}. {p.Name} · {p.Entries.Count(e => e.Enabled)} on").ToList());
        if (selected is null) return;
        var other = others[selected.Value];
        var comparison = new ProfileComparison(current, other, o.Mods.Select(m => m.Package));
        var groups = comparison.Changes;
        if (groups.Count == 0) { Say($"{current.Name} and {other.Name} have the same mod settings.", Tone.Ok); return; }
        var lines = groups.SelectMany((g, i) => g.Lines.Select(line => $"{i + 1} · {line}")).ToList();
        if (!await AskAsync(new ConfirmVm("PROFILE DIFFERENCES",
            $"{current.Name}  →  {other.Name}. Changes are grouped by number. Nothing has been changed.",
            "CHOOSE CHANGES", lines: lines) { CancelLabel = "Close" })) return;
        var picker = new UpdateProfilesVm($"Choose changes from {other.Name} to preview in a copy of {current.Name}.",
            groups.Select((g, i) => (g.Key, $"{i + 1} · {g.Label}", "", false)))
        {
            Heading = "CHOOSE CHANGES", ActionLabel = "PREVIEW",
            Hint = "A mod brings its versions, on/off state, edits and lock. Choose order, winners and requirement exceptions separately.",
        };
        var chosen = await AskAsync(picker);
        if (chosen is null) return;
        var copy = comparison.Transfer(chosen.ToHashSet(StringComparer.Ordinal));
        await ReviewProfileCopyAsync(current, copy, current.Name + " copy");
    });

    private async Task ReviewProfileCopyAsync(ProfileState current, ProfileState target, string suggested, RestorePoint? point = null)
    {
        Say("Checking the library files and previewing changes…", Tone.Info);
        var review = await _host.RunAsync(c => RestorePoints.Review(c, target, point));
        if (review.Problems.Count > 0)
        {
            await AskAsync(new ConfirmVm("PROFILE NEEDS REPAIR",
                "No copy was made. Check the library and repair missing or damaged packages before trying again.",
                "CLOSE", lines: review.Problems));
            return;
        }
        var packages = _overview!.Mods.Select(m => m.Package);
        var changes = new ProfileComparison(current, target, packages).Changes;
        var lines = review.Warnings.Select(w => "! " + w).Concat(changes.SelectMany(g => g.Lines)).ToList();
        var summary = point is null ? "Selected changes" : $"{point.Label} · {point.Build?.Display ?? "unknown build"}";
        var confirmation = new ConfirmVm("PREVIEW PROFILE COPY",
            $"{summary} compared with {current.Name}. {review.FileChanges} planned file changes relative to the game. Your original profiles stay as they are. Only APPLY can change the game.",
            "NAME COPY", lines: lines, linesTitle: "WARNINGS AND DIFFERENCES")
        {
            NoteBelow = target.ArchiveOrder.Custom
                ? "The copy keeps its archive order even if shared categories now group the list differently. Changing the list can recalculate the order." : null,
        };
        if (!await AskAsync(confirmation)) return;
        var names = _overview.ProfileStates.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var basis = suggested[..Math.Min(34, suggested.Length)];
        var name = basis;
        for (var n = 2; names.Contains(name); n++) name = $"{basis} {n}";
        name = await AskAsync(new TextPromptVm("CREATE PROFILE COPY", "New profile name", name));
        if (name is null) return;
        var created = await _host.RunAsync(c => RestorePoints.CreateCopy(c, review, name));
        await RefreshAsync();
        Say($"Created and selected {created.Name}. Review the profile before APPLY. The game has not changed.",
            review.Warnings.Count == 0 ? Tone.Ok : Tone.Warn);
    }
}
