using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>Profiles of the library: which one is selected, what is on in it, its load order.</summary>
public sealed class ProfileService
{
    private readonly InstallContext _ctx;
    private AfterlifeStore Store => _ctx.Store;
    private ProfileState SelectedProfile => _ctx.SelectedProfile;

    internal ProfileService(InstallContext ctx) => _ctx = ctx;

    public void SelectProfile(string profileId)
    {
        if (Store.GetProfile(profileId) is null) throw new InvalidOperationException(I18n.Format($"unknown profile {profileId}"));
        Store.SetMeta("profile.selected", profileId);
    }

    public ProfileState CreateProfile(string name, string? copyFromId = null)
    {
        var id = "p-" + Guid.NewGuid().ToString("N")[..8];
        var baseProfile = copyFromId is null ? null : Store.GetProfile(copyFromId);
        var p = baseProfile is null || baseProfile.IsSystemModsOff
            ? ProfileState.Create(id, name)
            : baseProfile with { Id = id, Name = name, Revision = 1, IsSystemModsOff = false };
        Store.InTransaction(() =>
        {
            Store.SaveProfile(p);
            if (baseProfile is not null && RestorePoints.KeepsOrder(Store, baseProfile))
                RestorePoints.PreserveOrder(Store, p);
        });
        return p;
    }

    /// <summary>
    /// Deletes a profile. Mods off cannot be deleted, nor the profile that is in the game now (switch the game
    /// To another profile first, so nothing in the game belongs to a missing profile). Mods stay in the library;
    /// A collection that used the profile keeps its record.
    /// </summary>
    public void DeleteProfile(string profileId)
    {
        var p = Store.GetProfile(profileId) ?? throw new InvalidOperationException(I18n.Format($"unknown profile {profileId}"));
        if (p.IsSystemModsOff) throw new InvalidOperationException(I18n.Text("Mods off cannot be deleted"));
        if (Store.GetLastGeneration()?.ProfileId == profileId && Store.GetLedger().Count > 0)
            throw new InvalidOperationException(I18n.Format($"{p.Name} is in the game now: select another profile and apply first"));
        if (SelectedProfile.Id == profileId)
        {
            var next = Store.GetLastGeneration()?.ProfileId is { } d && d != profileId && Store.GetProfile(d) is not null ? d : ProfileState.ModsOffId;
            Store.SetMeta("profile.selected", next);
        }
        foreach (var r in CollectionStore.List(Store).Where(r => r.ProfileId == profileId))
            CollectionStore.Save(Store, r with { ProfileId = null });
        Store.DeleteProfile(profileId);
    }

    public ProfileState UpdateSelected(Func<ProfileState, ProfileState> change)
    {
        var p = SelectedProfile;
        if (p.IsSystemModsOff)
            throw new InvalidOperationException(I18n.Text("Mods off cannot be edited; select or create another profile"));
        var updated = change(p);
        Store.SaveProfile(updated);
        return updated;
    }

    public ProfileState SetEnabled(string packageId, bool enabled)
    {
        if (Store.GetPackage(packageId) is not { } pkg) throw new InvalidOperationException(I18n.Format($"unknown package {packageId}"));
        ActivityLog.Write("profile", $"{(enabled ? "on " : "off")} {pkg.ModName} [{packageId}] in '{SelectedProfile.Name}'");
        var packages = Store.GetPackages().ToDictionary(x => x.PackageId);
        return UpdateSelected(p => Switch(p, pkg, enabled, packages));
    }

