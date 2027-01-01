using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class DepotTests
{
    [Theory]
    [InlineData("original")]
    [InlineData("A")]
    public void Loose_resource_requires_explicit_backup_even_when_identical(string original)
    {
        using var t = new TestEnv();
        const string target = "r6/depot/base/levels/demo.streamingsector";
        const string other = "r6/depot/base/levels/untouched.mesh";
        t.Write(target, original);
        t.Write(other, "unrelated");
        var before = t.Tree();
        Assert.Contains(t.C.Scan().Detected, g => g.Files.Any(f => f.Path == target));
        var a = t.ImportZip("First", (target, "A"));
        var b = t.ImportZip("Second", (target, "B"));
        t.C.UpdateSelected(p => p.WithEntry(a.PackageId, true).WithEntry(b.PackageId, true));
        var o = OverviewBuilder.Build(t.C);
        Assert.Contains(o.Mods, m => m.Conflicts.Any(f => f.Path == target));
        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(target).Key, a.PackageId));
        Assert.Contains(t.C.Preview().Plan.Blockers, x => x.Kind == IssueKind.ForeignFileAtTarget && x.Path == target);
        Assert.Equal(before, t.Tree());
        var moved = t.C.MoveAsideFor(a.PackageId);
        Assert.Equal(1, moved.Moved);
        t.ApplyOk();
        Assert.Equal("A", t.Read(target));
        Assert.Contains(t.C.Scan().Unmanaged, f => f.Path == other);
        t.C.UpdateSelected(p => p.WithEntry(a.PackageId, false).WithEntry(b.PackageId, false));
        t.ApplyOk();
        Assert.Null(t.Read(target));
        Assert.Equal(1, t.C.RestoreRemoved(moved.BatchId!).Moved);
        Assert.Equal(before, t.Tree());
    }
}
