namespace Afterlife.Core;

public sealed record DesiredFile(string Path, string Hash, long Size, string OwnerPackageId, string StoredPath, IReadOnlyList<string> Providers);

public sealed record ModlistTarget(IReadOnlyList<string> ArchiveNames, string Content, string Hash);

/// <summary>Frozen target of one deployment operation. Never edited after creation.</summary>
public sealed record DeploymentSnapshot(
    string Id,
    string ProfileId,
    long ProfileRevision,
    IReadOnlyList<DesiredFile> Files,
    IReadOnlyList<string> IncludedPackages,
    IReadOnlyList<string> ExcludedPackages,
    ModlistTarget? Modlist,
    bool ModlistAllowTakeover,
    IReadOnlyList<Issue> Issues)
{
    public bool HasOperationBlockers => Issues.Any(i => i.Severity == Severity.Blocking && i.PackageId is null);
}

public static class ModlistFormat
{
    public const string RelativePath = "archive/pc/mod/modlist.txt";
    /// <summary>One archive name per line, CRLF, UTF-8 without BOM (confirmed in game 2.5).</summary>
    public const string NewLine = "\r\n";

    public static string Render(IEnumerable<string> archiveNames) =>
        string.Concat(archiveNames.Select(n => n + NewLine));
}

public sealed record SnapshotInputs(
    ProfileState Profile,
    IReadOnlyDictionary<string, PackageManifest> Packages,
    IReadOnlySet<string> ExternalCapabilities,
    IReadOnlyDictionary<string, string> IncumbentOwners,
    IReadOnlyList<string> UnmanagedArchiveNames);

/// <summary>
/// Computes the desired game tree from a profile. Packages that cannot be deployed (missing requirement,
/// Unresolved file conflict) are excluded with a package-scoped blocking issue; the rest still deploys.
/// </summary>
public static class SnapshotBuilder
{
    public static DeploymentSnapshot Build(SnapshotInputs input, string snapshotId)
    {
        var profile = input.Profile;
        var issues = new List<Issue>();

        if (profile.IsSystemModsOff)
            return new DeploymentSnapshot(snapshotId, profile.Id, profile.Revision, [], [], [], null, false, []);

        var candidates = CollectCandidates(input, issues);
        var (excluded, pathGroups) = ExcludeBlocked(input, candidates);

        var included = candidates.Where(p => !excluded.ContainsKey(p.PackageId)).ToList();
        issues.AddRange(excluded.Values.Where(i => i.Severity != Severity.Info));

        AddOverrideWarnings(input, included, issues);
        var files = DesiredFiles(input, included, pathGroups);

        // Archive order (modlist.txt) only when the profile explicitly asks for it.
        var ao = profile.ArchiveOrder;
        var modlist = ao.Custom ? BuildModlist(input, ao, files, issues) : null;

        if (files.Any(f => f.Path.EndsWith(".archive", StringComparison.OrdinalIgnoreCase)))
            issues.Add(new Issue(IssueKind.ArchiveContentsNotAnalyzed, Severity.Info, I18n.Text("archive contents not analyzed")));

        return new DeploymentSnapshot(snapshotId, profile.Id, profile.Revision, files,
            included.Select(p => p.PackageId).ToList(), excluded.Keys.ToList(), modlist, ao.AllowModlistTakeover, issues);
    }

    /// <summary>Enabled packages found in the library; a missing one becomes a blocking issue.</summary>
    private static List<PackageManifest> CollectCandidates(SnapshotInputs input, List<Issue> issues)
    {
        var candidates = new List<PackageManifest>();
        foreach (var e in input.Profile.Entries.Where(e => e.Enabled))
        {
            if (input.Packages.TryGetValue(e.PackageId, out var pkg)) candidates.Add(pkg);
            else issues.Add(new Issue(IssueKind.MissingPackage, Severity.Blocking, I18n.Format($"package {e.PackageId} is missing from the library"), e.PackageId));
        }
        return candidates;
    }