    /// <summary>
    /// On or off in a profile. Switching a mod on ends its removal from the profile. Switching off a package the
    /// profile does not list adds no entry when the mod was removed from the profile or the profile lists another
    /// version of it: a bulk switch-off passes every row of the list, and an entry for the version of another
    /// profile would make this profile hold on to it.
    /// </summary>
    internal static ProfileState Switch(ProfileState p, PackageManifest pkg, bool enabled, IReadOnlyDictionary<string, PackageManifest> packages)
    {
        if (pkg.LayerOfModId is not null) return p.WithEntry(pkg.PackageId, enabled);
        if (p.IsLocked(pkg.ModId))
        {
            var listed = ProfileUpdates.Versions(p, pkg.ModId, packages);
            if (listed.Count == 0 || !listed.Any(e => e.PackageId == pkg.PackageId)) return p;
            if (enabled && ProfileLocks.Choice(listed).PackageId != pkg.PackageId) return p;
            // A lock saved before exact version selection needs its active entry remembered before disabling it.
            if (!enabled && p.IsEnabled(pkg.PackageId)) p = ProfileLocks.Remember(p, listed);
        }
        if (!enabled && !ProfileUpdates.Has(p, pkg.PackageId) &&
            (p.IsRemoved(pkg.ModId) || ProfileUpdates.Versions(p, pkg.ModId, packages).Count != 0)) return p;
        return p.WithEntry(pkg.PackageId, enabled).WithoutRemoval(pkg.ModId);
    }

    public ProfileState SetEnabledMany(string profileId, IReadOnlyCollection<string> packageIds, bool enabled)
    {
        var p = Store.GetProfile(profileId) ?? throw new InvalidOperationException(I18n.Format($"unknown profile {profileId}"));
        if (p.IsSystemModsOff) throw new InvalidOperationException(I18n.Text("Mods off cannot be edited; select or create another profile"));
        var packages = Store.GetPackages().ToDictionary(x => x.PackageId);
        foreach (var id in packageIds)
        {
            if (!packages.TryGetValue(id, out var pkg)) throw new InvalidOperationException(I18n.Format($"unknown package {id}"));
            p = Switch(p, pkg, enabled, packages);
        }
        ActivityLog.Write("profile", $"{(enabled ? "on " : "off")} {Plural.Of(packageIds.Count, "mod")} in '{p.Name}': {string.Join(", ", packageIds)}");
        Store.SaveProfile(p);
        return p;
    }

