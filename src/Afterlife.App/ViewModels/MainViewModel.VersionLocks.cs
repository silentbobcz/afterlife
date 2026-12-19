using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

public sealed partial class MainViewModel
{
    private Task VersionLocksAsync() => RunUiAsync(async () =>
    {
        if (_overview is not { } o || o.Status.Selected is not { IsSystemModsOff: false } profile)
        {
            Say("Select a profile to lock its versions.", Tone.Info);
            return;
        }
        var packages = PackagesOf(o);
        var rows = profile.Entries.Where(e => packages.TryGetValue(e.PackageId, out var p) && p.LayerOfModId is null)
            .Select(e => packages[e.PackageId]).GroupBy(p => p.ModId)
            .OrderBy(g => g.First().ModName, StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.Key, g.First().ModName, string.Join(", ", g.Select(p => p.Version)), profile.IsLocked(g.Key))).ToList();
        if (rows.Count == 0) { Say("Add a mod to this profile before locking versions.", Tone.Info); return; }
        var picked = await AskAsync(new UpdateProfilesVm(
            $"Keep the ticked mods at their current versions in {profile.Name}, including during UPDATE ALL and collection updates.",
            rows)
        {
            Heading = "VERSION LOCKS", AllowEmpty = true, ActionLabel = "SAVE LOCKS",
            Hint = "Clear a tick to allow version changes again. Other profiles are unaffected.",
        });
        if (picked is null) return;
        await _host.RunAsync(c =>
        {
            var current = c.Store.GetProfile(profile.Id);
            if (current is null || current.Revision != profile.Revision)
                throw new InvalidOperationException("The profile changed. Open VERSION LOCKS again.");
            c.Store.SaveProfile(current with { LockedModIds = picked, Revision = current.Revision + 1 });
        });
        await RefreshAsync();
        Say($"{profile.Name} · {picked.Count} version locks saved.", Tone.Ok);
    });
}
