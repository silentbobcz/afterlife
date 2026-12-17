using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

/// <summary>
/// The question before an update while <see cref="AppSettings.UpdateOnlyActiveProfile"/> is on: which of the profiles
/// that use the old version get the new one. Asked once for a run of updates, else when the new version arrives.
/// </summary>
public sealed partial class MainViewModel
{
    /// <summary>The answer for a run of updates; it counts only while the run lasts (<see cref="RunProfiles"/>).</summary>
    private IReadOnlyList<string>? _runProfiles;

    /// <summary>The profiles chosen for the run of updates going on: UPDATE ALL, several dropped files, the pages of a free account.</summary>
    private IReadOnlyList<string>? RunProfiles => _updateBatch || _updateQueue is not null ? _runProfiles : null;

    private Task<IReadOnlyList<string>?> AskAsync(UpdateProfilesVm vm) => AskAsync(vm, v => ((UpdateProfilesVm)v).Result);

    /// <summary>
    /// Before a run of updates: one question for all of them, when another profile uses one of the old versions too.
    /// False = cancelled, nothing may change.
    /// </summary>
    private async Task<bool> AskRunProfilesAsync(IReadOnlyCollection<string> oldIds)
    {
        _runProfiles = null;
        if (UpdateProfile() is not { } selected || _overview is not { } o) return true;
        var packages = PackagesOf(o);
        var choices = ProfileUpdates.UpdateChoices(o.ProfileStates, selected.Id, oldIds, packages);
        if (choices.Count == 0) return true;
        if (oldIds.Count == 1 && packages.TryGetValue(oldIds.First(), out var old))
        {
            _runProfiles = await AskAsync(new UpdateProfilesVm(
                $"{old.ModName} {old.Version} gets a new version. Tick the profiles that get it; the others keep {old.Version}, which stays in the library.",
                choices.Select(p => (p.Id, NameOf(p, selected), VersionNote(p, old, packages), p.Id == selected.Id))));
        }
        else
        {
            _runProfiles = await AskAsync(new UpdateProfilesVm(
                $"{Plural.Of(oldIds.Count, "mod")} get a new version. Tick the profiles that get the new versions; the others keep the versions they have, which stay in the library.",
                choices.Select(p => (p.Id, NameOf(p, selected),
                    $"uses {oldIds.Count(id => ProfileUpdates.Uses(p, id, packages))} of the {oldIds.Count}", p.Id == selected.Id))));
        }
        return _runProfiles is not null;
    }

    /// <summary>
    /// The profiles one update changes. Null = every profile (the setting is off, or Mods off is selected); empty =
    /// the question was cancelled and no profile changes. Without another profile that uses the old version there is
    /// nothing to ask: the selected profile changes.
    /// </summary>
    private async Task<IReadOnlyList<string>?> UpdateTargetsAsync(PackageManifest older, PackageManifest newer)
    {
        if (_overview is not { } o) return null;
        // the answer of a run holds whatever is selected when a file arrives; a profile deleted meanwhile drops out
        if (RunProfiles is { } answered && AppSettings.Load().UpdateOnlyActiveProfile)
            return answered.Where(id => o.ProfileStates.Any(p => p.Id == id)).ToList();
        if (UpdateProfile() is not { } selected) return null;
        var packages = PackagesOf(o);
        var choices = ProfileUpdates.UpdateChoices(o.ProfileStates, selected.Id, [older.PackageId], packages);
        if (choices.Count == 0) return [selected.Id];
        var picked = await AskAsync(new UpdateProfilesVm(
            $"{older.ModName} {newer.Version} is in the library. Tick the profiles that get it in place of {older.Version}; the others keep {older.Version}, which stays in the library.",
            choices.Select(p => (p.Id, NameOf(p, selected), VersionNote(p, older, packages), p.Id == selected.Id))));
        return picked ?? [];
    }

    private static string NameOf(ProfileState p, ProfileState selected) => p.Id == selected.Id ? p.Name + " (this profile)" : p.Name;

    /// <summary>"1.22.1 · on": the version the profile has now and whether the mod is switched on there.</summary>
    private static string VersionNote(ProfileState p, PackageManifest old, IReadOnlyDictionary<string, PackageManifest> packages) =>
        $"{old.Version} · {(ProfileUpdates.Versions(p, old.ModId, packages).Any(e => e.Enabled) ? "on" : "off")}";

    /// <summary>" in Street, Photo" for the line of an update that changed other profiles than only the selected one; "" otherwise.</summary>
    private string UpdatedWhere(IReadOnlyList<string>? targets, PackageManifest older)
    {
        if (targets is null || _overview is not { } o) return "";
        var changed = o.ProfileStates.Where(p => targets.Contains(p.Id) && ProfileUpdates.Has(p, older.PackageId)).ToList();
        return changed.Count == 0 || (changed.Count == 1 && changed[0].Id == o.Status.Selected.Id) ? "" : " in " + string.Join(", ", changed.Select(p => p.Name));
    }
}
