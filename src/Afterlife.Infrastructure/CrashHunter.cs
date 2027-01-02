using Afterlife.Core;

namespace Afterlife.Infrastructure;

public enum HuntStage { Baseline, Split, Verify, Return }

public sealed record HuntSession(ProfileState Original, ProfileState Trial, string[] Candidates, string[] Sample,
    string[] Included, Dictionary<string, string[]> Dependencies, string[] Core, int Round, HuntStage Stage,
    string? Finding = null);

/// <summary>One reversible experiment per library. Only the ordinary Apply command writes game files.</summary>
public static class CrashHunter
{
    private const string Key = "hunter.session";
    private const string Protected = "hunter.protected";

    public static HuntSession? Current(AfterlifeStore store) =>
        store.GetMeta(Key) is { Length: > 0 } json ? Json.Deserialize<HuntSession>(json) : null;

    public static HuntSession Start(InstallCoordinator c)
    {
        if (Current(c.Store) is not null) throw new InvalidOperationException(I18n.Text("Finish the current test first."));
        var o = OverviewBuilder.Build(c);
        var original = c.SelectedProfile;
        if (original.IsSystemModsOff || !o.IsDeployedProfile || o.MembershipChanged || !o.Preview.CanApply || !o.Preview.Plan.IsNoop ||
            o.Preview.Snapshot.ExcludedPackages.Count > 0 || o.Status.BuildChanged)
            throw new InvalidOperationException(I18n.Text("Close the game, resolve any issues and apply your failing profile first."));

        var enabled = original.Entries.Where(e => e.Enabled).Select(e => e.PackageId).ToHashSet();
        var active = o.Mods.Where(x => enabled.Contains(x.Package.PackageId)).ToList();
        if (active.Count != enabled.Count) throw new InvalidOperationException(I18n.Text("Some packages are missing. Run Library Doctor first."));
        var core = active.Where(x => x.Package.Provides.Any(cap => cap.StartsWith("framework:", StringComparison.Ordinal)))
            .Select(x => x.Package.PackageId).ToArray();
        var graph = Dependencies(active);
        var baseline = Expand(core, graph);
        // Testing recently added or changed packages first often shortens the search.
        var last = c.Store.GetLastGeneration()!;
        var previous = c.Store.GetOperation(last.OperationId)?.PreviousGenerationId;
        var known = previous is not null && c.Store.GetGeneration(previous) is { } gen
            ? Json.Deserialize<DeploymentSnapshot>(gen.SnapshotJson).IncludedPackages.ToHashSet() : [];
        var candidates = active.Where(x => x.Package.LayerOfModId is null && !baseline.Contains(x.Package.PackageId))
            .OrderBy(x => known.Contains(x.Package.PackageId)).ThenByDescending(x => x.Package.ImportedAt)
            .Select(x => x.Package.PackageId).ToArray();
        if (candidates.Length == 0) throw new InvalidOperationException(I18n.Text("No enabled mods to test outside the core and its requirements."));
        var trial = original with { Id = "hunt-" + Guid.NewGuid().ToString("N"), Name = "Crash Hunter", Revision = 0 };
        var session = new HuntSession(original, trial, candidates, [], [], graph, core, 0, HuntStage.Baseline);
        return Prepare(c, session, [], HuntStage.Baseline);
    }

    private static Dictionary<string, string[]> Dependencies(List<ModOverview> active)
    {
        var graph = new Dictionary<string, string[]>();
        var providers = active.SelectMany(x => x.Package.Provides.Select(cap => (cap, x.Package.PackageId)))
            .ToLookup(x => x.cap, x => x.PackageId);
        var nexus = active.Where(x => x.NexusConfirmed && x.NexusId is not null)
            .ToLookup(x => x.NexusId!, x => x.Package.PackageId);
        var layers = active.Where(x => x.Package.LayerOfModId is not null)
            .ToLookup(x => x.Package.LayerOfModId!, x => x.Package.PackageId);
        var ids = active.Select(x => x.Package.PackageId).ToHashSet();
        foreach (var m in active)
        {
            var p = m.Package;
            var links = m.RequirementLinks.Where(r => !r.External && !r.Optional && r.ModId is not null);
            graph[p.PackageId] = p.Requirements.Where(r => r.Mandatory).SelectMany(r => providers[r.Capability])
                .Concat(links.SelectMany(r => nexus[r.ModId!]))
                .Concat(m.Requirements.Select(r => r.ProviderPackageId).OfType<string>().Where(ids.Contains))
                .Concat(layers[p.ModId]).Distinct().ToArray();
        }
        return graph;
    }

    private static HashSet<string> Expand(IEnumerable<string> seed, Dictionary<string, string[]> graph)
    {
        var on = seed.ToHashSet();
        var queue = new Queue<string>(on);
        while (queue.TryDequeue(out var id))
            foreach (var required in graph[id])
                if (on.Add(required)) queue.Enqueue(required);
        return on;
    }

    private static HuntSession Prepare(InstallCoordinator c, HuntSession s, string[] sample, HuntStage stage)
    {
        var on = Expand(sample.Concat(s.Core), s.Dependencies);
        var entries = s.Original.Entries.Select(e => e with { Enabled = on.Contains(e.PackageId) }).ToArray();
        var trial = s.Trial with { Entries = entries, Revision = s.Trial.Revision + 1, Name = $"Crash Hunter · {s.Round + 1}" };
        var next = s with { Trial = trial, Sample = sample, Included = on.ToArray(), Round = s.Round + 1, Stage = stage };
        c.Store.InTransaction(() =>
        {
            c.Store.SaveProfile(trial);
            RestorePoints.PreserveOrder(c.Store, trial);
            c.SelectProfile(trial.Id);
            c.Store.SetMeta(Key, Json.Serialize(next));
            c.Store.SetMeta(Protected, Json.Serialize(s.Original.Entries.Select(e => e.PackageId).ToArray()));
        });
        return next;
    }

