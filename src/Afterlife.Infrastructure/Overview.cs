using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>Colour role of a status (AFTERLIFE-architektura-v2.1.md, "Barvy a priorita sdělení").</summary>
public enum Tone { Neutral, Ok, Info, Warn, Block, Brand, Plain, Category }

public enum ModState
{
    Off,
    Deployed,
    PendingAdd,
    PendingUpdate,
    PendingRemoval,
    MissingRequirement,
    Conflict,
    FileInTheWay,
    ChangedOutside,
    HeldBack,
    UserLayerInactive,
}

public sealed record ProfileSummary(string Id, string Name, bool IsSystem, int Wanted, bool IsSelected, bool IsDeployed);

public sealed record RequirementStatus(string Capability, string Name, string Status, Tone Tone, string? ProviderPackageId, bool CanOverride)
{
    /// <summary>Where it was found: "files", "scripts", "Nexus page" or a combination.</summary>
    public string Source { get; init; } = "files";
    /// <summary>Page of the required mod on Nexus, when known.</summary>
    public string? NexusUrl { get; init; }
}

/// <summary>
/// One conflicting file of a mod. <paramref name="WinnerId"/> is the package that wins it now; null when the winner
/// is held back (then <paramref name="WinnerName"/> is null too).
/// </summary>
public sealed record ConflictInfo(string Path, string? WinnerName, bool ThisModWins, IReadOnlyList<string> Providers, string? WinnerId = null);

public sealed record InstallMapLine(string Folder, string Summary);

public sealed record FrameworkStatus(string Name, string Detail, Tone Tone);

public enum CoreSource { InGame, Library, Manual, Missing }

public sealed record NexusRequirementStatus(string Name, string Url, string Status, Tone Tone, bool External, string? Notes)
{
    public string? ModId { get; init; }
    /// <summary>Nexus has no "optional" flag; a note starting with Optional/Recommended marks it optional.</summary>
    public bool Optional => NexusInfo.IsOptionalNote(Notes);
}

/// <summary>A mod in the library that is switched off but needed by a mod being switched on.</summary>
public sealed record InactiveRequirement(string PackageId, string Name, string NeededBy, string What);

/// <summary>One row of the core table in the header.</summary>
public sealed record CoreModStatus(string Capability, string Name, string? Version, CoreSource Source, string? NexusUrl, bool Optional, string? PackageId)
{
    public string SourceLabel => Source switch
    {
        CoreSource.InGame => "AFTERLIFE",
        CoreSource.Library => "LIBRARY",
        CoreSource.Manual => "MANUAL",
        _ => Optional ? "OPTIONAL" : "MISSING",
    };
}

