using System.Globalization;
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
    public static List<string> UsedVersions(ProfileState profile, string modId, IReadOnlyDictionary<string, PackageManifest> packages) =>
        UsedOf(Versions(profile, modId, packages));

    private static List<string> UsedOf(List<ProfileEntry> versions)
    {
        var on = versions.Where(e => e.Enabled).ToList();
        return (on.Count > 0 ? on : versions).Select(e => e.PackageId).ToList();
    }

    /// <summary>
    /// The packages the profile leaves aside because it uses another version of the same mod (<see cref="Uses"/>).
    /// A mod the profile has no version of is not among them. One pass over the profile and the library, for callers
    /// that ask about every mod of the list. Empty for Mods off.
    /// </summary>
    public static HashSet<string> OtherVersions(ProfileState profile, IReadOnlyDictionary<string, PackageManifest> packages)
    {
        var listed = new Dictionary<string, List<ProfileEntry>>(StringComparer.Ordinal);
        if (!profile.IsSystemModsOff)
            foreach (var e in profile.Entries)
            {
                if (!packages.TryGetValue(e.PackageId, out var p) || p.LayerOfModId is not null) continue;
                if (!listed.TryGetValue(p.ModId, out var versions)) listed[p.ModId] = versions = [];
                versions.Add(e);
            }
        var used = listed.ToDictionary(x => x.Key, x => UsedOf(x.Value), StringComparer.Ordinal);
        return packages.Values.Where(p => p.LayerOfModId is null && used.TryGetValue(p.ModId, out var mine) && !mine.Contains(p.PackageId))
            .Select(p => p.PackageId).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Some profile (Mods off aside) uses the package (<see cref="Uses"/>): it must stay in the library.</summary>
    public static bool InUse(IEnumerable<ProfileState> profiles, string packageId, IReadOnlyDictionary<string, PackageManifest> packages) =>
        profiles.Any(p => !p.IsSystemModsOff && (Uses(p, packageId, packages)
            || (Has(p, packageId) && packages.TryGetValue(packageId, out var pkg) && p.IsLocked(pkg.ModId))));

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
    /// The newest of some versions of one mod. Nexus numbers its files in the order they were uploaded, so between
    /// versions with a file id the higher one is newer, whenever each came into the library (an older file can be
    /// downloaded again later). A version without a file id can only be placed by the time of its import.
    /// </summary>
    public static PackageManifest? Newest(IEnumerable<PackageManifest> versions)
    {
        var all = versions.ToList();
        var linked = all.Where(p => FileNumber(p) is not null).MaxBy(p => FileNumber(p)!.Value);
        var other = all.Where(p => FileNumber(p) is null).MaxBy(ImportTime);
        if (linked is null || other is null) return linked ?? other;
        return ImportTime(other) > ImportTime(linked) ? other : linked;
    }

    /// <summary>Versions of one mod from the newest to the oldest, by the rule of <see cref="Newest"/>.</summary>
    public static List<PackageManifest> NewestFirst(IEnumerable<PackageManifest> versions)
    {
        var rest = versions.ToList();
        var sorted = new List<PackageManifest>(rest.Count);
        while (Newest(rest) is { } next)
        {
            sorted.Add(next);
            rest.Remove(next);
        }
        return sorted;
    }

    private static DateTimeOffset ImportTime(PackageManifest p) => p.ImportedAt ?? DateTimeOffset.MinValue;

    private static long? FileNumber(PackageManifest p) =>
        long.TryParse(p.NexusFileId, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>
    /// What the update offers of a mod become after a profile changed its version, for <paramref name="older"/> and
    /// the other versions of the mod in the library. A version some profile uses without the newest one is offered
    /// the newest version in the library, which needs no download; null (the offer is over) when that one has no
    /// Nexus file to point at. The offer of a version no profile uses is over too. Not in the result, so their offers
    /// stay as they are: the newest version itself, and a version that is only used side by side with it.
    /// </summary>
    /// <param name="older">
    /// The version that was replaced, or that a profile went back to. It may be on its way out of the library, so it
    /// is never taken for the newest one, unless a profile uses it and the Nexus files say that it is newer.
    /// </param>
    public static List<(string PackageId, NexusUpdate? Offer)> Offers(IReadOnlyCollection<ProfileState> profiles, PackageManifest older, PackageManifest newer,
        IReadOnlyDictionary<string, PackageManifest> packages, DateTimeOffset now)
    {
        var versions = packages.Values.Where(p => p.LayerOfModId is null && p.ModId == newer.ModId).Append(newer).Append(older)
            .DistinctBy(p => p.PackageId).ToList();
        var olderCounts = FileNumber(older) > FileNumber(newer) && InUse(profiles, older.PackageId, packages);
        var newest = Newest(versions.Where(p => olderCounts || p.PackageId != older.PackageId)) ?? newer;
        var offer = newest.NexusFileId is { } fileId && NexusInfo.IdOf(newest).Id is { } modId
            ? new NexusUpdate(modId, fileId, newest.Version, newest.ModName, true, now) : null;
        var result = new List<(string PackageId, NexusUpdate? Offer)>();
        foreach (var p in versions.Where(p => p.PackageId != newest.PackageId))
        {
            var waits = profiles.Any(x => !x.IsSystemModsOff && Uses(x, p.PackageId, packages) && !Uses(x, newest.PackageId, packages));
            if (waits) result.Add((p.PackageId, offer));
            else if (p.PackageId == older.PackageId || !InUse(profiles, p.PackageId, packages)) result.Add((p.PackageId, null));
        }
        return result;
    }

    /// <summary>
    /// Whether a file that comes into the library is switched on in the selected profile. A new mod is. The next
    /// version of a mod (<paramref name="older"/>) takes the state of the version it replaces, so a mod that is off
    /// stays off. Only when the profile lists no version of the mod and the user brought the file there, without
    /// asking for an update (<paramref name="asked"/>), is it a mod the user adds to this profile.
    /// </summary>
    public static bool SwitchOnArrival(ProfileState selected, PackageManifest? older, bool asked, IReadOnlyDictionary<string, PackageManifest> packages) =>
        older is null || (!asked && Versions(selected, older.ModId, packages).Count == 0);

    /// <summary>
    /// The profiles the question before an update lists (<see cref="AppSettings.UpdateOnlyActiveProfile"/>): those
    /// that use one of the old versions (<see cref="Uses"/>), the selected one first, the others by name. Empty when
    /// there is nothing to choose: the selected profile uses none of them, or no other profile does. Then the
    /// update changes the selected profile only, without a question.
    /// </summary>
    public static List<ProfileState> UpdateChoices(IEnumerable<ProfileState> profiles, string selectedId, IReadOnlyCollection<string> oldIds,
        IReadOnlyDictionary<string, PackageManifest> packages)
    {
        var users = profiles.Where(p => !p.IsSystemModsOff && oldIds.Any(id => Uses(p, id, packages)))
            .OrderBy(p => p.Id == selectedId ? 0 : 1).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return users.Count > 1 && users[0].Id == selectedId ? users : [];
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
            entries[at] = entries[at] with { PackageId = newId, Enabled = on };
            q = q with { Entries = entries };
        }
        if (winners)
            q = q with { PathWinners = p.PathWinners.ToDictionary(kv => kv.Key, kv => kv.Value == oldId ? newId : kv.Value) };
        if (overrides)
            q = q with { Overrides = p.Overrides.Select(o => o.PackageId == oldId ? o with { PackageId = newId } : o).Distinct().ToList() };
        return q with { Revision = p.Revision + 1 };
    }
}
