using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>Packages in the library: import, names, duplicates, new versions, deletion, requirements and storage.</summary>
public sealed class LibraryService
{
    private readonly InstallContext _ctx;
    private AfterlifeStore Store => _ctx.Store;
    private LibraryPaths Library => _ctx.LibraryPaths;
    private PackageLibrary Packages => _ctx.Packages;
    private Quarantine Removed => _ctx.Removed;
    private IFileOps _fs => _ctx.Fs;
    private string GameRoot => _ctx.GameRoot;
    private ProfileState SelectedProfile => _ctx.SelectedProfile;

    internal LibraryService(InstallContext ctx) => _ctx = ctx;

    /// <summary>Shown name of a mod in AFTERLIFE; files in the game do not change. Empty = back to the original name.</summary>
    public PackageManifest RenamePackage(string packageId, string? name)
    {
        var p = Store.GetPackage(packageId) ?? throw new InvalidOperationException(I18n.Format($"unknown package {packageId}"));
        var key = "name.original:" + packageId;
        var original = Store.GetMeta(key) ?? p.ModName;
        var target = string.IsNullOrWhiteSpace(name) ? original : name.Trim();
        if (Store.GetMeta(key) is null && target != p.ModName) Store.SetMeta(key, p.ModName);
        var updated = p with { ModName = target };
        Store.UpdatePackage(updated);
        return updated;
    }

    public string OriginalName(string packageId) => Store.GetMeta("name.original:" + packageId) ?? Store.GetPackage(packageId)?.ModName ?? "";

