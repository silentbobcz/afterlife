using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>A revision downloads separately. The live collection and its profile stay intact until every replacement verifies.</summary>
public static class CollectionRevision
{
    private static string Key(string slug) => "collection.pending:" + slug;

    public static CollectionRecord? Pending(AfterlifeStore store, string slug) =>
        store.GetMeta(Key(slug)) is { Length: > 0 } json ? Json.Deserialize<CollectionRecord>(json) : null;

    public static CollectionRecord? Download(AfterlifeStore store, string slug) =>
        Pending(store, slug) ?? CollectionStore.Load(store, slug);

    public static void Clear(AfterlifeStore store, string slug) => store.SetMeta(Key(slug), "");

    public static HashSet<string> StagedPackages(AfterlifeStore store)
    {
        var staged = new HashSet<string>(StringComparer.Ordinal);
        foreach (var json in store.GetMetaByPrefix(Key("")).Values.Where(s => s.Length > 0))
        {
            var pending = Json.Deserialize<CollectionRecord>(json);
            if (CollectionStore.Load(store, pending.Slug) is { } live)
                staged.UnionWith(pending.PackageOf.Values.Except(live.PackageOf.Values).Except(pending.PreExisting));
        }
        return staged;
    }

    public static void Save(AfterlifeStore store, CollectionRecord record) =>
        store.SetMeta(Key(record.Slug), Json.Serialize(record));

    public static CollectionRecord Stage(InstallCoordinator c, CollectionRecord current, CollectionRevisionInfo revision)
    {
        var packages = c.Store.GetPackages();
        var chosen = current.ChosenOptional.ToHashSet(StringComparer.Ordinal);
        var changes = CollectionLogic.Diff(current.Revision, revision);
        foreach (var (old, next) in changes.Updated)
            if (chosen.Remove(old.Key)) chosen.Add(next.Key);
        var map = new Dictionary<string, string>();
        var preExisting = current.PreExisting.ToHashSet(StringComparer.Ordinal);
        foreach (var state in CollectionLogic.States(revision, packages))
        {
            var item = state.Item;
            if (item.Optional && !chosen.Contains(item.Key)) continue;
            if (current.PackageOf.TryGetValue(item.Key, out var existing) && c.Store.GetPackage(existing) is not null)
                map[item.Key] = existing;
            else if (state.Status == ItemStatus.InLibrary && state.PackageId is { } have)
            {
                map[item.Key] = have;
                if (!current.PackageOf.Values.Contains(have)) preExisting.Add(have);
            }
        }
        var pending = current with { Revision = revision, PackageOf = map, ChosenOptional = chosen.ToList(), PreExisting = preExisting.ToList() };
        CheckLocks(c, current, pending);
        Save(c.Store, pending);
        return pending;
    }

    private static void CheckLocks(InstallCoordinator c, CollectionRecord live, CollectionRecord pending)
    {
        if (live.ProfileId is not { } id || c.Store.GetProfile(id) is not { } owner) return;
        foreach (var (key, pid) in live.PackageOf)
        {
            if (pending.PackageOf.GetValueOrDefault(key) == pid) continue;
            if (c.Store.GetPackage(pid) is { } pkg && owner.IsLocked(pkg.ModId))
                throw new InvalidOperationException(I18n.Format($"{pkg.ModName} is locked in {owner.Name}. Unlock it in VERSION LOCKS before changing this collection."));
        }
    }

    /// <summary>A unique replacement can keep the mod's identity. Additional files have their own identity.</summary>
    public static string? ReplacedModId(AfterlifeStore store, string slug, string itemKey)
    {
        if (Pending(store, slug) is not { } pending || CollectionStore.Load(store, slug) is not { } live) return null;
        var change = CollectionLogic.Diff(live.Revision, pending.Revision).Updated.SingleOrDefault(x => x.New.Key == itemKey);
        return change.Old is not null && live.PackageOf.TryGetValue(change.Old.Key, out var old)
            ? store.GetPackage(old)?.ModId : null;
    }

    public static bool Complete(InstallCoordinator c, string slug)
    {
        if (Pending(c.Store, slug) is not { } pending) return true;
        if (CollectionStore.Load(c.Store, slug) is not { } live || pending.Missing.Count != 0) return false;
        CheckLocks(c, live, pending);
        var files = new PhysicalFileOps();
        var held = live.PackageOf.Values.ToHashSet(StringComparer.Ordinal);
        foreach (var id in pending.PackageOf.Values.Distinct())
        {
            var pkg = c.Store.GetPackage(id) ?? throw new InvalidOperationException(I18n.Text("A package was removed. Check for the revision again."));
            if (held.Contains(id)) continue;
            foreach (var file in pkg.Files)
            {
                var path = c.Library.PackageFile(id, file.StoredPath);
                if (files.GetMeta(path)?.Size != file.Size || files.Hash(path) != file.Hash)
                    throw new InvalidOperationException(I18n.Format($"{pkg.ModName} failed verification. Repair the library before updating the collection."));
            }
        }
        // Never delete files or entries from another profile on a revision change.
        c.Store.InTransaction(() =>
        {
            if (live.ProfileId is { } pid && c.Store.GetProfile(pid) is not null)
            {
                var other = CollectionStore.List(c.Store).Where(x => x.Slug != slug && x.ProfileId == pid)
                    .SelectMany(x => x.PackageOf.Values).ToHashSet();
                var dropped = held.Except(pending.PackageOf.Values).Except(other).Except(live.PreExisting).ToHashSet();
                // Carry the winning file choices, exceptions, position and enabled state across a replacement.
                var additions = pending.PackageOf.Values.Except(held).ToHashSet();
                var shared = other.Select(c.Store.GetPackage).OfType<PackageManifest>().ToLookup(p => p.ModId);
                foreach (var target in additions.Select(c.Store.GetPackage).OfType<PackageManifest>())
                    if (shared[target.ModId].Any(p => p.PackageId != target.PackageId))
                        throw new InvalidOperationException(I18n.Format($"Another collection in this profile uses a different version of {target.ModName}. Resolve the version conflict before updating."));
                foreach (var (old, next) in CollectionLogic.Diff(live.Revision, pending.Revision).Updated)
                {
                    if (!live.PackageOf.TryGetValue(old.Key, out var from) || !pending.PackageOf.TryGetValue(next.Key, out var to)
                        || other.Contains(from) || held.Contains(to)) continue;
                    var owner = c.Store.GetProfile(pid)!;
                    if (!ProfileUpdates.Has(owner, from) || c.Store.GetPackage(to) is not { } target ||
                        owner.IsLocked(target.ModId) || ProfileUpdates.IsRemoved(owner, target)) continue;
                    if (ProfileUpdates.Replace(owner, from, to) is not { } updated) continue;
                    c.Store.SaveProfile(updated);
                    dropped.Remove(from);
                    additions.Remove(to);
                }
                if (dropped.Count > 0)
                {
                    var p = c.Store.GetProfile(pid)!;
                    foreach (var id in dropped) p = p.WithoutEntry(id);
                    c.Store.SaveProfile(p with
                    {
                        PathWinners = p.PathWinners.Where(kv => !dropped.Contains(kv.Value)).ToDictionary(),
                        Overrides = p.Overrides.Where(x => !dropped.Contains(x.PackageId)).ToList(),
                    });
                }
                CollectionSwitch.SwitchOn(c, pid, additions);
            }
            CollectionStore.Save(c.Store, pending with { ProfileId = live.ProfileId, OrderLocked = live.OrderLocked });
            Clear(c.Store, slug);
        });
        return true;
    }
}