    public static bool Ready(InstallCoordinator c, HuntSession s)
    {
        if (s.Stage == HuntStage.Return || c.PendingRecovery is not null || c.SelectedProfile.Id != s.Trial.Id ||
            c.Store.GetLastGeneration() is not { } last || last.ProfileId != s.Trial.Id || c.Status().BuildChanged) return false;
        var preview = c.Preview();
        return preview.CanApply && preview.Plan.IsNoop && preview.Snapshot.ExcludedPackages.Count == 0 &&
            Json.Serialize(c.SelectedProfile) == Json.Serialize(s.Trial) &&
            preview.Snapshot.IncludedPackages.ToHashSet().SetEquals(s.Included) &&
            Json.Deserialize<DeploymentSnapshot>(last.SnapshotJson).IncludedPackages.ToHashSet().SetEquals(s.Included);
    }

    public static HuntSession Answer(InstallCoordinator c, bool crashed)
    {
        var s = Current(c.Store) ?? throw new InvalidOperationException(I18n.Text("No active test."));
        if (!Ready(c, s)) throw new InvalidOperationException(I18n.Text("Apply the unedited test profile and close the game before reporting a result."));
        if (s.Stage == HuntStage.Baseline && crashed)
            return Return(c, I18n.Text("The core-only test failed. Check the game, manual mods and core dependencies before blaming an individual mod."));
        if (s.Stage == HuntStage.Verify)
        {
            var name = c.Store.GetPackage(s.Sample.Single())?.ModName ?? s.Sample.Single();
            return Return(c, crashed
                ? I18n.Format($"The issue reproduced with {name} and its requirements. Check this group first. This is not proof of a single cause.")
                : I18n.Format($"The issue did not reproduce with {name} alone and its requirements. A combination or an intermittent issue is likely."));
        }

        var rest = s.Candidates;
        if (s.Stage == HuntStage.Split)
        {
            var tested = s.Included.ToHashSet();
            rest = s.Candidates.Where(id => tested.Contains(id) == crashed).ToArray();
            if (rest.Length == 0 || rest.Length == s.Candidates.Length)
                return Return(c, I18n.Text("These dependencies cannot be separated reliably. Check the last group together."));
        }
        s = s with { Candidates = rest };
        if (rest.Length == 1) return Prepare(c, s, rest, HuntStage.Verify);
        var sample = rest.Take((rest.Length + 1) / 2).ToArray();
        if (rest.All(Expand(sample, s.Dependencies).Contains))
            sample = rest.Skip(sample.Length).ToArray();
        if (rest.All(Expand(sample, s.Dependencies).Contains))
            return Return(c, I18n.Text("These mods depend on one another. Test the group together or inspect the script log."));
        return Prepare(c, s, sample, HuntStage.Split);
    }

    public static HuntSession Return(InstallCoordinator c, string finding = "Test stopped.")
    {
        var s = Current(c.Store) ?? throw new InvalidOperationException(I18n.Text("No active test."));
        if (c.PendingRecovery is not null) throw new InvalidOperationException(I18n.Text("Complete recovery first."));
        var saved = c.Store.GetProfile(s.Original.Id);
        // Never overwrite edits made while testing. A deleted or edited source is restored into a separate copy.
        var target = saved is not null && Json.Serialize(saved) == Json.Serialize(s.Original)
            ? saved : s.Original with { Id = "p-" + Guid.NewGuid().ToString("N"), Name = s.Original.Name + " · before test" };
        var next = s with { Stage = HuntStage.Return, Original = target, Finding = finding };
        c.Store.InTransaction(() =>
        {
            if (target != saved) c.Store.SaveProfile(target);
            RestorePoints.PreserveOrder(c.Store, target);
            c.SelectProfile(target.Id);
            c.Store.SetMeta(Key, Json.Serialize(next));
        });
        FinishReturn(c);
        return next;
    }

    public static bool FinishReturn(InstallCoordinator c)
    {
        if (Current(c.Store) is not { Stage: HuntStage.Return } s || c.PendingRecovery is not null ||
            c.Store.GetLastGeneration() is not { } last || last.ProfileId != s.Original.Id ||
            c.SelectedProfile.Id != s.Original.Id || Json.Serialize(c.SelectedProfile) != Json.Serialize(s.Original)) return false;
        var preview = c.Preview();
        if (!preview.CanApply || !preview.Plan.IsNoop || preview.Snapshot.ExcludedPackages.Count != 0 ||
            !Json.Deserialize<DeploymentSnapshot>(last.SnapshotJson).IncludedPackages.ToHashSet()
                .SetEquals(s.Original.Entries.Where(x => x.Enabled).Select(x => x.PackageId))) return false;
        c.Store.InTransaction(() =>
        {
            if (c.Store.GetProfile(s.Trial.Id) is { } trial && Json.Serialize(trial) == Json.Serialize(s.Trial))
                c.Store.DeleteProfile(trial.Id);
            c.Store.SetMeta(Protected, "");
            c.Store.SetMeta(Key, "");
        });
        return true;
    }
}
