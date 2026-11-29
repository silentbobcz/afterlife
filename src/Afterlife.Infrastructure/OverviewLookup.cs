using Afterlife.Core;

namespace Afterlife.Infrastructure;

public static partial class OverviewBuilder
{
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
        private readonly Dictionary<string, NexusModInfo> _pages;
        private readonly Dictionary<string, NexusUpdate> _updates;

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
            foreach (var p in packages)
            {
                foreach (var cap in p.Provides)
                {
                    if (!_providersByCapability.TryGetValue(cap, out var list)) _providersByCapability[cap] = list = [];
                    list.Add(p);
                }
                if (NexusInfo.IdOf(p).Id is { } nid) _firstByNexusId.TryAdd(nid, p);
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
            var enabledFiles = new List<(string PackageId, string Path, string Key)>();
            foreach (var e in profile.Entries)
            {
                if (!e.Enabled || !byId.TryGetValue(e.PackageId, out var p)) continue;
                foreach (var f in p.Files)
                {
                    var key = GamePath.Parse(f.Target).Key;
                    enabledFiles.Add((p.PackageId, f.Target, key));
                    if (!_packagesByPath.TryGetValue(key, out var ids)) _packagesByPath[key] = ids = [];
                    if (ids.Count == 0 || ids[^1] != p.PackageId) ids.Add(p.PackageId);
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
        public NexusModInfo? PageOf(string? nexusId) => nexusId is null ? null : _pages.GetValueOrDefault(nexusId);
        public NexusUpdate? UpdateOf(string packageId) => _updates.GetValueOrDefault(packageId);
    }
}
