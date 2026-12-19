using Afterlife.Core;

namespace Afterlife.Infrastructure;

public sealed record LockedVersion(string ModId, string Name, string Version);

public static class ProfileLocks
{
    public static List<LockedVersion> List(ProfileState profile, IEnumerable<PackageManifest> packages)
    {
        var listed = profile.Entries.Select(e => e.PackageId).ToHashSet();
        var byMod = packages.Where(p => listed.Contains(p.PackageId) && p.LayerOfModId is null).ToLookup(p => p.ModId);
        return profile.LockedModIds.Distinct().Select(id =>
        {
            var versions = byMod[id].ToList();
            return new LockedVersion(id, versions.FirstOrDefault()?.ModName ?? id,
                versions.Count == 0 ? "Missing" : string.Join(", ", versions.Select(v => v.Version)));
        }).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Only the profile and version the user actually saw can be changed, even after an asynchronous refresh.
    public static void Set(InstallCoordinator c, ProfileState expected, string modId, bool locked, string? packageId = null)
    {
        var profile = c.SelectedProfile;
        if (profile.IsSystemModsOff || profile.Id != expected.Id || profile.Revision != expected.Revision ||
            profile.IsLocked(modId) != expected.IsLocked(modId) || c.PendingRecovery is not null)
            throw new InvalidOperationException("The profile changed or needs recovery. Check the profile and try again.");
        if (profile.IsLocked(modId) == locked) return;
        var preserve = RestorePoints.KeepsOrder(c.Store, profile);
        if (locked)
        {
            var versions = c.Store.GetPackages().Where(p => p.ModId == modId && p.LayerOfModId is null).ToList();
            var listed = versions.Where(p => ProfileUpdates.Has(profile, p.PackageId)).ToList();
            if (profile.IsRemoved(modId) || (packageId is null ? listed.Count == 0 :
                !versions.Any(p => p.PackageId == packageId) || (listed.Count != 0 && !listed.Any(p => p.PackageId == packageId))))
                throw new InvalidOperationException("Choose a version in this profile before locking it.");
            // A library-only row has no entry yet. Pin the displayed package without switching it on.
            if (listed.Count == 0) profile = profile.WithEntry(packageId!, false);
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
