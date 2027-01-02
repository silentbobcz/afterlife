using System.Diagnostics;
using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>From profile to game: preview, apply with the journal, recovery, REDmod deploy and launch.</summary>
public sealed class DeployService
{
    private readonly InstallContext _ctx;
    private AfterlifeStore Store => _ctx.Store;
    private LibraryPaths Library => _ctx.LibraryPaths;
    private IFileOps _fs => _ctx.Fs;
    private IGameEnvironment _env => _ctx.Env;
    private string GameRoot => _ctx.GameRoot;
    private ProfileState SelectedProfile => _ctx.SelectedProfile;

    internal DeployService(InstallContext ctx) => _ctx = ctx;

    /// <param name="rescan">false: reuse the last scan of the game folder when only profiles changed (see <see cref="ScanService.CachedScan"/>).</param>
    public PreviewResult Preview(string? profileId = null, PlanDecisions? decisions = null, bool rescan = true)
    {
        var profile = profileId is null ? SelectedProfile : Store.GetProfile(profileId) ?? throw new InvalidOperationException(I18n.Format($"unknown profile {profileId}"));
        var scan = rescan ? _ctx.Scanner.Scan() : _ctx.Scanner.CachedScan();
        var snapshot = BuildSnapshot(profile, scan);
        return MakePreview(snapshot, scan, decisions, verifyContents: false);
    }

    internal PreviewResult MakePreview(DeploymentSnapshot snapshot, ScanResult scan, PlanDecisions? decisions,
        bool verifyContents = true, string? recoveringId = null)
    {
        var ledger = Store.GetLedger();
        var observer = new GameStateObserver(GameRoot, _fs, _ctx.Hashes, _ctx.Scanner.SeenFiles());
        var plan = Planner.Create(snapshot, ledger, observer, Store.GetBaseline(ModlistFormat.RelativePath), decisions);
        var damaged = LibraryDoctor.CheckSources(Library, Store, plan, verifyContents ? null : _ctx.Scanner.SeenSources);
        if (damaged.Count > 0) plan = plan with { Blockers = [.. plan.Blockers, .. damaged] };
        return new PreviewResult(snapshot, plan, scan, EnvironmentIssues(recoveringId));
    }

    internal DeploymentSnapshot BuildSnapshot(ProfileState profile, ScanResult scan)
    {
        var packages = Store.GetPackages().ToDictionary(p => p.PackageId);
        var incumbents = Store.GetLedger().Values.Where(l => l.Kind == ArtifactKind.Payload)
            .ToDictionary(l => l.Path.ToUpperInvariant(), l => l.Owner, StringComparer.Ordinal);
        return SnapshotBuilder.Build(new SnapshotInputs(profile, packages, scan.ExternalCapabilities, incumbents, scan.UnmanagedArchiveNames),
            "snap-" + Guid.NewGuid().ToString("N")[..12]);
    }

    public List<Issue> EnvironmentIssues() => EnvironmentIssues(null);

    private List<Issue> EnvironmentIssues(string? recoveringId)
    {
        var list = new List<Issue>();
        if (_env.IsGameRunning()) list.Add(new Issue(IssueKind.GameRunning, Severity.Blocking, I18n.Text("Cyberpunk 2077 is running; close it before changing mods")));
        var unfinished = Store.GetUnfinishedOperation();
        if (unfinished is not null && unfinished.Id != recoveringId)
            list.Add(new Issue(IssueKind.RecoveryRequired, Severity.Blocking, I18n.Format($"an operation did not finish ({unfinished.Status}); run recovery first")));
        if (BuildChanged(out var fp)) list.Add(new Issue(IssueKind.BuildChanged, Severity.Warning, I18n.Format($"game updated to {fp?.Display ?? "unknown"}; review before modded launch")));
        return list;
    }

    public bool BuildChanged(out GameFingerprint? current)
    {
        current = _env.Fingerprint(GameRoot);
        var ackJson = Store.GetMeta("game.fingerprint.ack");
        if (current is null || ackJson is null) return false;
        return !Json.Deserialize<GameFingerprint>(ackJson).SameExecutable(current);
    }

    public void AcknowledgeBuild()
    {
        var fp = _env.Fingerprint(GameRoot);
        if (fp is not null) Store.SetMeta("game.fingerprint.ack", Json.Serialize(fp));
    }

