using Afterlife.Core;

namespace Afterlife.Infrastructure;

public static partial class OverviewBuilder
{
    /// <summary>
    /// Every path an enabled mod shares with another enabled mod, decided or not. The winner is the mod the user chose
    /// for the path when that choice counts, else the mod whose file the snapshot puts there. A chosen mod that the
    /// snapshot leaves out (another conflict holds it back) is the winner all the same, marked as waiting: its row
    /// must not offer the choice again, and the mod whose file the game has until then is named with it.
    /// </summary>
    private static List<ConflictInfo> Conflicts(PackageManifest p, Dictionary<string, PackageManifest> byId, ProfileState profile, Lookup lookup)
    {
        string Name(string id) => byId.TryGetValue(id, out var x) ? x.ModName : id;
        var list = new List<ConflictInfo>();
        if (profile.IsSystemModsOff) return list;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (path, key) in lookup.SharedPathsOf(p.PackageId))
        {
            if (!seen.Add(key)) continue;
            var ids = lookup.PackagesAtPath(key);
            var inSnapshot = lookup.FileAt(key)?.OwnerPackageId;
            var chosen = lookup.ChosenWinner(key);
            var waits = chosen is not null && chosen != inSnapshot;
            var winner = waits ? chosen : inSnapshot;
            list.Add(new ConflictInfo(path, winner is null ? null : Name(winner), winner == p.PackageId, ids.Select(Name).ToList(), winner,
                waits, lookup.IsUndecided(key), waits && inSnapshot is not null ? Name(inSnapshot) : null));
        }
        return list;
    }

    /// <summary>
    /// Why an included mod puts no file of its own into the game: the mods its files come from, or that it has none.
    /// Null when the snapshot takes a file from it, or from the user's captured edits of it (the mod is in the game,
    /// with those edits).
    /// </summary>
    private static string? NoOwnFilesText(PackageManifest p, Dictionary<string, PackageManifest> byId, Lookup lookup)
    {
        if (p.Files.Count == 0) return I18n.Text("This mod has no files, so there is nothing to put into the game.");
        var owners = new List<string>();
        foreach (var f in p.Files)
        {
            if (lookup.FileAt(GamePath.Parse(f.Target).Key)?.OwnerPackageId is not { } owner) continue;
            if (owner == p.PackageId || (byId.TryGetValue(owner, out var source) && source.LayerOfModId == p.ModId)) return null;
            if (!owners.Contains(owner)) owners.Add(owner);
        }
        if (owners.Count == 0) return I18n.Text("No file of this mod goes into the game in this profile, so there is nothing to apply for it.");
        var names = string.Join(", ", owners.Take(3).Select(id => byId.TryGetValue(id, out var x) ? x.ModName : id))
            + (owners.Count > 3 ? I18n.Format($" +{owners.Count - 3} more") : "");
        return I18n.Format($"Every file of this mod comes from {names} in this profile (the chosen winner, or the same content), so it adds nothing of its own ")
            + I18n.Text("and has nothing to apply. The Conflicts tab lists the files.");
    }

    /// <summary>
    /// Everything the per-mod loop in <see cref="Build"/> asks repeatedly, computed once: without it every mod filtered
    /// The whole ledger, every collection and the whole package list, and read its Nexus rows from the database.
    /// </summary>
    private sealed class Lookup
    {
        private readonly Dictionary<string, PackageManifest> _mainByModId;
        private readonly Dictionary<string, List<string>> _ledgerPathsByOwner;
        private readonly Dictionary<string, List<string>> _collectionNames = new(StringComparer.Ordinal);
        private readonly HashSet<string> _inCollectionOptional = new(StringComparer.Ordinal);
        private readonly HashSet<string> _inCollectionRequired = new(StringComparer.Ordinal);
        private readonly HashSet<string> _orderLocked = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<Issue>> _issuesByPackage;
        private readonly Dictionary<string, List<PackageManifest>> _providersByCapability = new(StringComparer.Ordinal);
        private readonly Dictionary<string, PackageManifest> _firstByNexusId = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _packagesByPath = new(StringComparer.Ordinal); // enabled mods per path key, in profile order
        private readonly Dictionary<string, List<(string Path, string Key)>> _sharedByPackage = new(StringComparer.Ordinal);
        private readonly Dictionary<string, DesiredFile> _fileByKey;
        private readonly IReadOnlyDictionary<string, string> _pathWinners;
        private readonly HashSet<string> _sidelined; // left out for another reason than a file conflict
        private readonly HashSet<string> _differing = new(StringComparer.Ordinal); // path keys whose contenders bring different content
        private readonly Dictionary<string, NexusModInfo> _pages;
        private readonly Dictionary<string, NexusUpdate> _updates;
        private readonly HashSet<string> _otherVersions; // not the version of their mod the profile uses

        public Dictionary<string, int> LedgerOwners { get; }

        public Lookup(IReadOnlyList<PackageManifest> packages, IReadOnlyDictionary<string, LedgerEntry> ledger, IReadOnlyList<CollectionRecord> collections,
            ProfileState profile, DeploymentSnapshot snapshot, Dictionary<string, NexusModInfo> pages, Dictionary<string, NexusUpdate> updates)
        {
            _pages = pages;
            _updates = updates;
            _mainByModId = packages.Where(p => p.LayerOfModId is null).GroupBy(p => p.ModId, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            _ledgerPathsByOwner = ledger.Values.GroupBy(l => l.Owner, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(l => GamePath.Parse(l.Path).Key).ToList(), StringComparer.Ordinal);
            LedgerOwners = _ledgerPathsByOwner.ToDictionary(x => x.Key, x => x.Value.Count, StringComparer.Ordinal);
            _issuesByPackage = snapshot.Issues.Where(i => i.PackageId is not null).GroupBy(i => i.PackageId!, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            _pathWinners = profile.PathWinners;
            // a mod left out for a missing requirement or as a layer without its mod does not take part in file conflicts
            _sidelined = snapshot.ExcludedPackages.Where(id => !HeldByFileConflict(id)).ToHashSet(StringComparer.Ordinal);
            foreach (var p in packages)
            {
                foreach (var cap in p.Provides)
                {
                    if (!_providersByCapability.TryGetValue(cap, out var list)) _providersByCapability[cap] = list = [];
                    list.Add(p);
                }
                // of two versions the one in the game says whether the mod is there
                if (NexusInfo.IdOf(p).Id is { } nid && !_firstByNexusId.TryAdd(nid, p)
                    && LedgerOwners.ContainsKey(p.PackageId) && !LedgerOwners.ContainsKey(_firstByNexusId[nid].PackageId)) _firstByNexusId[nid] = p;
            }
            foreach (var r in collections)
            {
                foreach (var pid in r.PackageOf.Values.Distinct())
                {
                    if (!_collectionNames.TryGetValue(pid, out var names)) _collectionNames[pid] = names = [];
                    names.Add(r.Name);
                    if (r.OrderLocked && r.ProfileId == profile.Id) _orderLocked.Add(pid);
                }
                foreach (var item in r.Revision.Items)
                    if (r.PackageOf.TryGetValue(item.Key, out var pid)) (item.Optional ? _inCollectionOptional : _inCollectionRequired).Add(pid);
            }
            _fileByKey = new Dictionary<string, DesiredFile>(StringComparer.Ordinal);
            foreach (var f in snapshot.Files) _fileByKey.TryAdd(GamePath.Parse(f.Path).Key, f);
            var byId = new Dictionary<string, PackageManifest>(StringComparer.Ordinal);
            foreach (var p in packages) byId.TryAdd(p.PackageId, p);
            _otherVersions = ProfileUpdates.OtherVersions(profile, byId);
            var enabledFiles = new List<(string PackageId, string Path, string Key)>();
            var firstHash = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var e in profile.Entries)
            {
                if (!e.Enabled || !byId.TryGetValue(e.PackageId, out var p)) continue;
                var contends = !_sidelined.Contains(p.PackageId);
                foreach (var f in p.Files)
                {
                    var key = GamePath.Parse(f.Target).Key;
                    enabledFiles.Add((p.PackageId, f.Target, key));
                    if (!_packagesByPath.TryGetValue(key, out var ids)) _packagesByPath[key] = ids = [];
                    if (ids.Count == 0 || ids[^1] != p.PackageId) ids.Add(p.PackageId);
                    if (!contends) continue;
                    if (!firstHash.TryGetValue(key, out var hash)) firstHash[key] = f.Hash;
                    else if (!string.Equals(hash, f.Hash, StringComparison.Ordinal)) _differing.Add(key);
                }
            }
            // each path parsed once: the shared paths of every enabled mod, for the Conflicts tab
            foreach (var (pid, path, key) in enabledFiles)
            {
                if (_packagesByPath[key].Count < 2) continue;
                if (!_sharedByPackage.TryGetValue(pid, out var shared)) _sharedByPackage[pid] = shared = [];
                shared.Add((path, key));
            }
        }

        public PackageManifest? MainOf(string modId) => _mainByModId.GetValueOrDefault(modId);
        public IEnumerable<string> OwnedPaths(string packageId) => _ledgerPathsByOwner.GetValueOrDefault(packageId) ?? [];
        public List<Issue> IssuesOf(string packageId) => _issuesByPackage.TryGetValue(packageId, out var l) ? new List<Issue>(l) : [];
        public IReadOnlyList<string> CollectionNames(string packageId) => _collectionNames.GetValueOrDefault(packageId) ?? [];
        public bool IsCollectionOptional(string packageId) => _inCollectionOptional.Contains(packageId) && !_inCollectionRequired.Contains(packageId);
        public bool IsOrderLocked(string packageId) => _orderLocked.Contains(packageId);
        public List<PackageManifest> ProvidersOf(string capability) => _providersByCapability.GetValueOrDefault(capability) ?? [];
        public PackageManifest? FirstWithNexusId(string nexusId) => _firstByNexusId.GetValueOrDefault(nexusId);
        public IReadOnlyList<string> PackagesAtPath(string key) => _packagesByPath.GetValueOrDefault(key) ?? [];
        /// <summary>The paths of an enabled mod that another enabled mod has too (path as the mod spells it, and its key).</summary>
        public IReadOnlyList<(string Path, string Key)> SharedPathsOf(string packageId) => _sharedByPackage.GetValueOrDefault(packageId) ?? [];
        public DesiredFile? FileAt(string key) => _fileByKey.GetValueOrDefault(key);
        private bool HeldByFileConflict(string packageId) =>
            _issuesByPackage.TryGetValue(packageId, out var issues) && issues.Any(i => i.Kind == IssueKind.FileConflict);
        /// <summary>
        /// The mod the user chose for a path, when the choice counts: the mod is switched on, has the path and is not
        /// left out for a missing requirement. Null otherwise; the snapshot ignores such a choice the same way.
        /// </summary>
        public string? ChosenWinner(string key) =>
            _pathWinners.TryGetValue(key, out var id) && !_sidelined.Contains(id) && PackagesAtPath(key).Contains(id) ? id : null;
        /// <summary>The mods that take part bring different content for the path and no choice counts: it holds mods back.</summary>
        public bool IsUndecided(string key) => _differing.Contains(key) && ChosenWinner(key) is null;
        public NexusModInfo? PageOf(string? nexusId) => nexusId is null ? null : _pages.GetValueOrDefault(nexusId);
        /// <summary>The update on offer; none for a version the profile does not use because it has another one of the same mod.</summary>
        public NexusUpdate? UpdateOf(string packageId) => _otherVersions.Contains(packageId) ? null : _updates.GetValueOrDefault(packageId);
    }
}
