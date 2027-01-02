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
                        I18n.Text("Tick the profiles to update. Other profiles and locked versions stay unchanged."),
                        available.Select(p => (p.Id, p.Id == selected.Id ? p.Name + I18n.Text(" (this profile)") : p.Name,
                            mods.Count == 1 ? $"{mods[0].Version} · {(p.IsEnabled(mods[0].PackageId) ? I18n.Text("on") : I18n.Text("off"))}"
                            : I18n.Format($"{mods.Count(m => UpdateBatch.Eligible(p, m, packages))} eligible"), p.Id == selected.Id))));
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
            var note = skipped.Count == 0 ? "" : I18n.Format($" · locked in {string.Join(", ", skipped)}");
            if (left.Count > 0) note += I18n.Format($" · unchanged in {string.Join(", ", left)}");
            if (skipped.Count > 0) locked = true;
            var version = bulkVersions is null ? "" : $" → {bulkVersions[m.PackageId]}";
            lines.Add($"{m.ModName} {m.Version}{version} · {(changed.Count == 0 ? I18n.Text("skip") : ProfileNames(changed))}{note}");
        }
        if (bulkVersions is not null)
        {
            var message = website ? I18n.Text("Open one download page per file. Click Slow download on each page. Apply changes when ready.")
                : I18n.Text("Download selected files. You can review changes before applying them to the game.");
            if (!await AskAsync(new ConfirmVm(website ? I18n.Text("UPDATE ALL · THROUGH THE WEBSITE") : I18n.Text("UPDATE ALL?"),
                message + I18n.Text(" Used versions and the last three old versions stay in the library."), I18n.Text("UPDATE ALL"),
                lines: lines, linesTitle: I18n.Text("VERSIONS AND PROFILES")))) return null;
        }
        else if (locked && !await AskAsync(new ConfirmVm(I18n.Text("VERSION LOCKS"), I18n.Text("Only the profiles listed before each lock notice can change. Locked versions stay in place."),
            I18n.Text("CONTINUE"), lines: lines))) return null;
        return batch;
    }
}
