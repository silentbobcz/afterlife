using Afterlife.Core;

namespace Afterlife.Infrastructure;

// What the state of a row says when the library has more versions of the mod, or the mod was removed from the profile.
public static partial class OverviewBuilder
{
    /// <summary>
    /// The plan sees two packages when a profile changes its version: one to add, one to remove. The list shows one
    /// row for the mod, so that row says both. A removed mod says where it still is and offers no update.
    /// </summary>
    internal static List<ModOverview> WithVersions(IReadOnlyList<ModOverview> mods, ProfileState selected, IReadOnlyCollection<ProfileState> profiles,
        IReadOnlyDictionary<string, PackageManifest> packages)
    {
        var versions = mods.Where(m => m.Package.LayerOfModId is null).GroupBy(m => m.Package.ModId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        return mods.Select(m =>
        {
            if (m.Package.LayerOfModId is not null) return m;
            if (m.RemovedFromProfile) return Removed(m, versions[m.Package.ModId], selected, profiles, packages);
            return versions[m.Package.ModId] is { Count: > 1 } all ? InPlaceOf(m, all) : m;
        }).ToList();
    }

    private static ModOverview InPlaceOf(ModOverview m, IReadOnlyList<ModOverview> all)
    {
        var leaving = all.FirstOrDefault(x => x.Package.PackageId != m.Package.PackageId && x.State == ModState.PendingRemoval);
        if (leaving is null) return m;
        var old = leaving.Package.Version;
        // with two versions on, neither of them is "the" replacement; each keeps its own state
        if (m.State is ModState.PendingAdd or ModState.PendingUpdate && all.Count(x => x.Wanted) == 1)
            return m with
            {
                State = ModState.PendingUpdate, StateLabel = I18n.Text("↻ PENDING · APPLY"), Tone = Tone.Info,
                Explanation = I18n.Format($"The game still has {old}. APPLY CHANGES replaces it with {m.Package.Version}."),
            };
        if (m.State == ModState.Off && !all.Any(x => x.Wanted))
            return m with
            {
                State = ModState.PendingRemoval, StateLabel = leaving.StateLabel, Tone = leaving.Tone,
                Explanation = I18n.Format($"The game still has {old}. APPLY CHANGES takes it out of the game."),
            };
        // one of two versions that were on together was switched off: its row is gone, so this one says it
        if (m.Wanted && m.InGame)
            return m with { Explanation = I18n.Format($"{m.Explanation} The game still has {old} too. APPLY CHANGES takes it out.").TrimStart() };
        return m;
    }

    private static ModOverview Removed(ModOverview m, IReadOnlyList<ModOverview> all, ProfileState selected, IReadOnlyCollection<ProfileState> profiles,
        IReadOnlyDictionary<string, PackageManifest> packages)
    {
        m = m with { Update = null };
        if (m.State == ModState.PendingRemoval)
            return m with { Explanation = I18n.Format($"Removed from {selected.Name}. APPLY CHANGES takes it out of the game.") };
        if (m.State != ModState.Off) return m;
        var others = profiles.Where(p => !p.IsSystemModsOff && p.Id != selected.Id && all.Any(x => ProfileUpdates.Uses(p, x.Package.PackageId, packages)))
            .Select(p => p.Name).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        return m with
        {
            StateLabel = I18n.Text("– NOT IN THIS PROFILE"),
            Explanation = I18n.Format($"Removed from {selected.Name}. It is still in the library{(others.Count == 0 ? "" : I18n.Format($" and in {string.Join(", ", others)}"))}."),
        };
    }

    /// <summary>Of the packages that provide the same thing: the one the profile lists, else the newest version of the first mod.</summary>
    private static PackageManifest PreferredProvider(IReadOnlyList<PackageManifest> providers, ProfileState profile) =>
        providers.FirstOrDefault(p => ProfileUpdates.Has(profile, p.PackageId))
        ?? ProfileUpdates.Newest(providers.Where(p => p.ModId == providers[0].ModId))!;
}