    /// <summary>
    /// An archive whose files are exactly those of a package already in the library (same digest:
    /// Paths, hashes and sizes) does not become a second copy; the existing package is returned instead.
    /// </summary>
    public ImportResult Import(ImportRequest request)
    {
        var r = Packages.Import(request);
        ActivityLog.Write("import", r.Package is null
            ? $"{Path.GetFileName(request.ArchivePath)} rejected: {string.Join("; ", r.Analysis.Problems)}"
            : $"{Path.GetFileName(request.ArchivePath)} → {r.Package.ModName} {r.Package.Version} [{r.Package.PackageId}], {Plural.Of(r.Package.Files.Count, "file")}");
        if (r.Package is not { } p) return r;
        var same = Store.GetPackages()
            .Where(x => x.PackageId != p.PackageId && x.LayerOfModId is null && x.ManifestDigest == p.ManifestDigest)
            .Where(x => FileRef.From(p) is not { } incoming || FileRef.From(x) == incoming)
            .Where(x => x.ModId == p.ModId || (!x.ModId.StartsWith("fixer-", StringComparison.OrdinalIgnoreCase)
                && !p.ModId.StartsWith("fixer-", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => x.ImportedAt ?? DateTimeOffset.MinValue).FirstOrDefault();
        if (same is null) return r;
        var repaired = LibraryDoctor.RestoreFiles(Library, same, p, Path.Combine(Library.PackageRoot(p.PackageId), "files"));
        _ctx.Scanner.DamagedPackages.Remove(same.PackageId);
        try { Packages.Delete(p.PackageId); }
        catch (IOException)
        {
            // the fresh copy cannot go right now (something holds its folder): it stays as a mod of its own, which
            // is what the library then holds; the duplicates check can merge the two later
            ActivityLog.Write("import", $"{p.ModName} [{p.PackageId}] has the same files as [{same.PackageId}], but its folder is in use; kept as a second copy");
            return r;
        }
        return r with { Package = same, AlreadyInLibrary = true, RepairedFiles = repaired };
    }

    /// <summary>Groups of packages with exactly the same files (duplicates made before 0.5.3).</summary>
    public IReadOnlyList<IReadOnlyList<PackageManifest>> DuplicateGroups()
    {
        var protectedIds = ProtectedFromMerge();
        return Store.GetPackages().Where(p => p.LayerOfModId is null && p.Files.Count > 0)
            .GroupBy(p => (p.ManifestDigest, File: FileRef.From(p), Owner: p.ModId.StartsWith("fixer-", StringComparison.Ordinal) ? p.ModId : null))
            .Where(g => g.Count() > 1 && !g.Any(p => protectedIds.Contains(p.PackageId)))
            .Select(g => (IReadOnlyList<PackageManifest>)g.OrderBy(p => p.ImportedAt ?? DateTimeOffset.MinValue).ToList())
            .ToList();
    }

    private HashSet<string> ProtectedFromMerge()
    {
        var locked = Store.GetProfiles().SelectMany(p => p.LockedModIds).ToHashSet();
        var ids = RestorePoints.ProtectedIds(Store).ToHashSet();
        ids.UnionWith(Store.GetPackages().Where(p => locked.Contains(p.ModId)).Select(p => p.PackageId));
        return ids;
    }

    /// <summary>
    /// The kept package takes the place of its duplicates: in every profile (on when any copy was on,
    /// At the position of the first copy) and in every collection. The duplicates are then free to delete.
    /// </summary>
    public void AdoptDuplicates(string keepId, IReadOnlyCollection<string> others)
    {
        var all = others.Append(keepId).ToHashSet(StringComparer.Ordinal);
        if (all.Overlaps(ProtectedFromMerge()))
            throw new InvalidOperationException(I18n.Text("These copies are protected by a version lock, a restore point or Crash Hunter."));
        var keepMod = Store.GetPackage(keepId) is { LayerOfModId: null } keep ? keep.ModId : null;
        Store.InTransaction(() =>
        {
            foreach (var p in Store.GetProfiles().Where(p => !p.IsSystemModsOff))
            {
                var entries = p.Entries.ToList();
                var first = entries.FindIndex(e => all.Contains(e.PackageId));
                if (first < 0) continue;
                var on = entries.Any(e => all.Contains(e.PackageId) && e.Enabled);
                entries.RemoveAll(e => all.Contains(e.PackageId));
                entries.Insert(Math.Min(first, entries.Count), new ProfileEntry(keepId, on));
                var q = p with
                {
                    Entries = entries,
                    PathWinners = p.PathWinners.ToDictionary(x => x.Key, x => all.Contains(x.Value) ? keepId : x.Value),
                    Overrides = p.Overrides.Select(o => all.Contains(o.PackageId) ? o with { PackageId = keepId } : o).Distinct().ToList(),
                    Revision = p.Revision + 1,
                };
                // the kept copy is listed now, so its mod is not removed from this profile any more
                Store.SaveProfile(keepMod is null ? q : q.WithoutRemoval(keepMod));
            }
            foreach (var r in CollectionStore.List(Store))
            {
                if (!r.PackageOf.Values.Any(others.Contains)) continue;
                var map = r.PackageOf.ToDictionary(kv => kv.Key, kv => others.Contains(kv.Value) ? keepId : kv.Value);
                CollectionStore.Save(Store, r with { PackageOf = map });
            }
        });
    }

    /// <summary>
    /// The new version takes the place of the old one everywhere: in every profile (same position, same on/off),
    /// As the winner of its file conflicts, in its requirement overrides and in every collection. The old version is
    /// Then in no profile and can be deleted from the library once the game no longer has its files.
    /// With <paramref name="profileId"/> only that profile changes: the other profiles keep the old version, which
    /// must stay in the library while <see cref="ProfilesUsing"/> names any; collections follow once none is left.
    /// The change of one profile is <see cref="ProfileUpdates.Replace"/>, shared with <see cref="ProfileService.UseVersion"/>.
    /// </summary>
    public void ReplaceVersion(string oldId, string newId, string? profileId = null) =>
        Replace(oldId, newId, profileId is null ? null : [profileId]);

    /// <summary>
    /// <see cref="ReplaceVersion"/> for the profiles the user chose: only they change, the others keep the old version.
    /// </summary>
    public void ReplaceVersionIn(string oldId, string newId, IReadOnlyCollection<string> profileIds) => Replace(oldId, newId, profileIds);

    private void Replace(string oldId, string newId, IReadOnlyCollection<string>? profileIds)
    {
        if (Store.GetPackage(newId) is null) throw new InvalidOperationException(I18n.Format($"unknown package {newId}"));
        var modId = Store.GetPackage(oldId)?.ModId;
        var only = profileIds?.Select(id => Store.GetProfile(id) ?? throw new InvalidOperationException(I18n.Format($"unknown profile {id}"))).ToList();
        ActivityLog.Write("update", $"{Store.GetPackage(oldId)?.ModName ?? oldId} [{oldId}] → [{newId}] "
            + (only is null ? "in every profile and collection" : $"only in the {Plural.Word(only.Count, "profile")} {string.Join(", ", only.Select(p => p.Name))}"));
        Store.InTransaction(() =>
        {
            foreach (var p in Store.GetProfiles().Where(p => !p.IsSystemModsOff && (modId is null || !p.IsLocked(modId)) && (only is null || only.Any(x => x.Id == p.Id))))
                if (ProfileUpdates.Replace(p, oldId, newId) is { } q) Store.SaveProfile(q);
            // a collection is shared by the profiles: it takes the new version when the last profile has let the old one go
            var still = ProfilesUsing(oldId);
            if (still.Count == 0) ReplaceInCollections(oldId, newId);
            else ActivityLog.Write("update", $"[{oldId}] stays in the library, still in: {string.Join(", ", still)}");
        });
    }

    /// <summary>
    /// Names of the profiles (Mods off aside) that use the package as their version of the mod
    /// (<see cref="ProfileUpdates.Uses"/>): while there is any, the package must stay in the library.
    /// </summary>
    public IReadOnlyList<string> ProfilesUsing(string packageId)
    {
        var packages = Store.GetPackages().ToDictionary(x => x.PackageId);
        return Store.GetProfiles().Where(p => !p.IsSystemModsOff && ProfileUpdates.Uses(p, packageId, packages)).Select(p => p.Name).ToList();
    }

    /// <summary>The new version of a mod takes the place of the old one in every collection.</summary>
    public void ReplaceInCollections(string oldId, string newId)
    {
        foreach (var r in CollectionStore.List(Store))
        {
            if (!r.PackageOf.Values.Contains(oldId)) continue;
            var map = r.PackageOf.ToDictionary(kv => kv.Key, kv => kv.Value == oldId ? newId : kv.Value);
            CollectionStore.Save(Store, r with { PackageOf = map });
        }
    }

    /// <summary>
    /// Removes a package that no profile wants: drops its disabled entries, then deletes it from the library.
    /// A delete that is refused (still in the game, its folder in use) puts the entries back where they were.
    /// </summary>
    public void RemoveFromLibrary(string packageId)
    {
        if (RestorePoints.Protects(Store, packageId)) throw new InvalidOperationException(RestorePoints.KeptReason);
        var wanted = Store.GetProfiles().Where(p => p.IsEnabled(packageId)).Select(p => p.Name).ToList();
        if (wanted.Count > 0) throw new InvalidOperationException(I18n.Format($"switch it off first in: {string.Join(", ", wanted)}"));
        string[] ids = [packageId];
        var before = ProfilesHolding(ids);
        foreach (var p in before) Store.SaveProfile(p.WithoutEntry(packageId));
        try { Packages.Delete(packageId); }
        catch
        {
            PutEntriesBack(before, ids, ids);
            throw;
        }
    }

    /// <summary>The profiles that list any of the packages, as they are now (taken before their entries are dropped).</summary>
    private List<ProfileState> ProfilesHolding(IReadOnlyCollection<string> ids) =>
        Store.GetProfiles().Where(p => !p.IsSystemModsOff && p.Entries.Any(e => ids.Contains(e.PackageId))).ToList();

    /// <summary>
    /// A delete was refused after the profiles had lost the packages: the refused ones get their entries back, at
    /// the same place and on or off as before. <paramref name="dropped"/> is everything that was taken out of the
    /// profiles in <paramref name="before"/>; what is not in <paramref name="refused"/> stays out. A failure here
    /// is logged and never hides the refusal itself.
    /// </summary>
    private void PutEntriesBack(IReadOnlyList<ProfileState> before, IReadOnlyCollection<string> dropped, IReadOnlyCollection<string> refused)
    {
        if (refused.Count == 0) return;
        try
        {
            Store.InTransaction(() =>
            {
                foreach (var was in before.Where(p => p.Entries.Any(e => refused.Contains(e.PackageId))))
                {
                    if (Store.GetProfile(was.Id) is not { } now) continue;
                    var entries = was.Entries.Where(e => refused.Contains(e.PackageId) || !dropped.Contains(e.PackageId)).ToList();
                    Store.SaveProfile(now with { Entries = entries, Revision = now.Revision + 1 });
                }
            });
        }
        catch (Exception ex)
        {
            ActivityLog.Write("delete", $"the profile entries of {Plural.Of(refused.Count, "mod")} that could not be deleted could not be put back ({ex.GetType().Name})");
        }
    }

    /// <summary>Stores changed managed files as a user layer of their mod and makes the layer win those paths.</summary>
    /// <summary>
    /// Keeps the user's edits of managed files as a layer package. The layer is enabled in the selected profile
    /// (or, when Mods off is selected, in the profile that is deployed) and takes over the ledger entries,
    /// Because the files on disk are now exactly the layer's content.
    /// </summary>
    public PackageManifest CaptureChanges(IReadOnlyCollection<string> paths)
    {
        var target = SelectedProfile;
        if (target.IsSystemModsOff)
        {
            var deployedId = Store.GetLastGeneration()?.ProfileId;
            target = (deployedId is null ? null : Store.GetProfile(deployedId)) ?? target;
            if (target.IsSystemModsOff) throw new InvalidOperationException(I18n.Text("select the profile these edits belong to, then capture them"));
        }
        var ledger = Store.GetLedger();
        var byOwner = paths.Select(p => GamePath.Parse(p))
            .GroupBy(p => ledger.TryGetValue(p.Key, out var le) ? le.Owner : throw new InvalidOperationException(I18n.Format($"{p} is not managed")));
        PackageManifest? last = null;
        foreach (var g in byOwner)
        {
            var layer = Packages.CaptureLayer(GameRoot, g.Key, g.Select(p => p.Value), _fs);
            var q = (Store.GetProfile(target.Id) ?? target).WithEntry(layer.PackageId, true);
            foreach (var f in layer.Files) q = q.WithWinner(f.Target.ToUpperInvariant(), layer.PackageId);
            SaveLayerAndRetag(q, layer);
            last = layer;
        }
        return last ?? throw new InvalidOperationException(I18n.Text("nothing to capture"));
    }

    private void SaveLayerAndRetag(ProfileState profile, PackageManifest layer)
    {
        Store.InTransaction(() =>
        {
            Store.SaveProfile(profile);
            foreach (var f in layer.Files)
            {
                var gp = GamePath.Parse(f.Target);
                var os = gp.ToOsPath(GameRoot);
                var meta = _fs.GetMeta(os);
                if (meta is null || _fs.Hash(os) != f.Hash) continue; // changed again since capture: leave it to the planner
                Store.UpsertLedger(new LedgerEntry(gp.Value, ArtifactKind.Payload, layer.PackageId, f.Hash, meta.Size, meta.MTimeTicks));
            }
        });
    }

    /// <summary>
    /// Switches packages off in every profile and deletes those that are no longer needed. Packages whose files are
    /// Still in the game are kept and reported (the window uses <see cref="DeleteEverywhere"/> instead).
    /// </summary>
    public (IReadOnlyList<string> Deleted, IReadOnlyList<(string Name, string Reason)> Kept) DeleteFromLibrary(IReadOnlyCollection<string> packageIds)
    {
        var ids = packageIds.ToHashSet();
        var kept = KeepSavedPackages(ids);
        var before = ProfilesHolding(ids);
        foreach (var p in before)
        {
            var q = p;
            foreach (var id in ids) q = q.WithoutEntry(id);
            Store.SaveProfile(q);
        }
        var deleted = new List<string>();
        var inUse = new List<string>();
        foreach (var id in ids)
        {
            var name = Store.GetPackage(id)?.ModName ?? id;
            try { Packages.Delete(id); deleted.Add(name); }
            catch (InvalidOperationException ex)
            {
                // still in the game: it stays switched off everywhere, so the next apply lets it go
                kept.Add((name, ex.Message));
            }
            catch (IOException ex) { kept.Add((name, ex.Message)); inUse.Add(id); } // its folder is in use: the package stays in the library
        }
        PutEntriesBack(before, ids, inUse); // a mod that only waits for a program to let go keeps its place in every profile
        return (deleted, kept);
    }

    // Filter before touching profiles or the game, including manual deletion of old versions.
    private List<(string, string)> KeepSavedPackages(HashSet<string> ids)
    {
        var saved = RestorePoints.ProtectedIds(Store);
        var kept = ids.Where(saved.Contains)
            .Select(id => (Store.GetPackage(id)?.ModName ?? id, RestorePoints.KeptReason)).ToList();
        ids.ExceptWith(saved);
        foreach (var profile in Store.GetProfiles().Where(p => p.LockedModIds.Count != 0))
            foreach (var entry in profile.Entries.Where(e => ids.Contains(e.PackageId)))
            {
                if (Store.GetPackage(entry.PackageId) is not { } p || !profile.IsLocked(p.ModId)) continue;
                ids.Remove(entry.PackageId);
                kept.Add((p.ModName, I18n.Format($"locked in {profile.Name}. Unlock it in VERSION LOCKS before deleting it.")));
            }
        return kept;
    }

    /// <summary>
    /// One confirmed action. Switches the packages off in every profile, takes their files out of the game
    /// (re-deploying exactly what is in the game now minus these packages, so other pending edits stay pending)
    /// And deletes them from the library.
    /// </summary>
    public DeleteOutcome DeleteEverywhere(IReadOnlyCollection<string> packageIds, IProgress<DeployProgress>? progress = null,
        IReadOnlyList<Dependent>? switchOff = null)
    {
        using var _ = InstallLock.Acquire(Library, GameRoot);
        _ctx.EnsureQuiet();
        var ids = packageIds.ToHashSet();
        var kept = KeepSavedPackages(ids);
        var names = ids.ToDictionary(id => id, id => Store.GetPackage(id)?.ModName ?? id);
        ActivityLog.Write("delete", $"delete everywhere: {string.Join(", ", names.Values)}");
        // A folder another program holds would refuse the delete at the very end, after the game and the profiles
        // had already let the mod go. Such a mod is left out before anything changes; the others still go.
        foreach (var id in ids.Where(x => !Packages.FolderIsFree(x)).ToList())
        {
            ids.Remove(id);
            kept.Add((names[id], PackageLibrary.FolderInUse));
        }
        if (ids.Count == 0) return new DeleteOutcome([], kept, null);
        var providers = switchOff is { Count: > 0 }
            ? ids.Select(Store.GetPackage).OfType<PackageManifest>().Where(p => p.Provides.Count > 0).ToList() : [];
        var originalProfiles = providers.Count == 0 ? [] : Store.GetProfiles().Where(p => !p.IsSystemModsOff).ToList();
        // Profiles lose the packages only once it is known that the game can let them go: a blocked plan must
        // leave every profile as it was, or the mods would stay in the game and the library but in no profile.
        List<ProfileState> before = [];
        void DropFromProfiles() => Store.InTransaction(() =>
        {
            before = ProfilesHolding(ids);
            foreach (var p in before)
            {
                var q = p;
                foreach (var id in ids) q = q.WithoutEntry(id);
                Store.SaveProfile(q);
            }
        });

        ExecutionResult? exec = null;
        var last = Store.GetLastGeneration();
        var deployedSnap = last is null ? null : Json.Deserialize<DeploymentSnapshot>(last.SnapshotJson);
        var inGame = Store.GetLedger().Values.Any(l => ids.Contains(l.Owner)) || (deployedSnap?.IncludedPackages.Any(ids.Contains) ?? false);
        if (inGame && last is not null && deployedSnap is not null)
        {
            var deployedProfile = Store.GetProfile(last.ProfileId);
            // The profile can already point at tomorrow's versions. Remove only from the last verified selection.
            var keep = deployedSnap.IncludedPackages.Where(id => !ids.Contains(id)).ToList();
            if (keep.Count > 0 && (deployedProfile is null || deployedProfile.IsSystemModsOff))
                return new DeleteOutcome([], kept.Concat(ids.Select(id => (names[id], I18n.Text("apply a profile before deleting from this deployment")))).ToList(), null);
            var target = deployedProfile is null || deployedProfile.IsSystemModsOff
                ? ProfileState.CreateModsOff()
                : deployedProfile with
                {
                    Entries = keep.Select(id => new ProfileEntry(id, true)).ToList(),
                    Overrides = deployedSnap.Issues.Where(i => i.Kind == IssueKind.EnabledWithOverride && i.PackageId != null && i.Capability != null)
                        .Select(i => new RequirementOverride(i.PackageId!, i.Capability!)).ToList(),
                    PathWinners = deployedSnap.Files.Where(f => !ids.Contains(f.OwnerPackageId))
                        .ToDictionary(f => GamePath.Parse(f.Path).Key, f => f.OwnerPackageId),
                    ArchiveOrder = deployedSnap.Modlist is { } order
                        ? new ArchiveOrderSettings(true, order.ArchiveNames, true, deployedSnap.ModlistAllowTakeover)
                        : ArchiveOrderSettings.Default,
                };
            _ctx.Hashes.Clear(); // a plan that is carried out is built from the disk, not from memory
            var scan = _ctx.Scanner.Scan();
            var preview = _ctx.Deployer.MakePreview(_ctx.Deployer.BuildSnapshot(target, scan), scan, null);
            // Only a missing provider in this removal can justify dropping an otherwise retained package.
            if (preview.Snapshot.ExcludedPackages.Count != 0)
            {
                var lost = ids.Where(deployedSnap.IncludedPackages.Contains).Select(Store.GetPackage).OfType<PackageManifest>()
                    .SelectMany(p => p.Provides).ToHashSet();
                var excluded = preview.Snapshot.ExcludedPackages.ToHashSet();
                var missing = preview.Snapshot.Issues.Where(i => i.Kind == IssueKind.MissingRequirement && i.PackageId != null).ToList();
                while (missing.FirstOrDefault(i => excluded.Contains(i.PackageId!) && i.Capability != null && lost.Contains(i.Capability)) is { } item)
                {
                    excluded.Remove(item.PackageId!);
                    if (Store.GetPackage(item.PackageId!) is { } pkg) lost.UnionWith(pkg.Provides);
                }
                if (excluded.Count > 0)
                    return new DeleteOutcome([], kept.Concat(ids.Select(id => (names[id], I18n.Text("review and apply the pending profile first to avoid removing unrelated mods")))).ToList(), null);
            }
            // A mod being deleted changed its own files (settings, saves): keep the changed copies in Removed and go on.
            var changed = preview.Plan.Blockers.Where(b => b.Kind == IssueKind.ModifiedManagedFile && b.Path is not null && b.PackageId is not null && ids.Contains(b.PackageId)).ToList();
            if (!preview.CanApply && changed.Count > 0
                && preview.Plan.Blockers.Count == changed.Count && !preview.EnvironmentIssues.Any(i => i.Severity == Severity.Blocking))
            {
                foreach (var g in changed.GroupBy(b => b.PackageId!))
                {
                    try { Removed.Remove(GameRoot, g.Select(b => GamePath.Parse(b.Path!)).ToList(), $"Changed files of {names[g.Key]}"); }
                    catch (IOException) { }
                }
                scan = _ctx.Scanner.Scan();
                preview = _ctx.Deployer.MakePreview(_ctx.Deployer.BuildSnapshot(target, scan), scan, null);
            }
            if (!preview.CanApply)
                return new DeleteOutcome([], kept.Concat(ids.Select(id => (names[id], I18n.Text("could not be taken out of the game: ") +
                    string.Join("; ", preview.Plan.Blockers.Concat(preview.EnvironmentIssues.Where(i => i.Severity == Severity.Blocking)).Select(i => i.Message))))).ToList(), null);
            // Even a mod whose every file lost a conflict must leave the recorded deployment.
            exec = _ctx.Deployer.Run(preview.Snapshot, preview.Plan, progress);
            if (exec.Status != OperationStatus.Verified)
                return new DeleteOutcome([], kept.Concat(ids.Select(id => (names[id], I18n.Text("taking it out of the game did not finish; run recovery")))).ToList(), exec);
        }
        DropFromProfiles();

        var deleted = new List<string>();
        var inUse = new List<string>();
        foreach (var id in ids)
        {
            try { Packages.Delete(id); deleted.Add(names[id]); }
            catch (InvalidOperationException ex) { kept.Add((names[id], ex.Message)); }
            catch (IOException ex) { kept.Add((names[id], ex.Message)); inUse.Add(id); } // its folder is in use, the package stays in the library
        }
        // a program took hold of a folder after the check above: the mod is out of the game by now, but keeps its
        // place in every profile, so the next apply or the next delete finds it where it was
        PutEntriesBack(before, ids, inUse);
        var gone = ids.Where(id => Store.GetPackage(id) is null).ToList();
        var leftovers = _ctx.Scanner.MoveRuntimeLeftovers(gone, names);
        var off = new HashSet<string>();
        if (switchOff is { Count: > 0 } && providers.Any(p => gone.Contains(p.PackageId)))
        {
            var remaining = Store.GetPackages().ToDictionary(p => p.PackageId);
            Store.InTransaction(() =>
            {
                foreach (var old in originalProfiles)
                {
                    if (Store.GetProfile(old.Id) is not { } current) continue;
                    var lost = providers.Where(p => gone.Contains(p.PackageId) && old.IsEnabled(p.PackageId)).SelectMany(p => p.Provides).ToHashSet();
                    if (lost.Count == 0) continue;
                    lost.ExceptWith(remaining.Values.Where(p => current.IsEnabled(p.PackageId)).SelectMany(p => p.Provides));
                    var updated = current;
                    foreach (var d in switchOff.Where(d => current.IsEnabled(d.PackageId) && d.Needs.Any(lost.Contains)))
                    {
                        if (!remaining.TryGetValue(d.PackageId, out var package)) continue;
                        updated = ProfileService.Switch(updated, package, false, remaining);
                        off.Add(d.PackageId);
                    }
                    if (updated != current) Store.SaveProfile(updated);
                }
            });
        }
        return new DeleteOutcome(deleted, kept, exec) { Leftovers = leftovers.Sum(l => l.Moved), SwitchedOff = off.Count };
    }

    /// <summary>Managed mods that need one of these capabilities and are wanted somewhere or in the game.</summary>
    public IReadOnlyList<Dependent> DependentsOf(IReadOnlyCollection<string> capabilities, IReadOnlyCollection<string>? exceptPackages = null)
    {
        var caps = capabilities.ToHashSet(StringComparer.Ordinal);
        var except = exceptPackages?.ToHashSet() ?? [];
        var profiles = Store.GetProfiles().Where(p => !p.IsSystemModsOff).ToList();
        var owners = Store.GetLedger().Values.Select(l => l.Owner).ToHashSet();
        var list = new List<Dependent>();
        foreach (var p in Store.GetPackages())
        {
            if (except.Contains(p.PackageId)) continue;
            var needs = p.Requirements.Where(r => r.Mandatory && caps.Contains(r.Capability)).Select(r => r.Capability).Distinct().ToList();
            if (needs.Count == 0) continue;
            var inProfiles = profiles.Where(q => q.IsEnabled(p.PackageId)).Select(q => q.Name).ToList();
            var inGame = owners.Contains(p.PackageId);
            if (inProfiles.Count == 0 && !inGame) continue;
            list.Add(new Dependent(p.PackageId, p.ModName, needs, inProfiles, inGame));
        }
        return list.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Switches packages off in every profile (entries stay, so their place in the order is kept).</summary>
    public void DeactivateEverywhere(IReadOnlyCollection<string> packageIds)
    {
        var ids = packageIds.ToHashSet();
        var packages = Store.GetPackages().ToDictionary(p => p.PackageId);
        Store.InTransaction(() =>
        {
            foreach (var p in Store.GetProfiles().Where(p => !p.IsSystemModsOff && p.Entries.Any(e => ids.Contains(e.PackageId) && e.Enabled)))
            {
                var q = p;
                foreach (var id in ids.Where(p.IsEnabled))
                    q = packages.TryGetValue(id, out var package)
                        ? ProfileService.Switch(q, package, false, packages) : q.WithEntry(id, false);
                Store.SaveProfile(q);
            }
        });
    }

    /// <summary>
    /// Recomputes what every library package provides and needs with the current rules: paths, script content
    /// (Codeware, Mod Settings, RedFileSystem, Native Settings UI) and the mod's Nexus page when it is known.
    /// Old packages get new rules too. Returns the number of packages whose requirements changed.
    /// The files of a package never change, so its paths and scripts are read once per
    /// <see cref="FrameworkCatalog.RulesVersion"/>; after that only the Nexus page can add or drop a requirement.
    /// </summary>
    public int RefreshRequirements()
    {
        var changed = 0;
        var pages = NexusInfo.LoadAll(Store);
        Store.InTransaction(() =>
        {
            foreach (var p in Store.GetPackages())
            {
                var read = p.RequirementRules == FrameworkCatalog.RulesVersion;
                List<string> provides;
                List<RequirementSpec> reqs;
                if (read)
                {
                    provides = p.Provides.ToList();
                    reqs = p.Requirements.Where(r => r.Origin != "nexus").ToList();
                }
                else
                {
                    var targets = p.Files.Select(f => GamePath.Parse(f.Target)).ToList();
                    provides = FrameworkCatalog.DetectProvided(targets).Union(p.Provides.Where(c => !c.StartsWith("framework:", StringComparison.Ordinal))).ToList();
                    reqs = FrameworkCatalog.InferRequirements(targets, provides).ToList();
                    var scripts = p.Files.Where(f => f.Size < 1_000_000 && (f.Target.EndsWith(".reds", StringComparison.OrdinalIgnoreCase) || f.Target.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)))
                        .Select(f =>
                        {
                            var path = Library.PackageFile(p.PackageId, f.StoredPath);
                            try { return (GamePath.Parse(f.Target), File.Exists(path) ? File.ReadAllText(path) : ""); }
                            catch (IOException) { return (GamePath.Parse(f.Target), ""); }
                        });
                    foreach (var r in FrameworkCatalog.InferFromContent(scripts, provides))
                        if (reqs.All(x => x.Capability != r.Capability)) reqs.Add(r);
                    // what FIXER listed for its own quest cannot be read from the files again
                    foreach (var r in p.Requirements.Where(o => o.Origin == FixerService.RequirementOrigin))
                        if (!provides.Contains(r.Capability) && reqs.All(x => x.Capability != r.Capability)) reqs.Add(r);
                }
                if (p.NexusModId is { } nexusId && pages.TryGetValue(nexusId, out var info))
                    foreach (var nr in info.Requirements)
                        if (FrameworkCatalog.CapabilityOfNexusId(nr.ModId) is { } cap && !provides.Contains(cap) && reqs.All(x => x.Capability != cap))
                            reqs.Add(new RequirementSpec(cap, !NexusInfo.IsOptionalNote(nr.Notes), "nexus", $"listed on the Nexus page → {Capabilities.DisplayName(cap)}"));
                reqs = reqs.OrderBy(r => r.Capability, StringComparer.Ordinal).ToList();
                var same = reqs.Select(r => r.Capability + r.Origin).SequenceEqual(p.Requirements.Select(r => r.Capability + r.Origin))
                    && provides.OrderBy(x => x).SequenceEqual(p.Provides.OrderBy(x => x));
                if (same && read) continue;
                Store.UpdatePackage(p with { Requirements = reqs, Provides = provides, RequirementRules = FrameworkCatalog.RulesVersion });
                if (!same) changed++;
            }
        });
        return changed;
    }

    /// <summary>Links a library package to a mod on Nexus (id typed by the user or taken from a link).</summary>
    /// <param name="nexusFileId">The exact file on Nexus when it is known; a link to another mod forgets the old file.</param>
    public PackageManifest LinkToNexus(string packageId, string nexusModId, string? nexusFileId = null)
    {
        var p = Store.GetPackage(packageId) ?? throw new InvalidOperationException(I18n.Format($"unknown package {packageId}"));
        if (nexusModId.Length == 0 || !nexusModId.All(char.IsDigit)) throw new InvalidOperationException(I18n.Text("a Nexus mod id is a number, for example 107"));
        var fileId = nexusFileId ?? (p.NexusModId == nexusModId ? p.NexusFileId : null);
        var q = p with { NexusModId = nexusModId, NexusFileId = fileId, Origin = p.Origin == PackageOrigin.Captured ? p.Origin : PackageOrigin.Nexus };
        Store.UpdatePackage(q);
        return q;
    }

    public StorageInfo StorageInfo()
    {
        var removed = Directory.Exists(Removed.Root) ? Directory.EnumerateDirectories(Removed.Root).Count() : 0;
        var (dl, dlBytes) = Afterlife.Infrastructure.Storage.FilesIn(Library.Downloads);
        return new StorageInfo(removed, Afterlife.Infrastructure.Storage.SizeOf(Removed.Root), dl, dlBytes,
            Afterlife.Infrastructure.Storage.SizeOf(Library.Staging) + Afterlife.Infrastructure.Storage.SizeOf(Library.Backups));
    }

    /// <summary>Deletes kept files for good. Never touches the game, the mods in the library or an unfinished change.</summary>
    public long PurgeStorage(bool removed, bool downloads, bool temp)
    {
        using var _ = InstallLock.Acquire(Library, GameRoot);
        if (Store.GetUnfinishedOperation() is not null) throw new InvalidOperationException(I18n.Text("finish or undo the interrupted change first"));
        long freed = 0;
        if (removed) freed += Removed.PurgeAll();
        if (downloads) freed += Afterlife.Infrastructure.Storage.Empty(Library.Downloads);
        if (temp) freed += Afterlife.Infrastructure.Storage.Empty(Library.Staging) + Afterlife.Infrastructure.Storage.Empty(Library.Backups);
        return freed;
    }
}
