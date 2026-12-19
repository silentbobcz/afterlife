using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

public sealed partial class MainViewModel
{
    private Task<IReadOnlyList<string>?> AskAsync(UpdateProfilesVm vm) => AskAsync(vm, v => ((UpdateProfilesVm)v).Result);

    /// <summary>Capture even the implicit answer before starting downloads. Never read a different run's settings.</summary>
    private async Task<UpdateBatch?> ChooseBatchAsync(IReadOnlyCollection<string> oldIds, bool website = false,
        IReadOnlyDictionary<string, string>? bulkVersions = null)
    {
        if (_overview is not { } o) return null;
        var selected = o.Status.Selected;
        var packages = PackagesOf(o);
        var mods = oldIds.Distinct().Where(packages.ContainsKey).Select(id => packages[id]).ToList();
        var profiles = o.ProfileStates.Where(p => !p.IsSystemModsOff).ToList();
        IReadOnlyList<string> ids = profiles.Select(p => p.Id).ToArray();
        if (UpdateProfile() is not null)
        {
            var choices = ProfileUpdates.UpdateChoices(profiles, selected.Id, oldIds, packages);
            if (choices.Count == 0) ids = [selected.Id];
            else
            {
                var available = choices.Where(p => mods.Any(m => UpdateBatch.Eligible(p, m, packages))).ToList();
                if (available.Count == 0) ids = [];
                else
                {
                    var picked = await AskAsync(new UpdateProfilesVm(
                        "Tick the profiles to update. Other profiles and locked versions stay unchanged.",
                        available.Select(p => (p.Id, p.Id == selected.Id ? p.Name + " (this profile)" : p.Name,
                            mods.Count == 1 ? $"{mods[0].Version} · {(p.IsEnabled(mods[0].PackageId) ? "on" : "off")}"
                            : $"{mods.Count(m => UpdateBatch.Eligible(p, m, packages))} eligible", p.Id == selected.Id))));
                    if (picked is null) return null;
                    ids = picked;
                }
            }
        }
        var batch = new UpdateBatch(selected, o.PendingChanges + (o.MembershipChanged ? 1 : 0), ids, website);
        var lines = new List<string>();
        var locked = false;
        foreach (var m in mods)
        {
            var holders = profiles.Where(p => ProfileUpdates.Uses(p, m.PackageId, packages)).ToList();
            var skipped = holders.Where(p => p.IsLocked(m.ModId)).Select(p => p.Name).ToList();
            var left = holders.Where(p => !ids.Contains(p.Id) && !p.IsLocked(m.ModId)).Select(p => p.Name).ToList();
            var changed = holders.Where(p => ids.Contains(p.Id) && !p.IsLocked(m.ModId)).Select(p => p.Name).ToList();
            var note = skipped.Count == 0 ? "" : $" · locked in {string.Join(", ", skipped)}";
            if (left.Count > 0) note += $" · unchanged in {string.Join(", ", left)}";
            if (skipped.Count > 0) locked = true;
            var version = bulkVersions is null ? "" : $" → {bulkVersions[m.PackageId]}";
            lines.Add($"{m.ModName} {m.Version}{version} · {(changed.Count == 0 ? "skip" : ProfileNames(changed))}{note}");
        }
        if (bulkVersions is not null)
        {
            var message = website ? "Open one download page per file. Click Slow download on each page. Apply changes when ready."
                : "Download newer versions. The current profile updates in the game only if it changes and is deployed. Pending edits need confirmation.";
            if (!await AskAsync(new ConfirmVm(website ? "UPDATE ALL · THROUGH THE WEBSITE" : "UPDATE ALL?",
                message + " Used versions and the last three old versions stay in the library.", "UPDATE ALL",
                lines: lines, linesTitle: "VERSIONS AND PROFILES"))) return null;
        }
        else if (locked && !await AskAsync(new ConfirmVm("VERSION LOCKS", "Only the profiles listed before each lock notice can change. Locked versions stay in place.",
            "CONTINUE", lines: lines))) return null;
        return batch;
    }
}