    public ApplyResult Apply(string? profileId = null, PlanDecisions? decisions = null, IProgress<DeployProgress>? progress = null)
    {
        using var _ = InstallLock.Acquire(Library, GameRoot);
        progress?.Report(new DeployProgress(DeployPhase.Preparing, 0, 0));
        _ctx.Hashes.Clear(); // a plan that is carried out is built from the disk, not from memory
        var profile = profileId is null ? SelectedProfile : Store.GetProfile(profileId) ?? throw new InvalidOperationException(I18n.Format($"unknown profile {profileId}"));
        var scan = _ctx.Scanner.Scan();
        var preview = MakePreview(BuildSnapshot(profile, scan), scan, decisions);
        ActivityLog.Plan($"apply profile {preview.Snapshot.ProfileId} ({Plural.Of(preview.Snapshot.IncludedPackages.Count, "mod")} included, {preview.Snapshot.ExcludedPackages.Count} held back)", preview.Plan);
        if (!preview.CanApply)
        {
            var reason = "blocked: " + string.Join("; ", preview.Plan.Blockers.Concat(preview.EnvironmentIssues.Where(i => i.Severity == Severity.Blocking)).Select(i => i.Message));
            ActivityLog.Write("apply", reason);
            return new ApplyResult(preview, null, reason);
        }
        if (preview.Plan.IsNoop && Store.GetLastGeneration() is { } last && preview.Snapshot.ProfileId == last.ProfileId
            && preview.Snapshot.IncludedPackages.ToHashSet().SetEquals(Json.Deserialize<DeploymentSnapshot>(last.SnapshotJson).IncludedPackages))
            return new ApplyResult(preview, null, "already deployed");
        var exec = Run(preview.Snapshot, preview.Plan, progress);
        ActivityLog.Write("apply", $"{exec.Status} after {Plural.Of(exec.StepsApplied, "step")}{(exec.Error is null ? "" : ": " + exec.Error)}");
        return new ApplyResult(preview, exec, exec.Status == OperationStatus.Verified ? "deployed" : exec.Error ?? exec.Status.ToString());
    }

    internal ExecutionResult Run(DeploymentSnapshot snapshot, Plan plan, IProgress<DeployProgress>? progress = null, string? recoveringId = null)
    {
        SaveAside(plan);
        var opId = "op-" + Guid.NewGuid().ToString("N");
        var fpBefore = _env.Fingerprint(GameRoot);
        var steps = plan.Steps.Select(s => new StepRecord(opId, s,
            s.Kind is StepKind.Add or StepKind.Replace ? DeploymentExecutor.TempPathFor(GamePath.Parse(s.Path).ToOsPath(GameRoot), opId, s.Index) : null,
            StepState.Planned, null)).ToList();
        // Never retire the previous journal without a durable successor to retry after an interruption.
        Store.InTransaction(() =>
        {
            Store.CreateOperation(new OperationRecord(opId, DateTimeOffset.UtcNow, OperationStatus.Planned, snapshot.ProfileId, snapshot.ProfileRevision,
                Json.Serialize(snapshot), Store.GetLastGeneration()?.Id, fpBefore is null ? null : Json.Serialize(fpBefore), null), steps);
            if (recoveringId is not null) Store.SetOperationStatus(recoveringId, OperationStatus.Recovered);
        });
        // Asked before every step, answered at most four times a second: listing the processes of the machine and
        // reading the version of the executable for each of thousands of files costs more than writing them.
        var clock = Stopwatch.StartNew();
        long nextCheck = 0;
        var executor = new DeploymentExecutor(Store, Library, GameRoot, _fs, () =>
        {
            if (clock.ElapsedMilliseconds < nextCheck) return null;
            nextCheck = clock.ElapsedMilliseconds + 250;
            if (_env.IsGameRunning()) return I18n.Text("the game was started during deployment");
            var fp = _env.Fingerprint(GameRoot);
            if (fp != fpBefore) return I18n.Text("the game files changed during deployment");
            return null;
        });
        return executor.Execute(opId, progress);
    }

