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
/// Old versions the library can do without, and the ones the owner decided to keep: those are not asked about again.
/// </summary>
public static class OldVersions
{
    public const string KeptKey = "versions.kept";

    /// <summary>
    /// Versions of a mod older than the newest one in the library that nobody needs: no profile uses them, they are
    /// not in the game, <paramref name="needed"/> (a collection) does not hold them and the owner did not keep them.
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

    /// <summary>The text to store after the owner kept more versions; ids the library no longer has are dropped.</summary>
    public static string Keep(string? stored, IEnumerable<string> more, IEnumerable<string> library)
    {
        var known = library.ToHashSet(StringComparer.Ordinal);
        return string.Join('\n', Read(stored).Concat(more).Where(known.Contains).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
    }
}