    /// <summary>A new name for a profile; Mods off keeps its name, two profiles cannot share one.</summary>
    public ProfileState RenameProfile(string profileId, string name)
    {
        var p = Store.GetProfile(profileId) ?? throw new InvalidOperationException(I18n.Format($"unknown profile {profileId}"));
        if (p.IsSystemModsOff) throw new InvalidOperationException(I18n.Text("Mods off cannot be renamed"));
        name = name.Trim();
        if (name.Length == 0) throw new InvalidOperationException(I18n.Text("the name cannot be empty"));
        if (Store.GetProfiles().Any(x => x.Id != profileId && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(I18n.Format($"a profile {name} already exists"));
        var q = p with { Name = name };
        Store.SaveProfile(q);
        return q;
    }

    /// <summary>
    /// Drag-and-drop order of a profile: top loads first and wins archive conflicts. The order of the profile entries
    /// Follows the list and AFTERLIFE writes archive/pc/mod/modlist.txt from it. Archives installed outside AFTERLIFE
    /// Load after the listed ones; an existing modlist.txt is kept as a baseline and restored later.
    /// The window passes every row of its list: a mod the profile does not have yet gets an entry (off), but never
    /// another version of a mod the profile has, nor a mod removed from it (<see cref="ProfileUpdates.Reorderable"/>).
    /// </summary>
    public ProfileState Reorder(string profileId, IReadOnlyList<string> orderedPackageIds)
    {
        var p = Store.GetProfile(profileId) ?? throw new InvalidOperationException(I18n.Format($"unknown profile {profileId}"));
        if (p.IsSystemModsOff) throw new InvalidOperationException(I18n.Text("Mods off cannot be edited; select or create another profile"));
        var packages = Store.GetPackages().ToDictionary(x => x.PackageId);
        var ordered = ProfileUpdates.Reorderable(p, orderedPackageIds, packages);
        var placed = ordered.ToHashSet(StringComparer.Ordinal);
        var byId = p.Entries.ToDictionary(e => e.PackageId);
        var entries = ordered.Select(id => byId.TryGetValue(id, out var e) ? e : new ProfileEntry(id, false)).ToList();
        entries.AddRange(p.Entries.Where(e => !placed.Contains(e.PackageId)));
        var archives = ArchiveOrderOf(ordered, packages);
        var q = p with
        {
            Entries = entries,
            ArchiveOrder = new ArchiveOrderSettings(true, archives, true, true),
            Revision = p.Revision + 1,
        };
        Store.SaveProfile(q);
        return q;
    }

    /// <summary>
    /// The archive order (modlist.txt) that <see cref="Reorder"/> stores for a list of mods: their .archive files in
    /// the order of the mods, by file name inside one mod. Unknown mods are skipped.
    /// </summary>
    public static List<string> ArchiveOrderOf(IReadOnlyList<string> orderedPackageIds, IReadOnlyDictionary<string, PackageManifest> packages) =>
        orderedPackageIds.Where(packages.ContainsKey).Distinct()
            .SelectMany(id => packages[id].Files.Select(f => GamePath.Parse(f.Target))
                .Where(g => string.Equals(g.ParentValue, "archive/pc/mod", StringComparison.OrdinalIgnoreCase) && g.Extension == ".archive")
                .Select(g => g.FileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Back to the game's default (alphabetical) archive order.</summary>
    public ProfileState ResetOrder(string profileId)
    {
        var p = Store.GetProfile(profileId) ?? throw new InvalidOperationException(I18n.Format($"unknown profile {profileId}"));
        if (p.IsSystemModsOff) throw new InvalidOperationException(I18n.Text("Mods off cannot be edited; select or create another profile"));
        var q = p.WithArchiveOrder(ArchiveOrderSettings.Default);
        Store.SaveProfile(q);
        return q;
    }

    private ProfileState Editable(string profileId)
    {
        var p = Store.GetProfile(profileId) ?? throw new InvalidOperationException(I18n.Format($"unknown profile {profileId}"));
        if (p.IsSystemModsOff) throw new InvalidOperationException(I18n.Text("Mods off cannot be edited; select or create another profile"));
        return p;
    }

    /// <summary>
    /// Takes mods out of one profile: every version of the mod and its captured edits lose their entry, their file
    /// conflict wins and their requirement overrides there, and the profile remembers the mod as removed
    /// (<see cref="ProfileState.RemovedMods"/>), so a reorder does not list it again. Other profiles, collections and
    /// the library do not change, also when no other profile has the mod. The game changes with the next apply of
    /// this profile. Captured edits given on their own only lose their entry.
    /// </summary>
    public ProfileState RemoveFromProfile(string profileId, IReadOnlyCollection<string> packageIds)
    {
        var p = Editable(profileId);
        var packages = Store.GetPackages();
        var byId = packages.ToDictionary(x => x.PackageId);
        var mods = new List<string>();
        var gone = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in packageIds)
        {
            if (!byId.TryGetValue(id, out var pkg)) throw new InvalidOperationException(I18n.Format($"unknown package {id}"));
            if (pkg.LayerOfModId is not null) gone.Add(id);
            else if (!mods.Contains(pkg.ModId)) mods.Add(pkg.ModId);
        }
        foreach (var x in packages.Where(m => mods.Contains(m.LayerOfModId ?? m.ModId))) gone.Add(x.PackageId);
        var q = p with
        {
            Entries = p.Entries.Where(e => !gone.Contains(e.PackageId)).ToList(),
            PathWinners = p.PathWinners.Where(kv => !gone.Contains(kv.Value)).ToDictionary(kv => kv.Key, kv => kv.Value),
            Overrides = p.Overrides.Where(o => !gone.Contains(o.PackageId)).ToList(),
            LockedModIds = p.LockedModIds.Except(mods).ToList(),
            RemovedMods = p.RemovedMods.Concat(mods).Distinct().ToList(),
            Revision = p.Revision + 1,
        };
        ActivityLog.Write("profile", $"removed {Plural.Of(packageIds.Count, "mod")} from '{p.Name}': {string.Join(", ", packageIds)}");
        Store.SaveProfile(q);
        return q;
    }

    /// <summary>
    /// The way back from <see cref="RemoveFromProfile"/>: the mod is no longer remembered as removed and the package
    /// gets an entry, switched off, at the end. A package the profile lists, or a mod it lists another version of,
    /// keeps what it has (changing the version is <see cref="UseVersion"/>).
    /// </summary>
    public ProfileState AddToProfile(string profileId, IReadOnlyCollection<string> packageIds)
    {
        var p = Editable(profileId);
        var packages = Store.GetPackages().ToDictionary(x => x.PackageId);
        var q = p;
        foreach (var id in packageIds)
        {
            if (!packages.TryGetValue(id, out var pkg)) throw new InvalidOperationException(I18n.Format($"unknown package {id}"));
            var isMod = pkg.LayerOfModId is null;
            if (isMod) q = q.WithoutRemoval(pkg.ModId);
            if (ProfileUpdates.Has(q, id) || (isMod && ProfileUpdates.Versions(q, pkg.ModId, packages).Count > 0)) continue;
            q = q.WithEntry(id, false);
        }
        if (ReferenceEquals(q, p)) return p;
        ActivityLog.Write("profile", $"added {Plural.Of(packageIds.Count, "mod")} to '{p.Name}', off: {string.Join(", ", packageIds)}");
        Store.SaveProfile(q);
        return q;
    }

    /// <summary>
    /// The chosen version of a mod takes the place of the version the profile uses now (<see cref="ProfileUpdates.Uses"/>),
    /// older or newer: same position, same on/off, its file conflict wins and requirement overrides. Nothing is
    /// deleted and no other profile or collection changes; the version that was used stays in the library. A version
    /// that is already on stays as it is; when the profile has no version of the mod, the chosen one is added
    /// switched off. With two versions on, the first one is replaced and the other stays on.
    /// </summary>
    public ProfileState UseVersion(string profileId, string packageId)
    {
        var p = Editable(profileId);
        var packages = Store.GetPackages().ToDictionary(x => x.PackageId);
        if (!packages.TryGetValue(packageId, out var pkg)) throw new InvalidOperationException(I18n.Format($"unknown package {packageId}"));
        if (pkg.LayerOfModId is not null) throw new InvalidOperationException(I18n.Text("captured edits are not a version of a mod"));
        if (p.IsEnabled(packageId)) return p;
        if (p.IsLocked(pkg.ModId)) throw new InvalidOperationException(I18n.Format($"Unlock {pkg.ModName} in VERSION LOCKS before changing its version."));
        var others = ProfileUpdates.UsedVersions(p, pkg.ModId, packages).Where(id => id != packageId).ToList();
        var q = p;
        if (others.Count == 0)
        {
            q = q.WithoutRemoval(pkg.ModId);
            if (!ProfileUpdates.Has(q, packageId)) q = q.WithEntry(packageId, false);
            if (ReferenceEquals(q, p)) return p;
        }
        else
        {
            var current = others.FirstOrDefault(p.IsEnabled) ?? others[0];
            // versions that are all off fold into the chosen one, the current version last, so its place is kept
            foreach (var id in others.Where(id => id != current && !p.IsEnabled(id)))
                q = ProfileUpdates.Replace(q, id, packageId) ?? q;
            q = (ProfileUpdates.Replace(q, current, packageId) ?? q).WithoutRemoval(pkg.ModId);
        }
        ActivityLog.Write("profile", $"{pkg.ModName} {pkg.Version} [{packageId}] is the version of '{p.Name}'");
        Store.SaveProfile(q);
        return q;
    }
}