    /// <summary>
    /// Files a mod changed itself (settings, databases) that the plan is about to remove or replace: a copy goes to
    /// Removed as "Changed files of X" first, so nothing the mod saved is lost. The files stay in place for the plan.
    /// </summary>
    private void SaveAside(Plan plan)
    {
        var steps = plan.Steps.Where(s => s.SaveAside).ToList();
        if (steps.Count == 0) return;
        var ledger = Store.GetLedger();
        var names = Store.GetPackages().ToDictionary(p => p.PackageId, p => p.ModName);
        foreach (var g in steps.GroupBy(s => ledger.TryGetValue(GamePath.Parse(s.Path).Key, out var le) ? le.Owner : s.Owner ?? "?"))
        {
            var paths = g.Select(s => GamePath.Parse(s.Path)).ToList();
            var r = _ctx.Removed.Remove(GameRoot, paths, I18n.Format($"Changed files of {names.GetValueOrDefault(g.Key, g.Key)}"), keepInGame: true);
            if (r.Skipped.Count > 0) throw new InvalidOperationException(I18n.Format($"{r.Skipped[0]} could not be saved to the library; nothing was changed"));
            ActivityLog.Write("removed", $"changed files of {names.GetValueOrDefault(g.Key, g.Key)}: saved {Plural.Of(r.Moved, "file")} to the library (batch {r.BatchId ?? "-"})\n" + string.Join("\n", paths.Select(p => p.Value)));
        }
    }

    public OperationRecord? PendingRecovery => Store.GetUnfinishedOperation();

    public (RecoveryOutcome Outcome, ApplyResult Followup) Recover(RecoveryChoice choice, IProgress<DeployProgress>? progress = null)
    {
        using var _ = InstallLock.Acquire(Library, GameRoot);
        var op = Store.GetUnfinishedOperation() ?? throw new InvalidOperationException(I18n.Text("nothing to recover"));
        if (_env.IsGameRunning())
            return (new RecoveryOutcome(op.Id, [], []), new ApplyResult(null, null, I18n.Text("Close Cyberpunk 2077 and try recovery again.")));
        var executor = new DeploymentExecutor(Store, Library, GameRoot, _fs);
        var outcome = executor.Recover(op.Id, awaitFollowup: true);
        _ctx.Hashes.Clear();

        DeploymentSnapshot target;
        if (choice == RecoveryChoice.Finish) target = Json.Deserialize<DeploymentSnapshot>(op.TargetSnapshotJson);
        else
        {
            var prev = op.PreviousGenerationId is null ? null : Store.GetGeneration(op.PreviousGenerationId);
            target = prev is null
                ? SnapshotBuilder.Build(new SnapshotInputs(ProfileState.CreateModsOff(), new Dictionary<string, PackageManifest>(), new HashSet<string>(),
                    new Dictionary<string, string>(), []), "snap-" + Guid.NewGuid().ToString("N")[..12])
                : Json.Deserialize<DeploymentSnapshot>(prev.SnapshotJson);
        }
        var scan = _ctx.Scanner.Scan();
        var preview = MakePreview(target with { Id = "snap-" + Guid.NewGuid().ToString("N")[..12] }, scan, null, recoveringId: op.Id);
        if (!preview.CanApply)
        {
            var reasons = preview.Plan.Blockers.Concat(preview.EnvironmentIssues.Where(i => i.Severity == Severity.Blocking)).ToList();
            var alternative = choice == RecoveryChoice.Finish ? I18n.Text("RETURN TO PREVIOUS") : I18n.Text("FINISH");
            return (outcome, new ApplyResult(preview, null,
                I18n.Format($"Recovery is still pending. Fix the problem and retry, or try {alternative}. ") +
                string.Join(" · ", reasons.Take(3).Select(i => i.Message)) + (reasons.Count > 3 ? I18n.Format($" (+{reasons.Count - 3} more)") : "")));
        }
        var exec = Run(preview.Snapshot, preview.Plan, progress, recoveringId: op.Id);
        return (outcome, new ApplyResult(preview, exec, exec.Status == OperationStatus.Verified ? "recovered" : exec.Error ?? exec.Status.ToString()));
    }

    public const string RedModTool = "tools/redmod/bin/redMod.exe";

    public const string RedModLog = "tools/redmod/bin/REDmodLog.txt";

    private const string RedModSignatureKey = "redmod.signature";

