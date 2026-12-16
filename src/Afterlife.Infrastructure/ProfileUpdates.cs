using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>
/// Which version of a mod a profile uses, and updates that change one profile at a time
/// (<see cref="AppSettings.UpdateOnlyActiveProfile"/>): the library then holds two versions of a mod, each used by
/// other profiles. Pure rules, no store.
/// </summary>
public static class ProfileUpdates
{
    /// <summary>The profile lists the package, on or off. Whether that makes it the profile's version is <see cref="Uses"/>.</summary>
    public static bool Has(ProfileState profile, string packageId) => profile.Entries.Any(e => e.PackageId == packageId);

    /// <summary>The entries of a profile that are versions of one mod (captured edits aside), in the order of the profile.</summary>
    public static List<ProfileEntry> Versions(ProfileState profile, string modId, IReadOnlyDictionary<string, PackageManifest> packages) =>
        profile.Entries.Where(e => packages.TryGetValue(e.PackageId, out var x) && x.LayerOfModId is null && x.ModId == modId).ToList();

    /// <summary>
    /// The one rule for "the profile uses this version"; it decides whether a version may leave the library.
    /// A version that is on is always used. An entry that is off does not count while the profile has another
    /// version of the same mod on (a reorder of an older release left such entries behind). When every listed
    /// version of the mod is off, nothing tells them apart, so each of them counts as used: none is deleted behind
    /// the profile's back. Captured edits and packages the library no longer knows count whenever they are listed.
    /// Two files of one Nexus page kept side by side have different mod ids and never compete.
    /// </summary>
    public static bool Uses(ProfileState profile, string packageId, IReadOnlyDictionary<string, PackageManifest> packages)
    {
        var entry = profile.Entries.FirstOrDefault(e => e.PackageId == packageId);
        if (entry is null) return false;
        if (entry.Enabled) return true;
        if (!packages.TryGetValue(packageId, out var me) || me.LayerOfModId is not null) return true;
        return !Versions(profile, me.ModId, packages).Any(e => e.Enabled);
    }

    /// <summary>
    /// The versions of a mod the profile uses (<see cref="Uses"/>), in the order of the profile: the ones that are
    /// on, or every listed one when all are off. Empty when the profile lists no version of the mod.
    /// </summary>
    public static List<string> UsedVersions(ProfileState profile, string modId, IReadOnlyDictionary<string, PackageManifest> packages)
    {
        var listed = Versions(profile, modId, packages);
        var on = listed.Where(e => e.Enabled).ToList();
        return (on.Count > 0 ? on : listed).Select(e => e.PackageId).ToList();
    }

    /// <summary>Some profile (Mods off aside) uses the package (<see cref="Uses"/>): it must stay in the library.</summary>
    public static bool InUse(IEnumerable<ProfileState> profiles, string packageId, IReadOnlyDictionary<string, PackageManifest> packages) =>
        profiles.Any(p => !p.IsSystemModsOff && Uses(p, packageId, packages));

    /// <summary>The mod was taken out of this profile (<see cref="ProfileState.RemovedMods"/>) and is not listed in it.</summary>
    public static bool IsRemoved(ProfileState profile, PackageManifest package) =>
        package.LayerOfModId is null && profile.IsRemoved(package.ModId) && !Has(profile, package.PackageId);

    /// <summary>
    /// Some profile uses the old version of a mod and not the newer one that is already in the library: the update
    /// stays on offer for the old version and is done without a download. Two files of one Nexus page that the user
    /// keeps side by side are different mods here and never wait for each other.
    /// </summary>
    /// <param name="packages">The library, so that a third version of the mod is seen too; without it only the two given versions are compared.</param>
    public static bool Waits(IEnumerable<ProfileState> profiles, PackageManifest old, PackageManifest newer,
        IReadOnlyDictionary<string, PackageManifest>? packages = null)
    {
        if (old.PackageId == newer.PackageId || old.ModId != newer.ModId) return false;
        var known = packages ?? new Dictionary<string, PackageManifest> { [old.PackageId] = old, [newer.PackageId] = newer };
        return profiles.Any(p => !p.IsSystemModsOff && Uses(p, old.PackageId, known) && !Uses(p, newer.PackageId, known));
    }

    /// <summary>
    /// The ids of a new order that the profile lists afterwards, in that order: its own entries, and mods it does not
    /// have yet (they get an entry, off, so the order can hold their place). Left out: packages the library does not
    /// know, another version of a mod the profile already has a version of, and mods removed from the profile.
    /// </summary>
    public static List<string> Reorderable(ProfileState profile, IReadOnlyList<string> orderedPackageIds, IReadOnlyDictionary<string, PackageManifest> packages)
    {
        var listed = profile.Entries.Select(e => e.PackageId).ToHashSet(StringComparer.Ordinal);
        var mods = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in profile.Entries)
            if (packages.TryGetValue(e.PackageId, out var x) && x.LayerOfModId is null) mods.Add(x.ModId);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var id in orderedPackageIds)
        {
            if (!packages.TryGetValue(id, out var p) || !seen.Add(id)) continue;
            // of two versions the profile has neither of, the first in the list gets the entry
            if (!listed.Contains(id) && p.LayerOfModId is null && (profile.IsRemoved(p.ModId) || !mods.Add(p.ModId))) continue;
            result.Add(id);
        }
        return result;
    }

    /// <summary>
    /// One version takes the place of another in a profile: same position, on when either was on, winner of the
    /// same file conflicts, the same requirement overrides. Null when the profile has nothing of the old version.
    /// </summary>
    public static ProfileState? Replace(ProfileState p, string oldId, string newId)
    {
        if (oldId == newId) return null;
        var entries = p.Entries.ToList();
        var at = entries.FindIndex(e => e.PackageId == oldId);
        var winners = p.PathWinners.Any(kv => kv.Value == oldId);
        var overrides = p.Overrides.Any(o => o.PackageId == oldId);
        if (at < 0 && !winners && !overrides) return null;
        var q = p;
        if (at >= 0)
        {
            var on = entries[at].Enabled || entries.Any(e => e.PackageId == newId && e.Enabled);
            entries.RemoveAll(e => e.PackageId == newId);
            at = entries.FindIndex(e => e.PackageId == oldId);
            entries[at] = new ProfileEntry(newId, on);
            q = q with { Entries = entries };
        }
        if (winners)
            q = q with { PathWinners = p.PathWinners.ToDictionary(kv => kv.Key, kv => kv.Value == oldId ? newId : kv.Value) };
        if (overrides)
            q = q with { Overrides = p.Overrides.Select(o => o.PackageId == oldId ? o with { PackageId = newId } : o).Distinct().ToList() };
        return q with { Revision = p.Revision + 1 };
    }
}
