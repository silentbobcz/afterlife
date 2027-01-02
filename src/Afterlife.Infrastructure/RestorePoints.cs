using Afterlife.Core;

namespace Afterlife.Infrastructure;

public sealed record SavedPackage(string PackageId, string Name, string Version, string Digest, long Size);
public sealed record RestorePoint(string Id, string Label, DateTimeOffset Saved, GameFingerprint? Build,
    ProfileState Profile, IReadOnlyList<SavedPackage> Packages)
{
    public long Size => Packages.Sum(p => p.Size);
}

public sealed record ProfileReview(ProfileState Target, IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings,
    int FileChanges, GameFingerprint? Build);

/// <summary>Named, immutable references to working profiles. Neither saving nor restoring writes to the game.</summary>
public static class RestorePoints
{
    private const string Key = "profiles.restore.v1";
    private const string OrderKey = "profiles.saved-order.";
    internal static string KeptReason => I18n.Text("protected by a restore point or Crash Hunter");

    public static IReadOnlyList<RestorePoint> List(AfterlifeStore store)
    {
        if (store.GetMeta(Key) is not { } json) return [];
        try
        {
            var points = Json.Deserialize<List<RestorePoint>>(json);
            if (points is null || points.Any(p => p?.Profile?.Entries is null || p.Packages is null))
                throw new System.Text.Json.JsonException();
            return points;
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new InvalidOperationException(I18n.Text("The saved profiles cannot be read. Package deletion is blocked to protect them."), ex);
        }
    }

    private static string[] HunterIds(AfterlifeStore store) =>
        store.GetMeta("hunter.protected") is { Length: > 0 } hunter ? Json.Deserialize<string[]>(hunter) : [];

    public static IReadOnlySet<string> ProtectedIds(AfterlifeStore store)
    {
        var ids = List(store).SelectMany(p => p.Profile.Entries).Select(e => e.PackageId).ToHashSet(StringComparer.Ordinal);
        ids.UnionWith(HunterIds(store));
        return ids;
    }

    // Describe only the requested versions. The delete operation still checks protection under the install lock.
    public static (string? Reason, bool Hunting) ExplainProtection(AfterlifeStore store, IReadOnlyCollection<string> packageIds)
    {
        var ids = packageIds.ToHashSet(StringComparer.Ordinal);
        var labels = List(store).Where(p => p.Profile.Entries.Any(e => ids.Contains(e.PackageId)))
            .Select(p => p.Label).ToList();
        var hunting = ids.Overlaps(HunterIds(store));
        var reasons = new List<string>();
        if (labels.Count > 0) reasons.Add($"restore {(labels.Count == 1 ? "point" : "points")} {string.Join(", ", labels)}");
        if (hunting) reasons.Add("Crash Hunter");
        return (reasons.Count == 0 ? null : I18n.Text("Protected by ") + string.Join(I18n.Text(" and "), reasons) + ".", hunting);
    }

    public static bool Protects(AfterlifeStore store, string packageId) => ProtectedIds(store).Contains(packageId);

    /// <summary>Stored payload size, counting a package shared by multiple points only once.</summary>
    public static long RetainedBytes(IEnumerable<RestorePoint> points) =>
        points.SelectMany(p => p.Packages).DistinctBy(p => p.PackageId).Sum(p => p.Size);

    public static RestorePoint Save(InstallCoordinator c, string label)
    {
        using var guard = InstallLock.Acquire(c.Library, c.GameRoot);
        var status = c.Status();
        var profile = status.Selected;
        if (string.IsNullOrWhiteSpace(label)) throw new InvalidOperationException(I18n.Text("Name this restore point."));
        if (profile.IsSystemModsOff || status.LastGeneration?.ProfileId != profile.Id)
            throw new InvalidOperationException(I18n.Text("First select the profile you applied and played with."));
        var preview = c.Preview();
        if (!preview.CanApply || !preview.Plan.IsNoop || preview.Snapshot.ExcludedPackages.Count != 0 ||
            !preview.Snapshot.IncludedPackages.ToHashSet().SetEquals(Json.Deserialize<DeploymentSnapshot>(status.LastGeneration.SnapshotJson).IncludedPackages))
            throw new InvalidOperationException(I18n.Text("Apply pending changes and resolve held-back mods before saving a working profile."));

        var packages = c.Store.GetPackages().ToDictionary(p => p.PackageId);
        var saved = profile.Entries.Select(e =>
        {
            if (!packages.TryGetValue(e.PackageId, out var p))
                throw new InvalidOperationException(I18n.Format($"Missing package {e.PackageId}. Check the library first."));
            return new SavedPackage(p.PackageId, p.ModName, p.Version, p.ManifestDigest, p.Files.Sum(f => f.Size));
        }).ToList();
        var problems = LibraryDoctor.Check(c, saved.Select(p => p.PackageId).ToList());
        if (problems.Count != 0) throw new InvalidOperationException(I18n.Format($"Check the library first. {problems[0]}"));
        var point = new RestorePoint(Guid.NewGuid().ToString("N"), label.Trim(), DateTimeOffset.UtcNow, status.Fingerprint, profile, saved);
        c.Store.InTransaction(() =>
        {
            if (Json.Serialize(c.SelectedProfile) != Json.Serialize(profile))
                throw new InvalidOperationException(I18n.Text("The profile changed during verification. Save it again."));
            c.Store.SetMeta(Key, Json.Serialize(List(c.Store).Prepend(point).ToList()));
        });
        return point;
    }

