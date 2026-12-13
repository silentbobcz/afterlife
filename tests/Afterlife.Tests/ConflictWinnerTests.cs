using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>
/// The winner the conflict overview reports against what really goes into the game: a chosen mod while another mod
/// is in the game for the path, and KEEP THIS MOD for the mod that is already there. Each case with a loose file and
/// with an <c>.archive</c> of the same name in both mods.
/// </summary>
public class ConflictWinnerTests
{
    private static void Enable(TestEnv t, params PackageManifest[] mods) =>
        t.C.UpdateSelected(p => mods.Aggregate(p, (acc, m) => acc.WithEntry(m.PackageId, true).WithOverride(m.PackageId, Capabilities.Redscript)));

    private static ModOverview Mod(TestEnv t, PackageManifest p) => OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == p.PackageId);

    private static List<string> Files(TestEnv t) =>
        t.C.Preview().Snapshot.Files.Select(f => $"{f.Path}|{f.Hash}|{f.OwnerPackageId}").Order(StringComparer.Ordinal).ToList();

    [Theory]
    [InlineData("r6/scripts/ncneon/shared.reds")]
    [InlineData("archive/pc/mod/shared.archive")]
    public void Three_mods_on_one_path_the_chosen_one_wins_and_has_no_button(string path)
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (path, "from A"));
        var b = t.ImportZip("B", (path, "from B"));
        var c = t.ImportZip("C", (path, "from C"));
        Enable(t, a);
        t.ApplyOk();
        Enable(t, b, c);
        Assert.Equal(ModState.Conflict, Mod(t, b).State);
        Assert.Equal(ModState.Conflict, Mod(t, c).State);

        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(path).Key, b.PackageId));

        var mine = Assert.Single(Mod(t, b).Conflicts);
        Assert.True(mine.ThisModWins);
        Assert.False(mine.WinnerHeldBack);
        Assert.False(ConflictGrouping.CanKeep(mine));
        foreach (var other in new[] { a, c })
        {
            var mod = Mod(t, other);
            Assert.NotEqual(ModState.Conflict, mod.State);
            var row = Assert.Single(mod.Conflicts);
            Assert.Equal(b.PackageId, row.WinnerId);
            Assert.False(row.ThisModWins);
            Assert.False(row.WinnerHeldBack);
        }
        Assert.NotEqual(ModState.Conflict, Mod(t, b).State);

        t.ApplyOk();
        Assert.Equal("from B", t.Read(path));
    }

    [Theory]
    [InlineData("r6/scripts/ncneon/one.reds", "r6/scripts/ncneon/two.reds")]
    [InlineData("archive/pc/mod/one.archive", "archive/pc/mod/two.archive")]
    public void A_chosen_mod_held_back_by_a_third_mod_is_chosen_not_a_loser_with_a_button(string one, string two)
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (one, "from A"));
        var b = t.ImportZip("B", (one, "from B"), (two, "from B"));
        var c = t.ImportZip("C", (two, "from C"));
        Enable(t, a);
        t.ApplyOk();
        Enable(t, b, c);
        ConflictInfo At(ModOverview m, string path) => m.Conflicts.Single(x => x.Path == path);

        // B is chosen for the path A has in the game, but its conflict with C is open: B stays out, the game keeps A's file
        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(one).Key, b.PackageId));
        var chosen = Mod(t, b);
        Assert.Equal(ModState.Conflict, chosen.State);
        var mine = At(chosen, one);
        Assert.True(mine.ThisModWins);
        Assert.Equal(b.PackageId, mine.WinnerId);
        Assert.True(mine.WinnerHeldBack);
        Assert.False(mine.Undecided);
        Assert.Equal(a.ModName, mine.NowFrom);
        Assert.False(ConflictGrouping.CanKeep(mine));
        var groups = ConflictGrouping.Group(chosen.Conflicts);
        Assert.Equal([ConflictGroupKind.HeldBack, ConflictGroupKind.ThisMod], groups.Select(g => g.Kind));
        Assert.Equal([two], ConflictGrouping.LosingPaths(groups));
        Assert.Equal($"this mod is chosen · in the game once its other conflicts are decided · until then from {a.ModName}",
            ConflictGrouping.RowDetail(mine, groups[1], b.ModName));
        Assert.Equal($"Winner chosen. {b.ModName} is still held back: 1 more file has no winner yet. Press USE THIS MOD on that file.",
            ConflictGrouping.WinnerChosenStatus(b.ModName, chosen.Conflicts, ModFilter.NeedsConflict(chosen)));

        // A sees the same choice, is not in conflict, and can take the path back
        var deployed = Mod(t, a);
        Assert.NotEqual(ModState.Conflict, deployed.State);
        var theirs = Assert.Single(deployed.Conflicts);
        Assert.Equal(b.PackageId, theirs.WinnerId);
        Assert.False(theirs.ThisModWins);
        Assert.True(theirs.WinnerHeldBack);
        Assert.Equal(a.ModName, theirs.NowFrom);
        Assert.Equal($"{b.ModName} is chosen · in the game once its other conflicts are decided · until then from this mod",
            ConflictGrouping.RowDetail(theirs, Assert.Single(ConflictGrouping.Group(deployed.Conflicts)), a.ModName));
        Assert.Equal(a.PackageId, Assert.Single(t.C.Preview().Snapshot.Files).OwnerPackageId);
        t.ApplyOk();
        Assert.Equal("from A", t.Read(one));
        Assert.Null(t.Read(two));

        // the open conflict decided: nothing waits any more, and APPLY puts B's files into the game
        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(two).Key, b.PackageId));
        var after = Mod(t, b);
        Assert.NotEqual(ModState.Conflict, after.State);
        Assert.All(after.Conflicts, x => { Assert.True(x.ThisModWins); Assert.False(x.WinnerHeldBack); Assert.Null(x.NowFrom); });
        Assert.NotEqual(ModState.Conflict, Mod(t, c).State);
        t.ApplyOk();
        Assert.Equal("from B", t.Read(one));
        Assert.Equal("from B", t.Read(two));
    }

    [Theory]
    [InlineData("r6/scripts/ncneon/shared.reds")]
    [InlineData("archive/pc/mod/shared.archive")]
    public void Keep_this_mod_on_the_deployed_mod_ends_the_conflict_and_changes_no_file(string path)
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (path, "from A"));
        var b = t.ImportZip("B", (path, "from B"));
        Enable(t, a);
        t.ApplyOk();
        Enable(t, b);

        // the newcomer waits; the deployed mod has the file only because it was there first
        Assert.Equal(ModState.Conflict, Mod(t, b).State);
        var before = Mod(t, a);
        Assert.NotEqual(ModState.Conflict, before.State);
        var row = Assert.Single(before.Conflicts);
        Assert.True(row.ThisModWins);
        Assert.True(row.Undecided);
        Assert.True(ConflictGrouping.CanKeep(row));
        var group = Assert.Single(ConflictGrouping.Group(before.Conflicts));
        Assert.Equal([path], group.Keepable.Select(f => f.Path));
        // the newcomer's own row is USE THIS MOD, never KEEP
        Assert.False(ConflictGrouping.CanKeep(Assert.Single(Mod(t, b).Conflicts)));
        var files = Files(t);

        // what KEEP THIS MOD does: the deployed mod becomes the chosen winner of the path
        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(path).Key, a.PackageId));

        var kept = Mod(t, a);
        Assert.NotEqual(ModState.Conflict, kept.State);
        Assert.NotEqual(ModState.Conflict, Mod(t, b).State);
        var mine = Assert.Single(kept.Conflicts);
        Assert.True(mine.ThisModWins);
        Assert.False(mine.Undecided);
        Assert.False(mine.WinnerHeldBack);
        Assert.False(ConflictGrouping.CanKeep(mine));
        var theirs = Assert.Single(Mod(t, b).Conflicts);
        Assert.Equal(a.PackageId, theirs.WinnerId);
        Assert.False(theirs.Undecided);
        Assert.Equal(files, Files(t));
        Assert.Empty(t.C.Preview().Snapshot.ExcludedPackages);

        t.ApplyOk();
        Assert.Equal("from A", t.Read(path));
        Assert.NotEqual(ModState.Conflict, Mod(t, b).State);
    }
}
