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
    /// <summary>On in the profile, but no file in the game is its own and there is nothing to apply: other mods provide all its files, or it has none.</summary>
    NoOwnFiles,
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
/// One conflicting file of a mod. <paramref name="WinnerId"/> is the package that wins it: the one whose file goes
/// into the game, or the one the user chose while another conflict still holds that mod back
/// (<paramref name="WinnerHeldBack"/>); until then the game has the file of <paramref name="NowFrom"/>, or no file
/// when that is null. Null when the providers are held back and no choice counts (then
/// <paramref name="WinnerName"/> is null too). <paramref name="Undecided"/>: the providers bring different content
/// and no winner is chosen, so this file keeps a mod in conflict.
/// </summary>
public sealed record ConflictInfo(string Path, string? WinnerName, bool ThisModWins, IReadOnlyList<string> Providers, string? WinnerId = null,
    bool WinnerHeldBack = false, bool Undecided = false, string? NowFrom = null);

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
        CoreSource.Library => I18n.Text("LIBRARY"),
        CoreSource.Manual => I18n.Text("MANUAL"),
        _ => Optional ? I18n.Text("OPTIONAL") : I18n.Text("MISSING"),
    };
}

public sealed partial record ModOverview(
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

    /// <summary>The mod was taken out of the selected profile (<see cref="ProfileUpdates.IsRemoved"/>), not merely switched off.</summary>
    public bool RemovedFromProfile { get; init; }

    /// <summary>Required mods that are missing (files or Nexus page, not optional ones), for the warning in the row.</summary>
    public IReadOnlyList<string> Missing =>
        Requirements.Where(r => r.Tone == Tone.Block || r.Status is "not in library" or "in library · not enabled").Select(r => r.Name)
            .Concat(RequirementLinks.Where(r => !r.External && !r.Optional && r.Status == "not in library").Select(r => r.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Provides a framework capability: listed in the CORE chapter.</summary>
    public bool IsCore => Package.Provides.Any(c => c.StartsWith("framework:", StringComparison.Ordinal));
}

public sealed partial record InstallOverview(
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
    /// <summary>The selected deployed profile gained or lost packages, even if they own no files.</summary>
    public bool MembershipChanged { get; init; }
    public IReadOnlyList<DetectedMod> Detected => Preview.Scan.Detected;
    public IReadOnlyList<RemovedBatch> RemovedBatches { get; init; } = [];
    public IReadOnlyList<CoreModStatus> CoreMods { get; init; } = [];
    /// <summary>The selected profile uses its own load order; otherwise the game loads archives alphabetically.</summary>
    public bool OrderIsCustom { get; init; }
    /// <summary>Every profile as it was when this was built, to say which profile uses which version.</summary>
    public IReadOnlyList<ProfileState> ProfileStates { get; init; } = [];
    public bool IsDeployedProfile => Status.LastGeneration?.ProfileId == Status.Selected.Id;
}

/// <summary>
/// Read model for the main window: derives what each row, chip and detail tab should say from one preview.
/// Pure derivation over coordinator state; no writes besides the scan that Preview already does.
/// </summary>
public static partial class OverviewBuilder
{
    /// <summary>
    /// Mods that the given mods need (directly or through another needed mod) which are in the library but
    /// Switched off in the selected profile. Requirements from files and the Nexus page (not the ones marked optional).
    /// </summary>
    public static IReadOnlyList<InactiveRequirement> InactiveRequirements(InstallOverview o, IEnumerable<string> packageIds)
    {
        var byId = o.Mods.ToDictionary(m => m.Package.PackageId, StringComparer.Ordinal);
        var rows = ModRows.Of(o);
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
            foreach (var (needed, what) in needs)
            {
                // the version this profile uses; a mod the user took out of the profile is not brought back on the side
                if (rows.RowOf(needed) is not { } id || rows.IsRemoved(id)) continue;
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
            var why = other is not null ? I18n.Format($"also needed by {other.Package.ModName}") : I18n.Text("another mod still needs it");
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
            if (c.ScanService.DamagedPackages.TryGetValue(p.PackageId, out var damaged))
                issues.Add(new Issue(IssueKind.MissingPackage, Severity.Warning, damaged, p.PackageId));
            stepsByOwner.TryGetValue(p.PackageId, out var mySteps);
            mySteps ??= [];
            var hasOverride = profile.Overrides.Any(o => o.PackageId == p.PackageId);
            var (nexusId, nexusConfirmed) = NexusInfo.IdOf(p);
            var page = lookup.PageOf(nexusId);

            // not inGame: the last apply lists a mod as included even when every file of it came from another mod
            var ownsNothing = mySteps.Count == 0 && !ledgerOwners.ContainsKey(p.PackageId);
            var noOwnFiles = ownsNothing && isIncluded ? NoOwnFilesText(p, byId, lookup) : null;

            var (state, label, tone, explanation) = Classify(p, wanted, inGame, isIncluded, issues, mySteps, profile.IsSystemModsOff, ownsNothing, noOwnFiles);
            mods.Add(new ModOverview(p, wanted, inGame, isIncluded, state, label, tone, hasOverride, explanation,
                Requirements(p, profile, lookup, included, external, ledgerOwners, page),
                Conflicts(p, byId, profile, lookup),
                InstallMap(p), issues)
            {
                NexusId = nexusId,
                NexusConfirmed = nexusConfirmed,
                Nexus = page,
                Update = profile.IsLocked(p.ModId) ? null : lookup.UpdateOf(p.PackageId),
                Collections = lookup.CollectionNames(p.PackageId),
                CollectionOptional = lookup.IsCollectionOptional(p.PackageId),
                OrderLocked = lookup.IsOrderLocked(p.PackageId),
                RemovedFromProfile = ProfileUpdates.IsRemoved(profile, p),
                RequirementLinks = NexusLinks(page, lookup, ledgerOwners, external),
            });
        }

        var frameworks = Frameworks(snapshot, byId, external, ledgerOwners, preview.Scan.ExternalVersions);
        var archiveNames = snapshot.Files.Select(f => GamePath.Parse(f.Path))
            .Where(g => string.Equals(g.ParentValue, "archive/pc/mod", StringComparison.OrdinalIgnoreCase) && g.Extension == ".archive")
            .Select(g => g.FileName).ToList();

        var membershipChanged = status.Unfinished is null && status.LastGeneration?.ProfileId == profile.Id
            && !lastIncluded.SetEquals(included);
        var (canLaunch, hint) = LaunchState(status, preview, membershipChanged);
        var overview = new InstallOverview(status, profiles, WithVersions(mods, profile, c.Profiles, byId), preview, frameworks, preview.Scan.Unmanaged, archiveNames, canLaunch, hint, Summary(preview.Plan, preview.Snapshot))
        {
            RemovedBatches = c.Removed.List(),
            MembershipChanged = membershipChanged,
            CoreMods = CoreMods(byId, external, ledgerOwners, preview.Scan.ExternalVersions, profile),
            OrderIsCustom = custom,
            ProfileStates = c.Profiles,
        };
        return FileReview.Enrich(overview, c.Library, DateTimeOffset.UtcNow);
    }

    private static (ModState, string, Tone, string) Classify(PackageManifest p, bool wanted, bool inGame, bool included,
        List<Issue> issues, List<PlanStep> steps, bool modsOff, bool ownsNothing, string? noOwnFiles)
    {
        // Priority: safety blockers → outside change awaiting decision → pending operation → normal state.
        if (issues.FirstOrDefault(i => i.Kind == IssueKind.MissingPackage && i.PackageId == p.PackageId) is { } damaged)
            return (ModState.HeldBack, I18n.Text("× LIBRARY DAMAGED"), Tone.Block, damaged.Message);
        if (wanted && issues.Any(i => i.Kind == IssueKind.MissingRequirement && i.Severity == Severity.Blocking))
            return (ModState.MissingRequirement, I18n.Text("× MISSING REQUIREMENT"), Tone.Block, I18n.Text("Wanted in this profile, but held back until its requirement is available."));
        var foreign = issues.Where(i => i.Kind == IssueKind.ForeignFileAtTarget && i.Path is not null).Select(i => i.Path!).Distinct().ToList();
        if (foreign.Count > 0)
            return (ModState.FileInTheWay, I18n.Text("× FILE IN THE WAY"), Tone.Block,
                I18n.Format($"{Plural.Of(foreign.Count, "file")} at this mod's paths {Plural.Word(foreign.Count, "is", "are")} already in the game and {Plural.Word(foreign.Count, "was", "were")} not written by AFTERLIFE ")
                + I18n.Format($"(for example left from a manual install): {string.Join(", ", foreign.Take(3))}{(foreign.Count > 3 ? I18n.Format($" +{foreign.Count - 3} more") : "")}. ")
                + I18n.Text("Nothing was overwritten. REPLACE moves them aside (restorable in Scan manual mods); DISCARD IMPORT keeps them and drops this mod."));
        if (issues.Any(i => i.Kind == IssueKind.ModifiedManagedFile))
            return (ModState.ChangedOutside, I18n.Text("! CHANGED OUTSIDE"), Tone.Warn, I18n.Text("Some of this mod's files were changed outside AFTERLIFE. They stay as they are; when the mod is updated or switched off, APPLY asks whether to keep or discard them, and a copy goes to the library."));
        if (wanted && issues.Any(i => i.Kind == IssueKind.FileConflict))
            return (ModState.Conflict, I18n.Text("! CONFLICT · DECIDE"), Tone.Warn, I18n.Text("Another mod provides the same file. Choose which one wins on the Conflicts tab."));
        if (wanted && !included && p.LayerOfModId is not null)
            return (ModState.UserLayerInactive, I18n.Text("– WAITING FOR MOD"), Tone.Neutral, I18n.Text("Your captured edits apply only while their mod is enabled."));
        if (wanted && !included)
            return (ModState.HeldBack, I18n.Text("! HELD BACK"), Tone.Warn, I18n.Text("Wanted in this profile, but not deployable right now."));
        if (wanted && noOwnFiles is not null)
            return (ModState.NoOwnFiles, I18n.Text("– NO FILES OF ITS OWN"), Tone.Neutral, noOwnFiles);
        if (wanted && included && !inGame && steps.Count > 0)
            return (ModState.PendingAdd, I18n.Text("+ PENDING · APPLY"), Tone.Info, I18n.Text("Will be added to the game when you apply."));
        if (wanted && included && steps.Count > 0)
            return (ModState.PendingUpdate, I18n.Text("↻ PENDING · APPLY"), Tone.Info, I18n.Text("Changes for this mod are ready; apply to update the game."));
        if (!wanted && inGame && !ownsNothing)
            return (ModState.PendingRemoval, I18n.Text("− PENDING REMOVAL"), Tone.Info, modsOff
                ? I18n.Text("Mods off removes every managed file when you apply.")
                : I18n.Text("Will be removed from the game when you apply."));
        if (wanted && included)
            return (ModState.Deployed, I18n.Text("✓ DEPLOYED"), Tone.Ok, I18n.Text("In the game and verified after the last apply."));
        return (ModState.Off, I18n.Text("– OFF"), Tone.Neutral, I18n.Text("In the library, not in this profile."));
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
                s = new(r.Capability, name, "in library · not enabled", Tone.Warn, PreferredProvider(providers, profile).PackageId, true);
            else
                s = new(r.Capability, name, "not in library", Tone.Block, null, true);
            var nexusId = FrameworkCatalog.Find(r.Capability)?.NexusModId;
            var onPage = nexusId is not null && page is not null && page.Requirements.Any(x => x.ModId == nexusId);
            var source = r.Origin switch { "nexus" => I18n.Text("Nexus page"), "content" => I18n.Text("scripts"), _ => I18n.Text("files") };
            if (onPage && source != I18n.Text("Nexus page")) source += I18n.Text(" · Nexus page");
            list.Add(s with { Source = source, NexusUrl = nexusId is null ? null : $"https://www.nexusmods.com/{NxmLink.Cyberpunk}/mods/{nexusId}" });
        }
        return list;
    }

    private static readonly string[] MapRoots =
    {
        "archive/pc/mod", "r6/scripts", "r6/tweaks", "r6/input", "r6/depot", "bin/x64/plugins/cyber_engine_tweaks/mods", "red4ext/plugins", "red4ext", "bin/x64",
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
                list.Add(new FrameworkStatus(name, externalVersions.TryGetValue(contract.Capability, out var v) && v is not null ? I18n.Format($"{v} · manual") : "manual", Tone.Neutral));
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
        Dictionary<string, int> ledgerOwners, IReadOnlyDictionary<string, string?> externalVersions, ProfileState profile)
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
            {
                var mine = PreferredProvider(providers, profile);
                list.Add(new CoreModStatus(c.Capability, name, mine.Version, CoreSource.Library, c.NexusUrl, c.Optional, mine.PackageId));
            }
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

    private static (bool, string) LaunchState(StatusReport status, PreviewResult preview, bool membershipChanged)
    {
        if (status.Unfinished is not null) return (false, I18n.Text("finish recovery first"));
        if (preview.EnvironmentIssues.Any(i => i.Kind == IssueKind.GameRunning)) return (false, I18n.Text("the game is already running"));
        if (status.Fingerprint is null) return (false, I18n.Text("game executable not found"));
        if (status.LastGeneration?.ProfileId != status.Selected.Id) return (false, I18n.Text("apply this profile first"));
        if (!preview.Plan.IsNoop || membershipChanged) return (false, I18n.Text("apply pending changes first"));
        if (status.BuildChanged) return (false, I18n.Text("game updated · review before modded launch"));
        return (true, status.Selected.IsSystemModsOff ? I18n.Text("vanilla game, no managed mods") : I18n.Format($"{status.Selected.Name} is in the game"));
    }

    public static string Summary(Plan plan, DeploymentSnapshot? snapshot = null)
    {
        if (plan.IsNoop) return I18n.Text("Game matches this profile");
        var add = plan.Steps.Count(s => s.Kind == StepKind.Add);
        var rep = plan.Steps.Count(s => s.Kind == StepKind.Replace);
        var rem = plan.Steps.Count(s => s.Kind == StepKind.Remove);
        var meta = plan.Steps.Count(s => s.Kind is StepKind.Forget or StepKind.Retag);
        var parts = new List<string>();
        if (add > 0) parts.Add(I18n.Format($"{add} add"));
        if (rep > 0) parts.Add(I18n.Format($"{rep} replace"));
        if (rem > 0) parts.Add(I18n.Format($"{rem} remove"));
        if (meta > 0 && parts.Count == 0) parts.Add(I18n.Format($"{meta} bookkeeping"));
        // files of mods held back (their framework is off) are removed too; say so, or the removes look like too much
        var heldBack = snapshot is null ? 0 : snapshot.Issues.Count(i => i.Kind == IssueKind.MissingRequirement && i.Severity == Severity.Blocking
            && plan.Steps.Any(s => s.Kind == StepKind.Remove && s.Owner == i.PackageId));
        if (heldBack > 0) parts.Add(I18n.Format($"{Afterlife.Core.Plural.Of(heldBack, "mod")} held back"));
        return I18n.Format($"{Afterlife.Core.Plural.Of(plan.Steps.Count, "file change")} ready: {string.Join(" · ", parts)}");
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
            if (id == "afterlife") why = I18n.Text("archive order (modlist.txt)");
            else if (held.TryGetValue(id, out var issue)) why = I18n.Format($"held back · {issue.Message}");
            else if (included.Contains(id)) why = add > 0 && rem == 0 && rep == 0 ? I18n.Text("switched on") : rep > 0 ? I18n.Text("new content") : I18n.Text("in profile");
            else why = nameOf(id) is null ? I18n.Text("no longer in the library") : I18n.Text("switched off");
            list.Add(new PlanGroup(id, nameOf(id) ?? id, add, rep, rem, why));
        }
        return list.OrderByDescending(x => x.Remove + x.Replace + x.Add).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}

/// <summary>One mod in the plan with its counts and the reason for the changes.</summary>
public sealed record PlanGroup(string PackageId, string Name, int Add, int Replace, int Remove, string Why)
{
    public string Counts => string.Join(" · ", new[] { Add > 0 ? I18n.Format($"{Add} add") : null, Replace > 0 ? I18n.Format($"{Replace} replace") : null, Remove > 0 ? I18n.Format($"{Remove} remove") : null }.Where(x => x is not null));
}