    /// <summary>
    /// Excludes packages until the rest is consistent; each round runs the checks in order and starts again
    /// after the first check that excluded something. Keys keep the order of exclusion.
    /// The path groups returned are those of the last round: nothing changed in it, so every check ran and its
    /// active packages are exactly the included ones, in the same order; <see cref="DesiredFiles"/> reuses them.
    /// </summary>
    private static (Dictionary<string, Issue> Excluded, List<IGrouping<string, (PackageManifest Pkg, PackageFile File, string Key)>> PathGroups)
        ExcludeBlocked(SnapshotInputs input, List<PackageManifest> candidates)
    {
        var excluded = new Dictionary<string, Issue>();
        // Overwritten in every round that reaches the file check; the last round always reaches it.
        List<IGrouping<string, (PackageManifest Pkg, PackageFile File, string Key)>> pathGroups = [];
        bool changed = true;
        while (changed)
        {
            var active = candidates.Where(p => !excluded.ContainsKey(p.PackageId)).ToList();
            changed = ExcludeOrphanLayers(active, excluded)
                || ExcludeMissingRequirements(input, active, excluded)
                || ExcludeFileConflicts(input, active, excluded, out pathGroups);
        }
        return (excluded, pathGroups);
    }

    /// <summary>User layers (captured changes) only apply while their base mod is active.</summary>
    private static bool ExcludeOrphanLayers(List<PackageManifest> active, Dictionary<string, Issue> excluded)
    {
        var changed = false;
        foreach (var layer in active.Where(p => p.LayerOfModId is not null))
        {
            if (!active.Any(p => p.LayerOfModId is null && p.ModId == layer.LayerOfModId))
            {
                excluded[layer.PackageId] = new Issue(IssueKind.MissingRequirement, Severity.Info,
                    I18n.Text("user changes apply only while their mod is enabled"), layer.PackageId);
                changed = true;
            }
        }
        return changed;
    }

    private static bool ExcludeMissingRequirements(SnapshotInputs input, List<PackageManifest> active, Dictionary<string, Issue> excluded)
    {
        var changed = false;
        var provided = new HashSet<string>(input.ExternalCapabilities, StringComparer.Ordinal);
        foreach (var p in active) foreach (var c in p.Provides) provided.Add(c);

        foreach (var p in active)
        {
            foreach (var r in p.Requirements.Where(r => r.Mandatory))
            {
                if (provided.Contains(r.Capability)) continue;
                if (input.Profile.Overrides.Any(o => o.PackageId == p.PackageId && o.Capability == r.Capability)) continue;
                excluded[p.PackageId] = new Issue(IssueKind.MissingRequirement, Severity.Blocking,
                    I18n.Format($"missing requirement: {Capabilities.DisplayName(r.Capability)}"), p.PackageId, Capability: r.Capability);
                changed = true;
                break;
            }
        }
        return changed;
    }