    /// <summary>REDmods in the game (folders under mods/ written by AFTERLIFE), in the profile's load order: first wins.</summary>
    public IReadOnlyList<string> DeployedRedMods()
    {
        var ledger = Store.GetLedger().Values.Where(l => l.Path.StartsWith("mods/", StringComparison.OrdinalIgnoreCase)).ToList();
        if (ledger.Count == 0) return [];
        var byOwner = ledger.GroupBy(l => l.Owner).ToDictionary(g => g.Key, g => g.Select(l => l.Path.Split('/')[1]).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
        var order = SelectedProfile.Entries.Select(e => e.PackageId).Concat(byOwner.Keys).Distinct().ToList();
        return order.Where(byOwner.ContainsKey).SelectMany(id => byOwner[id]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// REDmods only work after redMod.exe compiled them and the game starts with -modded. Runs the deploy when
    /// The REDmods or their files changed since the last successful run (like Vortex does on launch).
    /// </summary>
    public RedModResult DeployRedMods(bool force = false)
    {
        var mods = DeployedRedMods();
        if (mods.Count == 0) return new RedModResult(RedModOutcome.NoRedMods, mods, I18n.Text("no REDmods in the game"));
        var tool = GamePath.Parse(RedModTool).ToOsPath(GameRoot);
        if (!_fs.FileExists(tool))
            return new RedModResult(RedModOutcome.ToolMissing, mods,
                I18n.Text("REDmod is not installed: add the free REDmod DLC (Steam: DLC page, GOG: Galaxy → Manage installation, Epic: add-ons). The game starts without the REDmods."));
        var ledger = Store.GetLedger().Values.Where(l => l.Path.StartsWith("mods/", StringComparison.OrdinalIgnoreCase)).OrderBy(l => l.Path, StringComparer.OrdinalIgnoreCase);
        var signature = ContentHash.Of(string.Join("\n", mods) + "|" + string.Join("\n", ledger.Select(l => l.Path + ":" + l.Hash)) + "|" + (_env.Fingerprint(GameRoot)?.FileVersion ?? ""));
        var cache = GamePath.Parse("r6/cache/modded").ToOsPath(GameRoot);
        if (!force && Store.GetMeta(RedModSignatureKey) == signature && Directory.Exists(cache))
            return new RedModResult(RedModOutcome.UpToDate, mods, I18n.Text("REDmods already deployed"));
        Directory.CreateDirectory(Library.Staging);
        var list = Path.Combine(Library.Staging, "redmod-load-order.txt");
        File.WriteAllLines(list, mods);
        var code = _env.RunTool(tool, ["deploy", "-reportProgress", $"-root={Path.GetFullPath(GameRoot)}", $"-modlist={list}"],
            Path.GetDirectoryName(tool)!, TimeSpan.FromMinutes(15));
        _ctx.Scanner.InvalidateScan(); // redMod.exe writes r6/cache/modded
        if (code == 0)
        {
            Store.SetMeta(RedModSignatureKey, signature);
            return new RedModResult(RedModOutcome.Deployed, mods, I18n.Format($"REDmod deployed {Plural.Of(mods.Count, "mod")}"));
        }
        Store.SetMeta(RedModSignatureKey, "");
        var logPath = GamePath.Parse(RedModLog).ToOsPath(GameRoot);
        string tail = "";
        try { if (File.Exists(logPath)) tail = string.Join(" ", File.ReadLines(logPath).TakeLast(3)); } catch (IOException) { }
        return new RedModResult(RedModOutcome.Failed, mods,
            (code is null ? I18n.Text("REDmod did not finish in 15 minutes") : I18n.Format($"REDmod failed (exit code {code})")) + (tail.Length == 0 ? "" : ": " + tail));
    }

    public Process LaunchGame(string arguments = "--launcher-skip", bool allowChangedBuild = false)
    {
        var issues = EnvironmentIssues();
        if (issues.Any(i => i.Severity == Severity.Blocking)) throw new InvalidOperationException(string.Join("; ", issues.Select(i => i.Message)));
        if (!allowChangedBuild && issues.Any(i => i.Kind == IssueKind.BuildChanged))
            throw new InvalidOperationException(I18n.Text("the game was updated; review and acknowledge the build before a modded launch"));
        var last = Store.GetLastGeneration();
        if (last is null || last.ProfileId != SelectedProfile.Id)
            throw new InvalidOperationException(I18n.Text("the selected profile is not deployed yet"));
        var exe = GamePath.Parse(WindowsGameEnvironment.ExeRelativePath).ToOsPath(GameRoot);
        _ctx.Scanner.InvalidateScan(); // the game and its mods write settings, logs and caches while it runs
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! };
        foreach (var a in arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries)) psi.ArgumentList.Add(a);
        return Process.Start(psi) ?? throw new InvalidOperationException(I18n.Text("could not start the game"));
    }

    public StatusReport Status()
    {
        var changed = BuildChanged(out var fp);
        return new StatusReport(GameRoot, SelectedProfile, Store.GetLastGeneration(), Store.GetUnfinishedOperation(), fp, changed,
            Store.GetLedger().Count, Store.GetPackages().Count);
    }
}