    public static void Forget(AfterlifeStore store, string id) => store.InTransaction(() =>
        store.SetMeta(Key, Json.Serialize(List(store).Where(p => p.Id != id).ToList())));

    /// <summary>Check all entries, including disabled backups, then plan the proposed copy in memory.</summary>
    public static ProfileReview Review(InstallCoordinator c, ProfileState target, RestorePoint? point = null)
    {
        var status = c.Status();
        var problems = new List<string>();
        var warnings = new List<string>();
        if (target.IsSystemModsOff) problems.Add(I18n.Text("Select a mod profile."));
        if (status.Unfinished is not null) problems.Add(I18n.Text("Finish recovery first."));
        if (point is not null && (status.Fingerprint is null || point.Build is null || !point.Build.SameExecutable(status.Fingerprint)))
            warnings.Add(I18n.Format($"Check game compatibility. Saved with {point.Build?.Display ?? I18n.Text("unknown build")}, now {status.Fingerprint?.Display ?? I18n.Text("unknown build")}."));
        var known = c.Store.GetPackages().ToDictionary(p => p.PackageId);
        var expected = point?.Packages.ToDictionary(p => p.PackageId);
        var present = new List<string>();
        foreach (var e in target.Entries)
        {
            var saved = expected?.GetValueOrDefault(e.PackageId);
            if (!known.TryGetValue(e.PackageId, out var p))
                problems.Add(I18n.Format($"Missing package · {(saved is null ? e.PackageId : $"{saved.Name} {saved.Version}")}"));
            else if (saved is not null && saved.Digest != p.ManifestDigest)
                problems.Add(I18n.Format($"The contents of {saved.Name} {saved.Version} have changed."));
            else present.Add(e.PackageId);
        }
        problems.AddRange(LibraryDoctor.Check(c, present));
        var changes = 0;
        if (problems.Count == 0)
        {
            var scan = c.Scan();
            var snapshot = c.DeployService.BuildSnapshot(target, scan);
            var preview = c.DeployService.MakePreview(snapshot, scan, null);
            changes = preview.Plan.Steps.Count;
            // Conflicts and foreign files may still be resolved in the copy before APPLY.
            warnings.AddRange(snapshot.Issues.Concat(preview.Plan.Blockers).Concat(preview.EnvironmentIssues)
                .Where(x => x.Severity != Severity.Info).Select(i => i.Message).Distinct());
        }
        return new(target, problems, warnings, changes, status.Fingerprint);
    }

    /// <summary>The approved state always becomes a new profile, never an update to either original.</summary>
    public static ProfileState CreateCopy(InstallCoordinator c, ProfileReview review, string name)
    {
        if (review.Problems.Count > 0) throw new InvalidOperationException(review.Problems[0]);
        if (review.Target.IsSystemModsOff || string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException(I18n.Text("Choose a name for the new profile."));
        using var guard = InstallLock.Acquire(c.Library, c.GameRoot);
        var copy = review.Target with { Id = "p-" + Guid.NewGuid().ToString("N"), Name = name.Trim(), Revision = 1 };
        c.Store.InTransaction(() =>
        {
            if (c.Store.GetUnfinishedOperation() is not null) throw new InvalidOperationException(I18n.Text("Finish recovery first."));
            if (c.Profiles.Any(p => p.Name.Equals(copy.Name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(I18n.Text("A profile with that name already exists."));
            var ids = c.Store.GetPackages().Select(p => p.PackageId).ToHashSet(StringComparer.Ordinal);
            if (copy.Entries.Any(e => !ids.Contains(e.PackageId)))
                throw new InvalidOperationException(I18n.Text("The library changed. Review the profile again."));
            c.Store.SaveProfile(copy);
            if (copy.ArchiveOrder.Custom) c.Store.SetMeta(OrderKey + copy.Id, OrderStamp(copy));
            c.SelectProfile(copy.Id);
        });
        return copy;
    }

    // Shared categories may have changed since this order was saved. An explicit reorder, version switch,
    // removal or addition releases it, but a refresh or an on/off switch must not rewrite it.
    private static string OrderStamp(ProfileState p) =>
        ContentHash.Of(Json.Serialize(new { Packages = p.Entries.Select(e => e.PackageId), p.ArchiveOrder }));

    public static bool KeepsOrder(AfterlifeStore store, ProfileState profile) =>
        profile.ArchiveOrder.Custom && store.GetMeta(OrderKey + profile.Id) is { } stamp && stamp == OrderStamp(profile);

    internal static void PreserveOrder(AfterlifeStore store, ProfileState p)
    {
        if (p.ArchiveOrder.Custom) store.SetMeta(OrderKey + p.Id, OrderStamp(p));
    }
}