    /// <summary>
    /// Direct path conflicts; stops after the first path that excluded a package. <paramref name="groups"/> gets the
    /// files of <paramref name="active"/> grouped by upper-cased target, in ordinal key order.
    /// </summary>
    private static bool ExcludeFileConflicts(SnapshotInputs input, List<PackageManifest> active, Dictionary<string, Issue> excluded,
        out List<IGrouping<string, (PackageManifest Pkg, PackageFile File, string Key)>> groups)
    {
        var changed = false;
        groups = active
            .SelectMany(p => p.Files.Select(f => (Pkg: p, File: f, Key: f.Target.ToUpperInvariant())))
            .GroupBy(x => x.Key, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();
        foreach (var g in groups)
        {
            if (!ContentDiffers(g)) continue;
            var pkgIds = g.Select(x => x.Pkg.PackageId).Distinct().ToList();
            if (input.Profile.PathWinners.TryGetValue(g.Key, out var ruleWinner) && pkgIds.Contains(ruleWinner)) continue;

            if (input.IncumbentOwners.TryGetValue(g.Key, out var incumbent) && pkgIds.Contains(incumbent))
            {
                var incumbentHash = g.First(x => x.Pkg.PackageId == incumbent).File.Hash;
                foreach (var x in g.Where(x => x.Pkg.PackageId != incumbent && x.File.Hash != incumbentHash))
                {
                    if (excluded.ContainsKey(x.Pkg.PackageId)) continue;
                    excluded[x.Pkg.PackageId] = new Issue(IssueKind.FileConflict, Severity.Blocking,
                        I18n.Format($"file conflict on {x.File.Target}; choose a winner on the Conflicts tab of MOD DETAILS"), x.Pkg.PackageId, x.File.Target);
                    changed = true;
                }
            }
            else
            {
                foreach (var x in g)
                {
                    if (excluded.ContainsKey(x.Pkg.PackageId)) continue;
                    excluded[x.Pkg.PackageId] = new Issue(IssueKind.FileConflict, Severity.Blocking,
                        I18n.Format($"file conflict on {x.File.Target}; choose a winner on the Conflicts tab of MOD DETAILS"), x.Pkg.PackageId, x.File.Target);
                    changed = true;
                }
            }
            if (changed) break;
        }
        return changed;
    }

    /// <summary>
    /// True when the providers of one path do not all have the same content. Nearly every path has one provider
    /// or the same content from all: no set per path for that.
    /// </summary>
    private static bool ContentDiffers(IEnumerable<(PackageManifest Pkg, PackageFile File, string Key)> providers)
    {
        string? firstHash = null;
        foreach (var x in providers)
        {
            if (firstHash is null) firstHash = x.File.Hash;
            else if (!string.Equals(x.File.Hash, firstHash, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    /// <summary>Warnings for included packages.</summary>
    private static void AddOverrideWarnings(SnapshotInputs input, List<PackageManifest> included, List<Issue> issues)
    {
        var finalProvided = new HashSet<string>(input.ExternalCapabilities, StringComparer.Ordinal);
        foreach (var p in included) foreach (var c in p.Provides) finalProvided.Add(c);
        foreach (var p in included)
        {
            foreach (var r in p.Requirements.Where(r => r.Mandatory && !finalProvided.Contains(r.Capability)))
                issues.Add(new Issue(IssueKind.EnabledWithOverride, Severity.Warning,
                    I18n.Format($"enabled with override: {Capabilities.DisplayName(r.Capability)} is missing"), p.PackageId, Capability: r.Capability));
            // frameworks install like any other mod; no "unverified" warning any more.
        }
    }

    /// <summary>
    /// Desired files: one winner per path (path rule, then the incumbent owner, then the package order).
    /// <paramref name="pathGroups"/> are the files of <paramref name="included"/> as the last exclusion round grouped them.
    /// </summary>
    private static List<DesiredFile> DesiredFiles(SnapshotInputs input, List<PackageManifest> included,
        List<IGrouping<string, (PackageManifest Pkg, PackageFile File, string Key)>> pathGroups)
    {
        var profile = input.Profile;
        var order = included.Select((p, i) => (p.PackageId, i)).ToDictionary(x => x.PackageId, x => x.i);
        var files = new List<DesiredFile>(pathGroups.Count);
        foreach (var g in pathGroups)
        {
            (PackageManifest Pkg, PackageFile File, string Key) winner;
            if (profile.PathWinners.TryGetValue(g.Key, out var w) && g.Any(x => x.Pkg.PackageId == w))
                winner = g.First(x => x.Pkg.PackageId == w);
            else if (input.IncumbentOwners.TryGetValue(g.Key, out var inc) && g.Any(x => x.Pkg.PackageId == inc))
                winner = g.First(x => x.Pkg.PackageId == inc);
            else
                winner = g.OrderBy(x => order[x.Pkg.PackageId]).First();
            var providers = g.Where(x => x.File.Hash == winner.File.Hash).Select(x => x.Pkg.PackageId).Distinct().ToList();
            files.Add(new DesiredFile(winner.File.Target, winner.File.Hash, winner.File.Size, winner.Pkg.PackageId, winner.File.StoredPath, providers));
        }
        return files;
    }

    /// <summary>Content of modlist.txt for a custom archive order; null with a blocking issue when unmanaged archives are not confirmed.</summary>
    private static ModlistTarget? BuildModlist(SnapshotInputs input, ArchiveOrderSettings ao, List<DesiredFile> files, List<Issue> issues)
    {
        var managedArchives = files
            .Select(f => GamePath.Parse(f.Path))
            .Where(p => p.ParentValue is not null && string.Equals(p.ParentValue, "archive/pc/mod", StringComparison.OrdinalIgnoreCase) && p.Extension == ".archive")
            .Select(p => p.FileName)
            .ToList();
        var unmanaged = input.UnmanagedArchiveNames
            .Where(n => !managedArchives.Contains(n, StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (unmanaged.Count > 0 && !ao.IncludeUnmanagedArchives)
        {
            issues.Add(new Issue(IssueKind.UnmanagedArchivesInCustomOrder, Severity.Blocking,
                I18n.Format($"{unmanaged.Count} .archive {Plural.Word(unmanaged.Count, "file")} installed outside AFTERLIFE would be reordered by your load order; confirm including them or remove them")));
            return null;
        }
        var all = managedArchives.Concat(unmanaged).ToList();
        var ordered = new List<string>();
        foreach (var name in ao.Order)
        {
            var match = all.FirstOrDefault(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
            if (match is not null && !ordered.Contains(match)) ordered.Add(match);
        }
        ordered.AddRange(all.Where(a => !ordered.Contains(a)).Order(StringComparer.Ordinal));
        var content = ModlistFormat.Render(ordered);
        return new ModlistTarget(ordered, content, ContentHash.Of(content));
    }
}
