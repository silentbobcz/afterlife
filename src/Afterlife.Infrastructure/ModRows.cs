using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>
/// Which packages of the library are rows of the mod list in the selected profile: one row per mod, with the
/// version this profile uses. The other versions stay in the library and are chosen in MOD DETAILS.
/// <list type="bullet">
/// <item>Versions that are on are rows, each of them (two on together are two rows, so one can be switched off).</item>
/// <item>No version on, but some listed: the first one listed, the same one <see cref="ProfileService.UseVersion"/>
/// replaces. An old profile can list two versions that are both off; a choice of version leaves one entry.</item>
/// <item>A mod removed from the profile: one row, set aside (<see cref="IsRemoved"/>); the version still in the game, else the newest.</item>
/// <item>A mod the profile has nothing of: the newest version.</item>
/// <item>Mods off uses no mods: the versions in the game, else the newest.</item>
/// <item>Captured edits are rows of their own, except those of a removed mod.</item>
/// </list>
/// Pure, so it can be tested without the window.
/// </summary>
public sealed class ModRows
{
    private readonly Dictionary<string, PackageManifest> _packages;
    private readonly HashSet<string> _listed;
    private readonly bool _orderIsCustom;
    private readonly HashSet<string> _rows = new(StringComparer.Ordinal);
    private readonly HashSet<string> _removed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _rowOfMod = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<PackageManifest>> _versions;

    public static ModRows Of(InstallOverview o) => new(o.Status.Selected, o.Mods.Select(m => m.Package),
        o.Mods.Where(m => m.InGame).Select(m => m.Package.PackageId).ToHashSet(StringComparer.Ordinal), o.OrderIsCustom);

    public ModRows(ProfileState profile, IEnumerable<PackageManifest> packages, IReadOnlySet<string> inGame, bool orderIsCustom)
    {
        _orderIsCustom = orderIsCustom;
        var all = packages.ToList();
        _packages = all.ToDictionary(p => p.PackageId, StringComparer.Ordinal);
        _listed = profile.Entries.Select(e => e.PackageId).ToHashSet(StringComparer.Ordinal);
        _versions = all.Where(p => p.LayerOfModId is null).GroupBy(p => p.ModId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        var entriesOf = profile.Entries.Where(e => _packages.TryGetValue(e.PackageId, out var p) && p.LayerOfModId is null)
            .GroupBy(e => _packages[e.PackageId].ModId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        foreach (var (mod, versions) in _versions)
        {
            var entries = profile.IsSystemModsOff ? [] : entriesOf.GetValueOrDefault(mod) ?? [];
            var on = entries.Where(e => e.Enabled).Select(e => e.PackageId).ToList();
            var deployed = versions.Where(v => inGame.Contains(v.PackageId)).Select(v => v.PackageId).ToList();
            var newest = ProfileUpdates.Newest(versions)!.PackageId;
            List<string> mine;
            if (on.Count > 0) mine = on;
            else if (entries.Count > 0) mine = [entries[0].PackageId];
            else if (profile.IsSystemModsOff) mine = deployed.Count > 0 ? deployed : [newest];
            else if (profile.IsRemoved(mod))
            {
                mine = [deployed.Count > 0 ? deployed[0] : newest];
                _removed.Add(mine[0]);
            }
            else mine = [newest];
            _rows.UnionWith(mine);
            _rowOfMod[mod] = mine[0];
        }
        foreach (var layer in all.Where(p => p.LayerOfModId is not null))
            if (!(_rowOfMod.TryGetValue(layer.LayerOfModId!, out var row) && _removed.Contains(row))) _rows.Add(layer.PackageId);
    }

    /// <summary>The package is shown in the list.</summary>
    public bool IsRow(string packageId) => _rows.Contains(packageId);

    /// <summary>The row of a mod that was removed from the profile; it is shown apart from the others.</summary>
    public bool IsRemoved(string packageId) => _removed.Contains(packageId);

    /// <summary>
    /// The row that stands for a package: itself, else the row of its mod (another version of it is the one shown,
    /// or the package is an edit of a removed mod). Null for a package the library does not have.
    /// </summary>
    public string? RowOf(string packageId)
    {
        if (_rows.Contains(packageId)) return packageId;
        return _packages.TryGetValue(packageId, out var p) ? _rowOfMod.GetValueOrDefault(p.LayerOfModId ?? p.ModId) : null;
    }

    /// <summary>Every version of a mod in the library (captured edits aside), the newest first.</summary>
    public IReadOnlyList<PackageManifest> VersionsOf(string modId)
    {
        var rest = (_versions.GetValueOrDefault(modId) ?? []).ToList();
        var sorted = new List<PackageManifest>();
        while (ProfileUpdates.Newest(rest) is { } next)
        {
            sorted.Add(next);
            rest.Remove(next);
        }
        return sorted;
    }

    /// <summary>The given rows without CORE MODS, captured edits and removed mods: the load order the profile gets.</summary>
    public List<string> Ordered(IEnumerable<string> rowIds) =>
        rowIds.Where(id => IsRow(id) && !IsRemoved(id) && _packages[id] is { LayerOfModId: null } p && !IsCore(p)).ToList();

    /// <summary>
    /// The row counts in the load order: it is in <see cref="Ordered"/> and, with an order of its own, the profile
    /// lists it. A mod without an entry is not in modlist.txt, so a number for it would move the numbers of all mods
    /// below. In the game's default order there is no modlist.txt and nothing adds entries, so every row has its number.
    /// </summary>
    public bool IsNumbered(string rowId) => (!_orderIsCustom || _listed.Contains(rowId)) && Ordered([rowId]).Count == 1;

    /// <summary>
    /// What a switch for many mods may touch: rows only, and no removed mod. So it never switches on a version the
    /// profile does not use and never brings back a mod the user took out of the profile.
    /// </summary>
    public List<string> Switchable(IEnumerable<string> packageIds) =>
        packageIds.Where(id => IsRow(id) && !IsRemoved(id)).Distinct(StringComparer.Ordinal).ToList();

    private static bool IsCore(PackageManifest p) => p.Provides.Any(c => c.StartsWith("framework:", StringComparison.Ordinal));
}