public sealed record ModOverview(
    PackageManifest Package,
    bool Wanted,
    bool InGame,
    bool Included,
    ModState State,
    string StateLabel,
    Tone Tone,
    bool HasOverride,
    string Explanation,
    IReadOnlyList<RequirementStatus> Requirements,
    IReadOnlyList<ConflictInfo> Conflicts,
    IReadOnlyList<InstallMapLine> InstallMap,
    IReadOnlyList<Issue> Issues)
{
    /// <summary>Nexus mod id; confirmed when downloaded/linked or a core mod from the catalog, else guessed from the file name.</summary>
    public string? NexusId { get; init; }
    public bool NexusConfirmed { get; init; }
    /// <summary>Cached description of the Nexus page.</summary>
    public NexusModInfo? Nexus { get; init; }
    /// <summary>Mods the Nexus page lists as required, with their status here.</summary>
    public IReadOnlyList<NexusRequirementStatus> RequirementLinks { get; init; } = [];
    public string? NexusUrl => NexusId is null ? null : $"https://www.nexusmods.com/cyberpunk2077/mods/{NexusId}";

    /// <summary>A newer file on Nexus.</summary>
    public NexusUpdate? Update { get; init; }

    /// <summary>Collections this mod belongs to (names).</summary>
    public IReadOnlyList<string> Collections { get; init; } = [];
    public bool CollectionOptional { get; init; }
    /// <summary>The collection fixes its place in the load order of this profile.</summary>
    public bool OrderLocked { get; init; }

    /// <summary>Required mods that are missing (files or Nexus page, not optional ones), for the warning in the row.</summary>
    public IReadOnlyList<string> Missing =>
        Requirements.Where(r => r.Tone == Tone.Block || r.Status is "not in library" or "in library · not enabled").Select(r => r.Name)
            .Concat(RequirementLinks.Where(r => !r.External && !r.Optional && r.Status == "not in library").Select(r => r.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Provides a framework capability: listed in the CORE chapter.</summary>
    public bool IsCore => Package.Provides.Any(c => c.StartsWith("framework:", StringComparison.Ordinal));
}

public sealed record InstallOverview(
    StatusReport Status,
    IReadOnlyList<ProfileSummary> Profiles,
    IReadOnlyList<ModOverview> Mods,
    PreviewResult Preview,
    IReadOnlyList<FrameworkStatus> Frameworks,
    IReadOnlyList<(string Path, long Size)> Unmanaged,
    IReadOnlyList<string> ArchiveNames,
    bool CanLaunch,
    string LaunchHint,
    string ChangesSummary)
{
    public int PendingChanges => Preview.Plan.Steps.Count;
    public IReadOnlyList<DetectedMod> Detected => Preview.Scan.Detected;
    public IReadOnlyList<RemovedBatch> RemovedBatches { get; init; } = [];
    public IReadOnlyList<CoreModStatus> CoreMods { get; init; } = [];
    /// <summary>The selected profile uses its own load order; otherwise the game loads archives alphabetically.</summary>
    public bool OrderIsCustom { get; init; }
    public bool IsDeployedProfile => Status.LastGeneration?.ProfileId == Status.Selected.Id;
}

/// <summary>
/// Read model for the main window: derives what each row, chip and detail tab should say from one preview.
/// Pure derivation over coordinator state; no writes besides the scan that Preview already does.
/// </summary>
public static class OverviewBuilder
{
    /// <summary>
    /// Mods that the given mods need (directly or through another needed mod) which are in the library but
    /// Switched off in the selected profile. Requirements from files and the Nexus page (not the ones marked optional).
    /// </summary>
    public static IReadOnlyList<InactiveRequirement> InactiveRequirements(InstallOverview o, IEnumerable<string> packageIds)
    {
        var byId = o.Mods.ToDictionary(m => m.Package.PackageId, StringComparer.Ordinal);
        var turningOn = packageIds.ToHashSet(StringComparer.Ordinal);
        var result = new List<InactiveRequirement>();
        var seen = new HashSet<string>(turningOn, StringComparer.Ordinal);
        var queue = new Queue<string>(turningOn);
        while (queue.Count > 0)
        {
            if (!byId.TryGetValue(queue.Dequeue(), out var m)) continue;
            var needs = new List<(string Id, string What)>();
            foreach (var r in m.Requirements)
                if (r.ProviderPackageId is { } pid && r.Tone != Tone.Ok) needs.Add((pid, r.Name));
            foreach (var r in m.RequirementLinks.Where(r => !r.External && !r.Optional && r.ModId is not null))
                foreach (var x in o.Mods.Where(x => NexusInfo.IdOf(x.Package).Id == r.ModId)) needs.Add((x.Package.PackageId, r.Name));
            foreach (var (id, what) in needs)
            {
                if (!byId.TryGetValue(id, out var provider) || provider.Wanted || !seen.Add(id)) continue;
                result.Add(new InactiveRequirement(id, provider.Package.ModName, m.Package.ModName, what));
                queue.Enqueue(id);
            }
        }
        return result;
    }

    /// <summary>
    /// Mods switched on in the selected profile that need one of the given mods (directly or through another
    /// Such mod), from files or the Nexus page. Only when no other switched-on mod provides the same thing.
    /// </summary>
    public static IReadOnlyList<InactiveRequirement> ActiveDependents(InstallOverview o, IEnumerable<string> packageIds)
    {
        var turningOff = packageIds.ToHashSet(StringComparer.Ordinal);
        var result = new List<InactiveRequirement>();
        var changed = true;
        while (changed)
        {
            changed = false;
            var offNexus = o.Mods.Where(m => turningOff.Contains(m.Package.PackageId)).Select(m => NexusInfo.IdOf(m.Package).Id).OfType<string>().ToHashSet();
            var stillOn = o.Mods.Where(m => m.Wanted && !turningOff.Contains(m.Package.PackageId)).ToList();
            foreach (var m in stillOn)
            {
                string? why = null;
                foreach (var r in m.Requirements)
                {
                    if (r.ProviderPackageId is not { } pid || !turningOff.Contains(pid)) continue;
                    var other = stillOn.Any(x => x.Package.PackageId != m.Package.PackageId && x.Package.Provides.Contains(r.Capability));
                    if (!other) { why = $"{r.Name} ({o.Mods.First(x => x.Package.PackageId == pid).Package.ModName})"; break; }
                }
                if (why is null)
                    foreach (var r in m.RequirementLinks.Where(r => !r.External && !r.Optional && r.ModId is not null && offNexus.Contains(r.ModId)))
                    {
                        var other = stillOn.Any(x => NexusInfo.IdOf(x.Package).Id == r.ModId);
                        if (!other) { why = r.Name; break; }
                    }
                if (why is null) continue;
                turningOff.Add(m.Package.PackageId);
                result.Add(new InactiveRequirement(m.Package.PackageId, m.Package.ModName, why, why));
                changed = true;
            }
        }
        return result;
    }

    /// <summary>
    /// Switched-on mods the given mods need (files or Nexus page) that nothing else switched on needs once they
    /// Are off. Core mods are never offered.
    /// </summary>
    public static IReadOnlyList<InactiveRequirement> UnneededRequirements(InstallOverview o, IEnumerable<string> turningOffIds)
    {
        var off = turningOffIds.ToHashSet(StringComparer.Ordinal);
        var byId = o.Mods.ToDictionary(m => m.Package.PackageId, StringComparer.Ordinal);
        var candidates = RequirementsOf(o, byId, off);
        var baseline = ActiveDependents(o, off).Select(d => d.PackageId).ToHashSet(StringComparer.Ordinal);
        var result = new List<InactiveRequirement>();
        foreach (var (id, by) in candidates)
        {
            if (off.Contains(id) || !byId.TryGetValue(id, out var c) || !c.Wanted || c.IsCore) continue;
            var with = ActiveDependents(o, off.Append(id)).Select(d => d.PackageId).Where(x => x != id);
            if (with.All(baseline.Contains)) result.Add(new InactiveRequirement(id, c.Package.ModName, by, by));
        }
        return result;
    }

    /// <summary>
    /// Switched-on mods the given mods need that stay on when they go off because another switched-on mod
    /// needs them too. <paramref name="unneeded"/> are the ones offered to switch off. Core mods always stay on
    /// and are left out, so switching off an ordinary script mod does not ask anything. What names who else needs it.
    /// </summary>
    public static IReadOnlyList<InactiveRequirement> KeptRequirements(InstallOverview o, IEnumerable<string> turningOffIds,
        IEnumerable<InactiveRequirement> unneeded)
    {
        var off = turningOffIds.ToHashSet(StringComparer.Ordinal);
        var offered = unneeded.Select(u => u.PackageId).ToHashSet(StringComparer.Ordinal);
        var byId = o.Mods.ToDictionary(m => m.Package.PackageId, StringComparer.Ordinal);
        var stillOn = o.Mods.Where(m => m.Wanted && !off.Contains(m.Package.PackageId)).ToList();
        var result = new List<InactiveRequirement>();
        foreach (var (id, by) in RequirementsOf(o, byId, off))
        {
            if (off.Contains(id) || offered.Contains(id) || !byId.TryGetValue(id, out var c) || !c.Wanted || c.IsCore) continue;
            var nexusId = NexusInfo.IdOf(c.Package).Id;
            var other = stillOn.FirstOrDefault(m => m.Package.PackageId != id
                && (m.Requirements.Any(r => r.ProviderPackageId == id)
                    || (nexusId is not null && m.RequirementLinks.Any(r => !r.External && r.ModId == nexusId))));
            var why = other is not null ? $"also needed by {other.Package.ModName}" : "another mod still needs it";
            result.Add(new InactiveRequirement(id, c.Package.ModName, by, why));
        }
        return result;
    }

    /// <summary>Package id of every mod the given mods need (files or Nexus page), with the name of the first mod that needs it.</summary>
    private static Dictionary<string, string> RequirementsOf(InstallOverview o, Dictionary<string, ModOverview> byId, IEnumerable<string> ids)
    {
        var needs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (!byId.TryGetValue(id, out var m)) continue;
            foreach (var r in m.Requirements)
                if (r.ProviderPackageId is { } pid) needs.TryAdd(pid, m.Package.ModName);
            foreach (var r in m.RequirementLinks.Where(r => !r.External && r.ModId is not null))
                foreach (var x in o.Mods.Where(x => NexusInfo.IdOf(x.Package).Id == r.ModId)) needs.TryAdd(x.Package.PackageId, m.Package.ModName);
        }
        return needs;
    }

    /// <param name="rescan">false: only profiles changed since the last overview, reuse the last scan of the game folder.</param>
    public static InstallOverview Build(InstallCoordinator c, bool rescan = true)
    {
        var status = c.Status();
        var preview = c.Preview(rescan: rescan);
        var snapshot = preview.Snapshot;
        var profile = status.Selected;
        var packages = c.Store.GetPackages();
        var collections = CollectionStore.List(c.Store);
        var byId = packages.ToDictionary(p => p.PackageId);
        var ledger = c.Store.GetLedger();
        var lookup = new Lookup(packages, ledger, collections, profile, snapshot, NexusInfo.LoadAll(c.Store), NexusUpdates.LoadAll(c.Store));
        var ledgerOwners = lookup.LedgerOwners;
        var lastIncluded = status.LastGeneration is null || status.Unfinished is not null
            ? new HashSet<string>()
            : Json.Deserialize<DeploymentSnapshot>(status.LastGeneration.SnapshotJson).IncludedPackages.ToHashSet();
        var included = snapshot.IncludedPackages.ToHashSet();
        var external = preview.Scan.ExternalCapabilities;

        var profiles = c.Profiles
            .OrderBy(p => p.IsSystemModsOff)
            .Select(p => new ProfileSummary(p.Id, p.Name, p.IsSystemModsOff, p.Entries.Count(e => e.Enabled), p.Id == profile.Id,
                status.Unfinished is null && status.LastGeneration?.ProfileId == p.Id))
            .ToList();

        var blockersByPath = preview.Plan.Blockers.Concat(preview.Plan.Warnings.Where(w => w.Kind == IssueKind.ModifiedManagedFile)).Where(b => b.Path is not null)
            .GroupBy(b => GamePath.Parse(b.Path!).Key).ToDictionary(g => g.Key, g => g.ToList());
        var stepsByOwner = preview.Plan.Steps
            .Select(s => (s, owner: s.Kind == StepKind.Remove || s.Kind == StepKind.Forget
                ? (ledger.TryGetValue(GamePath.Parse(s.Path).Key, out var le) ? le.Owner : null)
                : s.Owner))
            .Where(x => x.owner is not null)
            .GroupBy(x => x.owner!).ToDictionary(g => g.Key, g => g.Select(x => x.s).ToList());

        var mods = new List<ModOverview>();
        var entryIndex = profile.Entries.Select((e, i) => (e.PackageId, i)).ToDictionary(x => x.PackageId, x => x.i);
        int OrderOf(PackageManifest p)
        {
            var id = p.LayerOfModId is null ? p.PackageId : lookup.MainOf(p.LayerOfModId)?.PackageId ?? p.PackageId;
            return entryIndex.TryGetValue(id, out var i) ? i : int.MaxValue;
        }
        var custom = profile.ArchiveOrder.Custom;
        var sorted = packages
            .OrderBy(p => p.Provides.Any(c => c.StartsWith("framework:", StringComparison.Ordinal)) ? 0 : 1)
            .ThenBy(p => custom ? OrderOf(p) : 0)
            .ThenBy(p => p.LayerOfModId is null ? p.ModName : (lookup.MainOf(p.LayerOfModId)?.ModName ?? p.LayerOfModId) + " ~", StringComparer.OrdinalIgnoreCase);
        foreach (var p in sorted)
        {
            var wanted = profile.IsEnabled(p.PackageId);
            var inGame = ledgerOwners.ContainsKey(p.PackageId) || lastIncluded.Contains(p.PackageId);
            var isIncluded = included.Contains(p.PackageId);
            var issues = lookup.IssuesOf(p.PackageId);
            // nothing is blocked in the usual case: then no path of any mod has to be looked at
            List<Issue> pathBlockers = blockersByPath.Count == 0 ? [] : p.Files.Select(f => GamePath.Parse(f.Target).Key).Concat(lookup.OwnedPaths(p.PackageId)).Distinct()
                .SelectMany(k => blockersByPath.TryGetValue(k, out var l) ? l : []).ToList();
            issues.AddRange(pathBlockers);
            stepsByOwner.TryGetValue(p.PackageId, out var mySteps);
            mySteps ??= [];
            var hasOverride = profile.Overrides.Any(o => o.PackageId == p.PackageId);
            var (nexusId, nexusConfirmed) = NexusInfo.IdOf(p);
            var page = lookup.PageOf(nexusId);

            var (state, label, tone, explanation) = Classify(p, wanted, inGame, isIncluded, issues, mySteps, profile.IsSystemModsOff);
            mods.Add(new ModOverview(p, wanted, inGame, isIncluded, state, label, tone, hasOverride, explanation,
                Requirements(p, profile, lookup, included, external, ledgerOwners, page),
                Conflicts(p, byId, profile, lookup),
                InstallMap(p), issues)
            {
                NexusId = nexusId,
                NexusConfirmed = nexusConfirmed,
                Nexus = page,
                Update = lookup.UpdateOf(p.PackageId),
                Collections = lookup.CollectionNames(p.PackageId),
                CollectionOptional = lookup.IsCollectionOptional(p.PackageId),
                OrderLocked = lookup.IsOrderLocked(p.PackageId),
                RequirementLinks = NexusLinks(page, lookup, ledgerOwners, external),
            });
        }

        var frameworks = Frameworks(snapshot, byId, external, ledgerOwners, preview.Scan.ExternalVersions);
        var archiveNames = snapshot.Files.Select(f => GamePath.Parse(f.Path))
            .Where(g => string.Equals(g.ParentValue, "archive/pc/mod", StringComparison.OrdinalIgnoreCase) && g.Extension == ".archive")
            .Select(g => g.FileName).ToList();

        var (canLaunch, hint) = LaunchState(status, preview);
        return new InstallOverview(status, profiles, mods, preview, frameworks, preview.Scan.Unmanaged, archiveNames, canLaunch, hint, Summary(preview.Plan, preview.Snapshot))
        {
            RemovedBatches = c.Removed.List(),
            CoreMods = CoreMods(byId, external, ledgerOwners, preview.Scan.ExternalVersions),
            OrderIsCustom = custom,
        };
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

    private static (ModState, string, Tone, string) Classify(PackageManifest p, bool wanted, bool inGame, bool included,
        List<Issue> issues, List<PlanStep> steps, bool modsOff)
    {
        // Priority: safety blockers → outside change awaiting decision → pending operation → normal state.
        if (wanted && issues.Any(i => i.Kind == IssueKind.MissingRequirement && i.Severity == Severity.Blocking))
            return (ModState.MissingRequirement, "× MISSING REQUIREMENT", Tone.Block, "Wanted in this profile, but held back until its requirement is available.");
        var foreign = issues.Where(i => i.Kind == IssueKind.ForeignFileAtTarget && i.Path is not null).Select(i => i.Path!).Distinct().ToList();
        if (foreign.Count > 0)
            return (ModState.FileInTheWay, "× FILE IN THE WAY", Tone.Block,
                $"{Plural.Of(foreign.Count, "file")} at this mod's paths {Plural.Word(foreign.Count, "is", "are")} already in the game with other content and {Plural.Word(foreign.Count, "was", "were")} not written by AFTERLIFE "
                + $"(for example left from a manual install): {string.Join(", ", foreign.Take(3))}{(foreign.Count > 3 ? $" +{foreign.Count - 3} more" : "")}. "
                + "Nothing was overwritten. REPLACE moves them aside (restorable in Scan manual mods); DISCARD IMPORT keeps them and drops this mod.");
        if (issues.Any(i => i.Kind == IssueKind.ModifiedManagedFile))
            return (ModState.ChangedOutside, "! CHANGED OUTSIDE", Tone.Warn, "Some of this mod's files were changed outside AFTERLIFE. They stay as they are; when the mod is updated or switched off, APPLY asks whether to keep or discard them, and a copy goes to the library.");
        if (wanted && issues.Any(i => i.Kind == IssueKind.FileConflict))
            return (ModState.Conflict, "! CONFLICT · DECIDE", Tone.Warn, "Another mod provides the same file. Choose which one wins on the Conflicts tab.");
        if (wanted && !included && p.LayerOfModId is not null)
            return (ModState.UserLayerInactive, "– WAITING FOR MOD", Tone.Neutral, "Your captured edits apply only while their mod is enabled.");
        if (wanted && !included)
            return (ModState.HeldBack, "! HELD BACK", Tone.Warn, "Wanted in this profile, but not deployable right now.");
        if (wanted && included && !inGame)
            return (ModState.PendingAdd, "+ PENDING · APPLY", Tone.Info, "Will be added to the game when you apply.");
        if (wanted && included && steps.Count > 0)
            return (ModState.PendingUpdate, "↻ PENDING · APPLY", Tone.Info, "Changes for this mod are ready; apply to update the game.");
        if (!wanted && inGame)
            return (ModState.PendingRemoval, "− PENDING REMOVAL", Tone.Info, modsOff
                ? "Mods off removes every managed file when you apply."
                : "Will be removed from the game when you apply.");
        if (wanted && included && inGame)
            return (ModState.Deployed, "✓ DEPLOYED", Tone.Ok, "In the game and verified after the last apply.");
        return (ModState.Off, "– OFF", Tone.Neutral, "In the library, not in this profile.");
    }

    private static List<RequirementStatus> Requirements(PackageManifest p, ProfileState profile, Lookup lookup,
        HashSet<string> included, IReadOnlySet<string> external, Dictionary<string, int> ledgerOwners, NexusModInfo? page)
    {
        var list = new List<RequirementStatus>();
        foreach (var r in p.Requirements.Where(r => r.Mandatory))
        {
            var name = Capabilities.DisplayName(r.Capability);
            var providers = lookup.ProvidersOf(r.Capability);
            var includedProvider = providers.FirstOrDefault(x => included.Contains(x.PackageId));
            var overridden = profile.Overrides.Any(o => o.PackageId == p.PackageId && o.Capability == r.Capability);
            RequirementStatus s;
            if (external.Contains(r.Capability))
                s = new(r.Capability, name, "installed manually", Tone.Ok, null, false);
            else if (includedProvider is not null)
                s = new(r.Capability, name, ledgerOwners.ContainsKey(includedProvider.PackageId) ? "deployed" : "in profile · apply", Tone.Ok, includedProvider.PackageId, false);
            else if (overridden)
                s = new(r.Capability, name, "overridden", Tone.Warn, null, false);
            else if (providers.Any(x => profile.IsEnabled(x.PackageId)))
                s = new(r.Capability, name, "held back", Tone.Warn, providers.First(x => profile.IsEnabled(x.PackageId)).PackageId, true);
            else if (providers.Count > 0)
                s = new(r.Capability, name, "in library · not enabled", Tone.Warn, providers[0].PackageId, true);
            else
                s = new(r.Capability, name, "not in library", Tone.Block, null, true);
            var nexusId = FrameworkCatalog.Find(r.Capability)?.NexusModId;
            var onPage = nexusId is not null && page is not null && page.Requirements.Any(x => x.ModId == nexusId);
            var source = r.Origin switch { "nexus" => "Nexus page", "content" => "scripts", _ => "files" };
            if (onPage && source != "Nexus page") source += " · Nexus page";
            list.Add(s with { Source = source, NexusUrl = nexusId is null ? null : $"https://www.nexusmods.com/{NxmLink.Cyberpunk}/mods/{nexusId}" });
        }
        return list;
    }

    /// <summary>
    /// Every path an enabled mod shares with another enabled mod, decided or not: the winner is the mod whose file the
    /// snapshot puts there (null when none of them is in the game, i.e. all are held back).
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
            var winner = lookup.FileAt(key)?.OwnerPackageId;
            list.Add(new ConflictInfo(path, winner is null ? null : Name(winner), winner == p.PackageId, ids.Select(Name).ToList(), winner));
        }
        return list;
    }

    private static readonly string[] MapRoots =
    {
        "archive/pc/mod", "r6/scripts", "r6/tweaks", "r6/input", "bin/x64/plugins/cyber_engine_tweaks/mods", "red4ext/plugins", "red4ext", "bin/x64",
    };

    public static List<InstallMapLine> InstallMap(PackageManifest p)
    {
        return p.Files
            .GroupBy(f => MapRoots.FirstOrDefault(r => f.Target.StartsWith(r + "/", StringComparison.OrdinalIgnoreCase)) ?? f.Target.Split('/')[0])
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new InstallMapLine(g.Key, string.Join(" · ", g
                .GroupBy(f => Path.GetExtension(f.Target).ToLowerInvariant())
                .OrderByDescending(x => x.Count())
                .Select(x => $"{x.Count()} {(x.Key.Length == 0 ? "file" : x.Key)}"))))
            .ToList();
    }

    private static List<FrameworkStatus> Frameworks(DeploymentSnapshot snapshot, Dictionary<string, PackageManifest> byId,
        IReadOnlySet<string> external, Dictionary<string, int> ledgerOwners, IReadOnlyDictionary<string, string?> externalVersions)
    {
        var list = new List<FrameworkStatus>();
        foreach (var contract in FrameworkCatalog.Contracts)
        {
            var name = ShortName(contract.Capability);
            var deployed = byId.Values.FirstOrDefault(p => p.Provides.Contains(contract.Capability) && ledgerOwners.ContainsKey(p.PackageId));
            if (deployed is not null) list.Add(new FrameworkStatus(name, deployed.Version, Tone.Ok));
            else if (external.Contains(contract.Capability))
                list.Add(new FrameworkStatus(name, externalVersions.TryGetValue(contract.Capability, out var v) && v is not null ? $"{v} · manual" : "manual", Tone.Neutral));
        }
        return list;
    }

    private static List<NexusRequirementStatus> NexusLinks(NexusModInfo? info, Lookup lookup, Dictionary<string, int> ledgerOwners, IReadOnlySet<string> external)
    {
        if (info is null) return [];
        var list = new List<NexusRequirementStatus>();
        foreach (var r in info.Requirements)
        {
            if (FrameworkCatalog.CapabilityOfNexusId(r.ModId) is not null) continue; // merged into the requirement list above
            if (r.External) { list.Add(new(r.Name, r.Url, "outside Nexus", Tone.Neutral, true, r.Notes)); continue; }
            var have = lookup.FirstWithNexusId(r.ModId);
            var manual = FrameworkCatalog.CapabilityOfNexusId(r.ModId) is { } cap && external.Contains(cap);
            var (status, tone) = have is null ? (manual ? ("installed by hand", Tone.Ok) : ("not in library", Tone.Warn))
                : ledgerOwners.ContainsKey(have.PackageId) ? ("deployed", Tone.Ok) : ("in library · not deployed", Tone.Info);
            list.Add(new(r.Name, r.Url, status, tone, false, r.Notes) { ModId = r.ModId });
        }
        return list;
    }

    private static List<CoreModStatus> CoreMods(Dictionary<string, PackageManifest> byId, IReadOnlySet<string> external,
        Dictionary<string, int> ledgerOwners, IReadOnlyDictionary<string, string?> externalVersions)
    {
        var list = new List<CoreModStatus>();
        foreach (var c in FrameworkCatalog.Contracts)
        {
            var name = c.ShortName.Length > 0 ? c.ShortName : ShortName(c.Capability);
            var providers = byId.Values.Where(p => p.Provides.Contains(c.Capability)).ToList();
            var deployed = providers.FirstOrDefault(p => ledgerOwners.ContainsKey(p.PackageId));
            if (deployed is not null) list.Add(new CoreModStatus(c.Capability, name, deployed.Version, CoreSource.InGame, c.NexusUrl, c.Optional, deployed.PackageId));
            else if (external.Contains(c.Capability))
                list.Add(new CoreModStatus(c.Capability, name, externalVersions.TryGetValue(c.Capability, out var v) ? v : null, CoreSource.Manual, c.NexusUrl, c.Optional, null));
            else if (providers.Count > 0)
                list.Add(new CoreModStatus(c.Capability, name, providers[0].Version, CoreSource.Library, c.NexusUrl, c.Optional, providers[0].PackageId));
            else list.Add(new CoreModStatus(c.Capability, name, null, CoreSource.Missing, c.NexusUrl, c.Optional, null));
        }
        return list;
    }

    public static string ShortName(string capability) => capability switch
    {
        Capabilities.Cet => "CET",
        Capabilities.Red4ext => "RED4ext",
        Capabilities.Redscript => "redscript",
        Capabilities.ArchiveXl => "ArchiveXL",
        Capabilities.TweakXl => "TweakXL",
        Capabilities.Codeware => "Codeware",
        Capabilities.InputLoader => "Input Loader",
        _ => Capabilities.DisplayName(capability),
    };

    private static (bool, string) LaunchState(StatusReport status, PreviewResult preview)
    {
        if (status.Unfinished is not null) return (false, "finish recovery first");
        if (preview.EnvironmentIssues.Any(i => i.Kind == IssueKind.GameRunning)) return (false, "the game is already running");
        if (status.Fingerprint is null) return (false, "game executable not found");
        if (status.LastGeneration?.ProfileId != status.Selected.Id) return (false, "apply this profile first");
        if (!preview.Plan.IsNoop) return (false, "apply pending changes first");
        if (status.BuildChanged) return (false, "game updated · review before modded launch");
        return (true, status.Selected.IsSystemModsOff ? "vanilla game, no managed mods" : $"{status.Selected.Name} is in the game");
    }

    public static string Summary(Plan plan, DeploymentSnapshot? snapshot = null)
    {
        if (plan.IsNoop) return "Game matches this profile";
        var add = plan.Steps.Count(s => s.Kind == StepKind.Add);
        var rep = plan.Steps.Count(s => s.Kind == StepKind.Replace);
        var rem = plan.Steps.Count(s => s.Kind == StepKind.Remove);
        var meta = plan.Steps.Count(s => s.Kind is StepKind.Forget or StepKind.Retag);
        var parts = new List<string>();
        if (add > 0) parts.Add($"{add} add");
        if (rep > 0) parts.Add($"{rep} replace");
        if (rem > 0) parts.Add($"{rem} remove");
        if (meta > 0 && parts.Count == 0) parts.Add($"{meta} bookkeeping");
        // files of mods held back (their framework is off) are removed too; say so, or the removes look like too much
        var heldBack = snapshot is null ? 0 : snapshot.Issues.Count(i => i.Kind == IssueKind.MissingRequirement && i.Severity == Severity.Blocking
            && plan.Steps.Any(s => s.Kind == StepKind.Remove && s.Owner == i.PackageId));
        if (heldBack > 0) parts.Add($"{heldBack} mod{(heldBack == 1 ? "" : "s")} held back");
        return $"{plan.Steps.Count} file change{(plan.Steps.Count == 1 ? "" : "s")} ready: {string.Join(" · ", parts)}";
    }

    /// <summary>
    /// The plan by mod: how many files each mod adds, replaces or loses, and why (switched off, held back because
    /// A framework it needs is off, update, new). Makes a long remove list readable.
    /// </summary>
    public static IReadOnlyList<PlanGroup> GroupPlan(PreviewResult r, Func<string, string?> nameOf)
    {
        var held = r.Snapshot.Issues.Where(i => i.Kind == IssueKind.MissingRequirement && i.PackageId is not null)
            .GroupBy(i => i.PackageId!).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var included = r.Snapshot.IncludedPackages.ToHashSet(StringComparer.Ordinal);
        var list = new List<PlanGroup>();
        foreach (var g in r.Plan.Steps.Where(s => s.Kind is StepKind.Add or StepKind.Replace or StepKind.Remove).GroupBy(s => s.Owner ?? "afterlife"))
        {
            var id = g.Key;
            var add = g.Count(s => s.Kind == StepKind.Add);
            var rep = g.Count(s => s.Kind == StepKind.Replace);
            var rem = g.Count(s => s.Kind == StepKind.Remove);
            string why;
            if (id == "afterlife") why = "archive order (modlist.txt)";
            else if (held.TryGetValue(id, out var issue)) why = $"held back · {issue.Message}";
            else if (included.Contains(id)) why = add > 0 && rem == 0 && rep == 0 ? "switched on" : rep > 0 ? "new content" : "in profile";
            else why = nameOf(id) is null ? "no longer in the library" : "switched off";
            list.Add(new PlanGroup(id, nameOf(id) ?? id, add, rep, rem, why));
        }
        return list.OrderByDescending(x => x.Remove + x.Replace + x.Add).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}

/// <summary>One mod in the plan with its counts and the reason for the changes.</summary>
public sealed record PlanGroup(string PackageId, string Name, int Add, int Replace, int Remove, string Why)
{
    public string Counts => string.Join(" · ", new[] { Add > 0 ? $"{Add} add" : null, Replace > 0 ? $"{Replace} replace" : null, Remove > 0 ? $"{Remove} remove" : null }.Where(x => x is not null));
}
