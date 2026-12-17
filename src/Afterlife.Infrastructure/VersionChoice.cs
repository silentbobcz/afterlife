using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>
/// What a choice of version changes (<see cref="ProfileService.UseVersion"/>): the version the profile had before and
/// the two versions by age. Pure.
/// </summary>
/// <param name="Previous">The version the profile used; the chosen one takes its place.</param>
/// <param name="Older">The older of the two, whichever was chosen: the offers of an update go by age.</param>
public sealed record VersionChoice(PackageManifest Previous, PackageManifest Chosen, PackageManifest Older, PackageManifest Newer)
{
    /// <summary>Null when the profile had no version of the mod, or only the chosen one: then no update offer changes.</summary>
    /// <param name="before">The profile as it was before the choice.</param>
    public static VersionChoice? Of(ProfileState before, PackageManifest chosen, IReadOnlyDictionary<string, PackageManifest> packages)
    {
        if (before.IsEnabled(chosen.PackageId)) return null;
        var used = ProfileUpdates.UsedVersions(before, chosen.ModId, packages).Where(id => id != chosen.PackageId).ToList();
        if (used.Count == 0) return null;
        var previous = packages[used.FirstOrDefault(before.IsEnabled) ?? used[0]];
        var newer = ProfileUpdates.Newest([previous, chosen])!;
        return new VersionChoice(previous, chosen, newer == chosen ? previous : chosen, newer);
    }
}

/// <summary>
/// Old versions the library can do without. An update leaves the last few in the library, so a profile can go back
/// to one of them (<see cref="Surplus"/>); Settings deletes the unused ones on request (<see cref="Unused"/>).
/// </summary>
public static class OldVersions
{
    /// <summary>Versions the owner once chose to keep, written by older releases: an update never deletes them.</summary>
    public const string KeptKey = "versions.kept";

    /// <summary>How many versions before the newest one an update leaves in the library.</summary>
    public const int KeptBack = 3;

    /// <summary>
    /// What an update of <paramref name="modIds"/> takes out of the library: the versions nobody needs
    /// (<see cref="Unused"/>) that are further back than <paramref name="keep"/> versions before the newest one.
    /// A version somebody needs has its place among those <paramref name="keep"/> all the same, so the library holds
    /// the newest version, the next <paramref name="keep"/> and whatever older one a profile, the game or a collection still has.
    /// </summary>
    public static List<PackageManifest> Surplus(IReadOnlyCollection<PackageManifest> packages, IReadOnlyCollection<ProfileState> profiles,
        IReadOnlySet<string> inGame, Func<string, bool> needed, IReadOnlySet<string> kept, IReadOnlySet<string> modIds, int keep = KeptBack)
    {
        var mine = packages.Where(p => p.LayerOfModId is null && modIds.Contains(p.ModId)).ToList();
        var unused = Unused(mine, profiles, inGame, needed, kept).Select(x => x.Old.PackageId).ToHashSet(StringComparer.Ordinal);
        return mine.GroupBy(p => p.ModId, StringComparer.Ordinal)
            .SelectMany(g => ProfileUpdates.NewestFirst(g).Skip(1 + keep).Where(p => unused.Contains(p.PackageId))).ToList();
    }

    /// <summary>
    /// Versions of a mod older than the newest one in the library that nobody needs: no profile uses them, they are
    /// not in the game, <paramref name="needed"/> (a collection) does not hold them and they are not in <paramref name="kept"/>.
    /// </summary>
    public static List<(PackageManifest Old, PackageManifest Newest)> Unused(IReadOnlyCollection<PackageManifest> packages,
        IReadOnlyCollection<ProfileState> profiles, IReadOnlySet<string> inGame, Func<string, bool> needed, IReadOnlySet<string> kept)
    {
        var byId = packages.ToDictionary(p => p.PackageId, StringComparer.Ordinal);
        return packages.Where(p => p.LayerOfModId is null)
            .GroupBy(p => p.ModId, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .SelectMany(g =>
            {
                // not simply the last import: an older file can be downloaded again later
                var newest = ProfileUpdates.Newest(g)!;
                // a version some profile uses (listed with no other version of the mod on) is that profile's version, not a leftover
                return g.Where(p => p.PackageId != newest.PackageId && !inGame.Contains(p.PackageId) && !kept.Contains(p.PackageId)
                                    && !needed(p.PackageId) && !ProfileUpdates.InUse(profiles, p.PackageId, byId))
                    .Select(p => (p, newest));
            }).ToList();
    }

    /// <summary>The kept versions, from the stored text; a text that cannot be read keeps none.</summary>
    public static HashSet<string> Read(string? stored) =>
        (stored ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
}
