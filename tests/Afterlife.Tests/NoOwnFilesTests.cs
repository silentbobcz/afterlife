using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>
/// A switched-on mod whose every file comes from another mod, or that has no files, has nothing to apply: it must not
/// wait for APPLY in the list, before or after an apply.
/// </summary>
public class NoOwnFilesTests
{
    private const string Shared = "archive/pc/mod/shared.archive";
    private const string Extra = "archive/pc/mod/extra.archive";

    private static ModOverview Row(InstallOverview o, PackageManifest p) => o.Mods.Single(m => m.Package.PackageId == p.PackageId);

    private static void Choose(TestEnv t, string path, PackageManifest winner) =>
        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(path).Key, winner.PackageId));

    private static void AssertNothingToApply(ModOverview m)
    {
        Assert.Equal(ModState.NoOwnFiles, m.State);
        Assert.Equal(Tone.Neutral, m.Tone);
        Assert.Equal("– NO FILES OF ITS OWN", m.StateLabel);
        var facets = ModFilter.Facets(m, ModBlock.Mods, []);
        Assert.Contains(ModFilter.On, facets);
        Assert.DoesNotContain(ModFilter.Pending, facets);
        Assert.Equal(4, ModSort.StateRank(m)); // with the mods that are on
    }

    /// <summary>A is in the game, B brings another version of its only file, and A was kept.</summary>
    private static (PackageManifest A, PackageManifest B) KeptAgainstB(TestEnv t)
    {
        var a = t.ImportZip("A", (Shared, "from A"));
        var b = t.ImportZip("B", (Shared, "from B"));
        t.C.SetEnabled(a.PackageId, true);
        t.ApplyOk();
        t.C.SetEnabled(b.PackageId, true);
        Assert.Equal(ModState.Conflict, Row(OverviewBuilder.Build(t.C), b).State);
        Choose(t, Shared, a);
        return (a, b);
    }

    [Fact]
    public void Keep_this_mod_leaves_the_other_mod_with_nothing_to_apply()
    {
        using var t = new TestEnv();
        var (a, b) = KeptAgainstB(t);

        var o = OverviewBuilder.Build(t.C);
        AssertNothingToApply(Row(o, b));
        Assert.Contains("comes from A ", Row(o, b).Explanation);
        Assert.Equal(ModState.Deployed, Row(o, a).State);
        Assert.Equal(0, o.PendingChanges);
        Assert.Equal("Game matches this profile", o.ChangesSummary);
    }

    [Fact]
    public void The_state_is_the_same_after_an_apply_and_switching_the_mod_off_leaves_nothing_pending()
    {
        using var t = new TestEnv();
        var (a, b) = KeptAgainstB(t);
        var c = t.ImportZip("C", (Extra, "from C"));
        t.C.SetEnabled(c.PackageId, true);
        // a normal new mod still waits for APPLY
        Assert.Equal(ModState.PendingAdd, Row(OverviewBuilder.Build(t.C), c).State);
        t.ApplyOk();

        // the apply counts B as included, yet nothing in the game is its file
        var o = OverviewBuilder.Build(t.C);
        AssertNothingToApply(Row(o, b));
        Assert.Equal(ModState.Deployed, Row(o, c).State);
        Assert.Contains("no files of its own", ModListExport.Rows(o, ExportScope.SelectedAfterApply, false).Single(r => r.Name == "B").State);

        t.C.SetEnabled(b.PackageId, false);
        o = OverviewBuilder.Build(t.C);
        Assert.Equal(ModState.Off, Row(o, b).State);
        Assert.Equal(0, o.PendingChanges);

        t.C.SetEnabled(b.PackageId, true);
        t.C.SelectProfile(ProfileState.ModsOffId);
        o = OverviewBuilder.Build(t.C);
        Assert.Equal(ModState.PendingRemoval, Row(o, a).State);
        Assert.Equal(ModState.Off, Row(o, b).State);
        Assert.Equal(2, o.PendingChanges);
    }

    [Fact]
    public void A_mod_with_one_more_file_of_its_own_waits_for_apply_and_gets_deployed()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (Shared, "from A"));
        var b = t.ImportZip("B", (Shared, "from B"), (Extra, "from B"));
        t.C.SetEnabled(a.PackageId, true);
        t.ApplyOk();
        t.C.SetEnabled(b.PackageId, true);
        Choose(t, Shared, a);

        var o = OverviewBuilder.Build(t.C);
        Assert.Equal(ModState.PendingAdd, Row(o, b).State);
        Assert.Equal(1, o.PendingChanges);

        t.ApplyOk();
        Assert.Equal(ModState.Deployed, Row(OverviewBuilder.Build(t.C), b).State);
        Assert.Equal("from A", t.Read(Shared));
        Assert.Equal("from B", t.Read(Extra));
    }

    [Fact]
    public void A_mod_identical_with_one_in_the_game_has_nothing_to_apply_until_it_takes_the_file_over()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (Shared, "same"), (Extra, "from A"));
        var b = t.ImportZip("B", (Shared, "same"));
        t.C.SetEnabled(a.PackageId, true);
        t.ApplyOk();
        t.C.SetEnabled(b.PackageId, true);

        var o = OverviewBuilder.Build(t.C);
        AssertNothingToApply(Row(o, b));
        Assert.Equal(0, o.PendingChanges);

        // without A the file becomes B's: now APPLY has something to do for it
        t.C.SetEnabled(a.PackageId, false);
        o = OverviewBuilder.Build(t.C);
        Assert.Equal(ModState.PendingAdd, Row(o, b).State);
        Assert.Equal(ModState.PendingRemoval, Row(o, a).State);
        t.ApplyOk();
        o = OverviewBuilder.Build(t.C);
        Assert.Equal(ModState.Deployed, Row(o, b).State);
        Assert.Equal(ModState.Off, Row(o, a).State);
        Assert.Equal("same", t.Read(Shared));
    }

    [Fact]
    public void A_deployed_mod_that_loses_every_file_keeps_its_state_until_apply()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (Shared, "from A"));
        var b = t.ImportZip("B", (Shared, "from B"));
        t.C.SetEnabled(a.PackageId, true);
        t.ApplyOk();
        t.C.SetEnabled(b.PackageId, true);
        Choose(t, Shared, b);

        // the game still has the file of A
        var o = OverviewBuilder.Build(t.C);
        Assert.Equal(ModState.Deployed, Row(o, a).State);
        Assert.Equal(ModState.PendingAdd, Row(o, b).State);
        Assert.Equal(1, o.PendingChanges);

        t.ApplyOk();
        o = OverviewBuilder.Build(t.C);
        AssertNothingToApply(Row(o, a));
        Assert.Contains("comes from B ", Row(o, a).Explanation);
        Assert.Equal(ModState.Deployed, Row(o, b).State);

        // chosen again, it has something to apply again
        Choose(t, Shared, a);
        o = OverviewBuilder.Build(t.C);
        Assert.Equal(ModState.PendingUpdate, Row(o, a).State);
        Assert.Equal(1, o.PendingChanges);
    }

    [Fact]
    public void A_mod_whose_only_file_is_in_the_game_as_captured_edits_is_still_deployed()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (Shared, "from A"));
        t.C.SetEnabled(a.PackageId, true);
        t.ApplyOk();
        t.Write(Shared, "user edit");
        var layer = t.C.CaptureChanges([Shared]);
        t.ApplyOk();

        // the ledger names the captured edits as the owner of the file, yet the mod is what is in the game
        Assert.Equal(layer.PackageId, t.C.Store.GetLedger()[GamePath.Parse(Shared).Key].Owner);
        var o = OverviewBuilder.Build(t.C);
        Assert.Equal(ModState.Deployed, Row(o, a).State);
        Assert.Equal(0, o.PendingChanges);
    }

    [Fact]
    public void A_mod_without_files_says_so()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (Shared, "from A"));
        var empty = a with { PackageId = "pkg-empty", ModId = "mod-empty", ModName = "Empty", Files = [] };
        t.C.Store.AddPackage(empty);
        t.C.SetEnabled(empty.PackageId, true);

        var o = OverviewBuilder.Build(t.C);
        AssertNothingToApply(Row(o, empty));
        Assert.Equal("This mod has no files, so there is nothing to put into the game.", Row(o, empty).Explanation);
        Assert.Equal(0, o.PendingChanges);
    }
}
