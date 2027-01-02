using Afterlife.Core;

namespace Afterlife.Infrastructure;

public sealed record LockedVersion(string ModId, string Name, string Version);

public static class ProfileLocks
{
    public static List<LockedVersion> List(ProfileState profile, IEnumerable<PackageManifest> packages)
    {
        var known = packages.Where(p => p.LayerOfModId is null).ToDictionary(p => p.PackageId);
        var byMod = profile.Entries.Where(e => known.ContainsKey(e.PackageId)).ToLookup(e => known[e.PackageId].ModId);
        return profile.LockedModIds.Distinct().Select(id =>
        {
            var entries = byMod[id].ToList();
            if (entries.Count == 0) return new LockedVersion(id, id, I18n.Text("Missing"));
            var chosen = known[Choice(entries).PackageId];
            var active = entries.Where(e => e.Enabled).Select(e => known[e.PackageId].Version).ToList();
            return new LockedVersion(id, chosen.ModName, active.Count > 1 ? string.Join(", ", active) : chosen.Version);
        }).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    internal static ProfileEntry Choice(IReadOnlyList<ProfileEntry> entries) =>
        entries.FirstOrDefault(e => e.Enabled) ?? entries.FirstOrDefault(e => e.PreferredVersion) ?? entries[0];

    // Store the choice on the existing entry. Keep disabled backups, file rules and the order intact.
    internal static ProfileState Remember(ProfileState profile, IReadOnlyList<ProfileEntry> entries)
    {
        if (entries.Count < 2) return profile;
        var chosen = Choice(entries);
        if (chosen.PreferredVersion) return profile;
        var ids = entries.Select(e => e.PackageId).ToHashSet();
        return profile with
        {
            Entries = profile.Entries.Select(e => ids.Contains(e.PackageId)
                ? e with { PreferredVersion = e.PackageId == chosen.PackageId } : e).ToList(),
        };
    }

    // Only the profile and version the user actually saw can be changed, even after an asynchronous refresh.
    public static void Set(InstallCoordinator c, ProfileState expected, string modId, bool locked, string? packageId = null)
    {
        var profile = c.SelectedProfile;
        if (profile.IsSystemModsOff || profile.Id != expected.Id || profile.Revision != expected.Revision ||
            profile.IsLocked(modId) != expected.IsLocked(modId) || c.PendingRecovery is not null)
            throw new InvalidOperationException(I18n.Text("The profile changed or needs recovery. Check the profile and try again."));
        if (profile.IsLocked(modId) == locked) return;
        var preserve = RestorePoints.KeepsOrder(c.Store, profile);
        if (locked)
        {
            var versions = c.Store.GetPackages().ToDictionary(p => p.PackageId);
            var listed = ProfileUpdates.Versions(profile, modId, versions);
            if (listed.Count(e => e.Enabled) > 1)
                throw new InvalidOperationException(I18n.Text("Switch off the other active versions before locking this mod."));
            if (profile.IsRemoved(modId) || (listed.Count == 0
                ? packageId is null || !versions.TryGetValue(packageId, out var pkg) || pkg.ModId != modId || pkg.LayerOfModId is not null
                : packageId is not null && Choice(listed).PackageId != packageId))
                throw new InvalidOperationException(I18n.Text("Choose a version in this profile before locking it."));
            // A library-only row has no entry yet. Pin the displayed package without switching it on.
            if (listed.Count == 0) profile = profile.WithEntry(packageId!, false);
            else profile = Remember(profile, listed);
        }
        var next = profile with
        {
            LockedModIds = locked ? profile.LockedModIds.Append(modId).ToList() : profile.LockedModIds.Where(id => id != modId).ToList(),
            Revision = profile.Revision + 1,
        };
        c.Store.InTransaction(() =>
        {
            c.Store.SaveProfile(next);
            if (preserve) RestorePoints.PreserveOrder(c.Store, next);
        });
    }
}
