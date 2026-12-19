using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class DeploymentIntegrityTests
{
    private const string A = "archive/pc/mod/a.archive";
    private const string B = "archive/pc/mod/b.archive";
    private const string List = "archive/pc/mod/modlist.txt";

    [Fact]
    public void Membership_is_recorded_even_when_only_the_winning_mod_provides_a_file()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("Winner", (A, "a"));
        var b = t.ImportZip("Other", (A, "b"));
        t.C.SetEnabled(a.PackageId, true);
        t.ApplyOk();
        t.C.SetEnabled(b.PackageId, true);
        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(A).Key, a.PackageId));
        var before = OverviewBuilder.Build(t.C);
        Assert.True(before.MembershipChanged);
        Assert.False(before.CanLaunch);
        Assert.Equal(0, before.PendingChanges);
        var applied = t.ApplyOk();
        Assert.Equal(0, applied.Execution!.StepsApplied);
        var after = OverviewBuilder.Build(t.C);
        Assert.False(after.MembershipChanged);
        Assert.True(after.CanLaunch);
        Assert.Contains(b.PackageId, Json.Deserialize<DeploymentSnapshot>(after.Status.LastGeneration!.SnapshotJson).IncludedPackages);
        Assert.Null(t.ApplyOk().Execution);
        Assert.Equal("a", t.Read(A));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Restored_original_is_released_even_after_a_crash(bool missing, bool crash)
    {
        using var t = new TestEnv();
        t.Write(List, "original.archive\n");
        t.Write("archive/pc/mod/original.archive", "mine");
        var p = t.ImportZip("A", (A, "new"));
        t.C.UpdateSelected(s => s.WithEntry(p.PackageId, true).WithArchiveOrder(new ArchiveOrderSettings(true, [], true, true)));
        t.ApplyOk();
        t.C.SelectProfile(ProfileState.ModsOffId);
        if (missing) File.Delete(t.GameFile(List));
        if (crash)
        {
            t.Fs.BeforeMutation = (op, path) =>
            {
                if (path != t.GameFile(List) || op is not ("move" or "replace")) return;
                t.Fs.CrashAt = t.Fs.MutationCount;
                t.Fs.Timing = CrashTiming.After;
            };
            Assert.Throws<SimulatedCrashException>(() => t.C.Apply());
            t.Restart();
            Assert.True(t.C.Recover(RecoveryChoice.Finish).Followup.Succeeded);
        }
        else t.ApplyOk();

        t.Restart();
        Assert.Null(t.C.Store.GetBaseline(List));
        Assert.DoesNotContain(GamePath.Parse(List).Key, t.C.Store.GetLedger().Keys);
        Assert.True(t.C.Preview().Plan.IsNoop);
        t.ApplyOk();
        Assert.Equal("original.archive\n", t.Read(List));
        Assert.Null(t.Read(A));
    }

    [Fact]
    public void Older_restored_original_still_in_the_ledger_is_not_deleted()
    {
        using var t = new TestEnv();
        t.Write(List, "original");
        var meta = t.Fs.GetMeta(t.GameFile(List))!;
        t.C.Store.UpsertLedger(new LedgerEntry(List, ArtifactKind.Modlist, "afterlife",
            t.Fs.Hash(t.GameFile(List)), meta.Size, meta.MTimeTicks));
        t.ApplyOk();
        Assert.Equal("original", t.Read(List));
        Assert.True(t.C.Preview().Plan.IsNoop);
        Assert.Empty(t.C.Store.GetLedger());
    }

    [Fact]
    public void A_blocked_finish_keeps_return_available_across_restarts()
    {
        using var t = new TestEnv();
        var p = t.ImportZip("Second", (A, "a"), (B, "b"));
        t.C.SetEnabled(p.PackageId, true);
        t.Fs.BeforeMutation = (op, path) =>
        {
            if (op == "copy" && path.Contains("b.archive.afl-")) throw new IOException("locked");
        };
        Assert.False(t.C.Apply().Succeeded);
        var operation = t.C.PendingRecovery!.Id;
        Assert.Equal("a", t.Read(A));
        t.Restart();
        t.Env.Running = true;
        Assert.False(t.C.Recover(RecoveryChoice.Finish).Followup.Succeeded);
        t.Env.Running = false;
        var source = t.C.Library.PackageFile(p.PackageId, B);
        t.Fs.Delete(source);
        var blocked = t.C.Recover(RecoveryChoice.Finish).Followup;
        Assert.False(blocked.Succeeded);
        Assert.Contains("Second", blocked.Message);
        Assert.Contains(B, blocked.Message);
        Assert.Contains("RETURN TO PREVIOUS", blocked.Message);
        Assert.Equal(operation, t.C.PendingRecovery!.Id);
        t.Write(B, "foreign");
        Assert.False(t.C.Recover(RecoveryChoice.Finish).Followup.Succeeded);
        t.Restart();
        Assert.Equal(operation, t.C.PendingRecovery!.Id);
        Assert.True(t.C.Recover(RecoveryChoice.ReturnToPreviousGeneration).Followup.Succeeded);
        Assert.Null(t.Read(A));
        Assert.Equal("foreign", t.Read(B));
        Assert.Null(t.C.PendingRecovery);
    }

    [Fact]
    public void Unsupported_paths_are_reported_separately_and_cannot_stop_a_scan()
    {
        using var t = new TestEnv();
        string LongPath(int length) => A.Insert(A.Length - 8, new string('x', length - A.Length));
        t.Write(A, "normal");
        foreach (var size in new[] { 199, 200, 201 }) t.Write(LongPath(size), "manual");
        foreach (var scan in new[] { t.C.Scan(), t.C.CachedScan() })
        {
            Assert.Equal(3, scan.UnmanagedArchiveNames.Count);
            Assert.Contains(scan.Unmanaged, x => x.Path == LongPath(200));
            var skipped = Assert.Single(scan.Detected, d => !d.Removable);
            Assert.Equal(LongPath(201), Assert.Single(skipped.Files).Path);
        }
        t.C.RemoveUnmanaged([A], "normal");
        Assert.Null(t.Read(A));
        Assert.Equal("manual", t.Read(LongPath(201)));
    }
}
