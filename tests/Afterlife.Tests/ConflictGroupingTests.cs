using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>
/// The Conflicts tab groups the files of the selected mod by the mod that wins them now: one WIN ALL per winner,
/// big groups folded, the files this mod wins last. Only the winner choice decides a file, never the load order.
/// </summary>
public class ConflictGroupingTests
{
    private const string Me = "Night City Neon";

    private static ConflictInfo Lost(string path, string? winnerId, string? winnerName, params string[] alsoIn)
    {
        var providers = new List<string> { Me };
        if (winnerName is not null) providers.Add(winnerName);
        providers.AddRange(alsoIn);
        return new ConflictInfo(path, winnerName, false, providers, winnerId);
    }

    private static ConflictInfo Won(string path, params string[] alsoIn) => new(path, Me, true, [Me, .. alsoIn], "me");

    private static string Archive(string name) => $"archive/pc/mod/{name}.archive";

    [Fact]
    public void Three_winners_form_three_groups_biggest_first_and_this_mod_last()
    {
        var conflicts = new List<ConflictInfo>
        {
            Lost("engine/config/platform/pc/lighting.ini", "blc", "Better Lighting Config"),
            Lost("engine/config/platform/pc/rendering.ini", "blc", "Better Lighting Config", "Ultra Plus"),
            Lost("engine/config/platform/pc/postfx.ini", "blc", "Better Lighting Config"),
            Lost(Archive("ultraplus_lights"), "up", "Ultra Plus"),
            Lost(Archive("ultraplus_emissive"), "up", "Ultra Plus"),
            Lost("r6/tweaks/UltraPlus/neon.yaml", "up", "Ultra Plus"),
            Lost("bin/x64/plugins/cyber_engine_tweaks/mods/UltraPlus/init.lua", "up", "Ultra Plus"),
            Lost(Archive("hd_a"), "hd", "HD Reworked Project"),
            Lost(Archive("hd_b"), "hd", "HD Reworked Project"),
            Lost(Archive("hd_c"), "hd", "HD Reworked Project"),
            Lost(Archive("hd_d"), "hd", "HD Reworked Project"),
            Lost(Archive("hd_e"), "hd", "HD Reworked Project"),
            Won(Archive("zz_ncneon_signs"), "HD Reworked Project"),
            Won("r6/tweaks/NCNeon/colors.yaml", "Ultra Plus"),
        };

        var groups = ConflictGrouping.Group(conflicts);

        Assert.Equal(["hd", "up", "blc", "me"], groups.Select(g => g.WinnerId));
        Assert.Equal([ConflictGroupKind.OtherMod, ConflictGroupKind.OtherMod, ConflictGroupKind.OtherMod, ConflictGroupKind.ThisMod], groups.Select(g => g.Kind));
        Assert.True(ConflictGrouping.ShowUseForAll(groups));
        Assert.Equal(12, ConflictGrouping.LosingPaths(groups).Count);
        Assert.Equal("USE THIS MOD FOR ALL 12 FILES", ConflictGrouping.UseForAllLabel(12));

        var hd = groups[0];
        Assert.Equal("HD Reworked Project wins 5 files", ConflictGrouping.Header(hd));
        Assert.Equal("only the winner choice decides · the load order does not", ConflictGrouping.Line(hd));
        Assert.Equal("WIN ALL 5 AGAINST HD REWORKED PROJECT", ConflictGrouping.WinAllLabel(hd));
        Assert.Equal($"{Me} now wins 5 files against HD Reworked Project. Apply to update the game.", ConflictGrouping.WinAllStatus(hd, Me));

        // WIN ALL takes exactly the files of its group
        var up = groups[1];
        Assert.Equal(conflicts.Where(c => c.WinnerId == "up").Select(c => c.Path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase), up.Paths);
        // .archive files or not: the line never sends the user to the load order
        Assert.Equal(ConflictGrouping.WinnerChoiceDecides, ConflictGrouping.Line(up));

        var blc = groups[2];
        Assert.Equal(ConflictGrouping.WinnerChoiceDecides, ConflictGrouping.Line(blc));
        Assert.True(blc.OffersWinAll);
        var rendering = blc.Files.Single(f => f.Path.EndsWith("rendering.ini"));
        Assert.Equal("now from Better Lighting Config · also in Ultra Plus", ConflictGrouping.RowDetail(rendering, blc, Me));
        Assert.Equal("now from Better Lighting Config", ConflictGrouping.RowDetail(blc.Files[0], blc, Me));

        var mine = groups[3];
        Assert.Equal("This mod wins 2 files", ConflictGrouping.Header(mine));
        Assert.Equal("nothing to do · click to see them", ConflictGrouping.Line(mine));
        Assert.False(mine.OffersWinAll);
        Assert.Equal(2, mine.Shown.Count);
        Assert.Equal("this mod wins · also in Ultra Plus", ConflictGrouping.RowDetail(mine.Files.Single(f => f.Path.EndsWith(".yaml")), mine, Me));
    }

    [Fact]
    public void Files_whose_providers_are_held_back_form_the_group_nobody()
    {
        var groups = ConflictGrouping.Group(
        [
            Lost("r6/scripts/NCNeon/Settings.reds", null, null, "Billboard Swap"),
            Lost("r6/scripts/NCNeon/Billboards.reds", null, null, "Billboard Swap"),
            Lost("r6/tweaks/UltraPlus/neon.yaml", "up", "Ultra Plus"),
        ]);

        Assert.Equal(2, groups.Count);
        var held = groups[0];
        Assert.Equal(ConflictGroupKind.HeldBack, held.Kind);
        Assert.Null(held.WinnerId);
        Assert.Equal(["r6/scripts/NCNeon/Billboards.reds", "r6/scripts/NCNeon/Settings.reds"], held.Paths);
        Assert.Equal("Nobody (held back) wins 2 files", ConflictGrouping.Header(held));
        Assert.Equal("the mods that provide them are held back", ConflictGrouping.Line(held));
        Assert.True(held.OffersUseForThese);
        Assert.False(held.OffersWinAll);
        Assert.Equal("USE THIS MOD FOR THESE 2 FILES", ConflictGrouping.WinAllLabel(held));
        Assert.Equal($"{Me} now wins 2 conflicting files. Apply to update the game.", ConflictGrouping.WinAllStatus(held, Me));
        Assert.Equal($"now from nobody (held back) · provided by {Me}, Billboard Swap", ConflictGrouping.RowDetail(held.Files[0], held, Me));

        var up = groups[1];
        Assert.Equal("Ultra Plus wins 1 file", ConflictGrouping.Header(up));
        Assert.Null(ConflictGrouping.Line(up));
        Assert.False(up.OffersWinAll);
        // more than one group: the button on top shows
        Assert.True(ConflictGrouping.ShowUseForAll(groups));
    }

    [Fact]
    public void One_mod_and_one_file_has_its_button_on_the_row_and_none_on_top()
    {
        var groups = ConflictGrouping.Group([Lost(Archive("hd_reworked_signs"), "hd", "HD Reworked Project")]);

        var g = Assert.Single(groups);
        Assert.Equal("HD Reworked Project wins 1 file", ConflictGrouping.Header(g));
        Assert.Null(ConflictGrouping.Line(g));
        Assert.False(g.OffersWinAll);
        Assert.False(ConflictGrouping.ShowUseForAll(groups));
        Assert.Empty(g.Folded);
    }

    [Fact]
    public void A_chosen_winner_that_is_still_held_back_is_called_chosen_not_now_from()
    {
        var mine = new ConflictInfo("r6/scripts/a.reds", Me, true, [Me, "Billboard Swap"], "me", WinnerHeldBack: true);
        var theirs = new ConflictInfo("r6/scripts/b.reds", "Billboard Swap", false, [Me, "Billboard Swap"], "bs", WinnerHeldBack: true);
        var groups = ConflictGrouping.Group([mine, theirs]);

        Assert.Equal([ConflictGroupKind.OtherMod, ConflictGroupKind.ThisMod], groups.Select(g => g.Kind));
        Assert.Equal("Billboard Swap is chosen · in the game once its other conflicts are decided", ConflictGrouping.RowDetail(theirs, groups[0], Me));
        Assert.Equal("this mod is chosen · in the game once its other conflicts are decided · also in Billboard Swap", ConflictGrouping.RowDetail(mine, groups[1], Me));
    }

    [Fact]
    public void A_chosen_winner_that_waits_names_the_mod_whose_file_the_game_has_until_then()
    {
        const string path = "r6/scripts/a.reds";
        // the tab of the chosen mod: its row is under "This mod", and no file of it waits for KEEP THIS MOD
        var mine = new ConflictInfo(path, Me, true, [Me, "Billboard Swap", "Ultra Plus"], "me", WinnerHeldBack: true, NowFrom: "Billboard Swap");
        var chosen = Assert.Single(ConflictGrouping.Group([mine]));
        Assert.Equal(ConflictGroupKind.ThisMod, chosen.Kind);
        Assert.Empty(chosen.Keepable);
        Assert.Equal("this mod is chosen · in the game once its other conflicts are decided · until then from Billboard Swap · also in Ultra Plus",
            ConflictGrouping.RowDetail(mine, chosen, Me));

        // the tab of the mod that is in the game meanwhile
        var theirs = new ConflictInfo(path, "Billboard Swap", false, [Me, "Billboard Swap"], "bs", WinnerHeldBack: true, NowFrom: Me);
        Assert.Equal("Billboard Swap is chosen · in the game once its other conflicts are decided · until then from this mod",
            ConflictGrouping.RowDetail(theirs, Assert.Single(ConflictGrouping.Group([theirs])), Me));

        // the tab of a third mod
        var third = new ConflictInfo(path, "Billboard Swap", false, [Me, "Billboard Swap", "Ultra Plus"], "bs", WinnerHeldBack: true, NowFrom: "Ultra Plus");
        Assert.Equal("Billboard Swap is chosen · in the game once its other conflicts are decided · until then from Ultra Plus",
            ConflictGrouping.RowDetail(third, Assert.Single(ConflictGrouping.Group([third])), Me));
    }

    [Fact]
    public void Files_this_mod_has_in_the_game_without_a_choice_offer_keep_this_mod()
    {
        ConflictInfo Unconfirmed(string path) => new(path, Me, true, [Me, "Billboard Swap"], "me", Undecided: true);
        var settled = Won("r6/tweaks/c.yaml", "Ultra Plus");
        var chosenWaiting = new ConflictInfo("r6/tweaks/d.yaml", Me, true, [Me, "Ultra Plus"], "me", WinnerHeldBack: true);

        var one = Assert.Single(ConflictGrouping.Group([Unconfirmed("r6/scripts/a.reds"), settled, chosenWaiting]));
        Assert.Equal(ConflictGroupKind.ThisMod, one.Kind);
        Assert.Equal(["r6/scripts/a.reds"], one.Keepable.Select(f => f.Path));
        // one file: the button on its row is enough
        Assert.False(one.OffersKeepAll);
        Assert.Equal("1 file in the game without a choice · another mod waits until you keep or replace it", ConflictGrouping.Line(one));
        Assert.True(ConflictGrouping.CanKeep(one.Keepable[0]));
        Assert.False(ConflictGrouping.CanKeep(settled));
        Assert.False(ConflictGrouping.CanKeep(chosenWaiting));
        // nothing here is lost to another mod, so the button on top stays away
        Assert.False(ConflictGrouping.ShowUseForAll([one]));

        var two = Assert.Single(ConflictGrouping.Group([Unconfirmed("r6/scripts/a.reds"), Unconfirmed(Archive("b")), settled]));
        Assert.True(two.OffersKeepAll);
        Assert.False(two.OffersWinAll);
        Assert.Equal("2 files in the game without a choice · another mod waits until you keep or replace them", ConflictGrouping.Line(two));
        Assert.Equal("KEEP THIS MOD FOR THESE 2 FILES", ConflictGrouping.KeepAllLabel(two.Keepable.Count));
        Assert.Equal($"{Me} keeps 2 files. If changes are ready, apply them; if not, there is nothing to apply.", ConflictGrouping.KeepStatus(2, Me));
        Assert.Equal($"{Me} keeps 1 file. If changes are ready, apply them; if not, there is nothing to apply.", ConflictGrouping.KeepStatus(1, Me));
        // true for a file that is in the game and for one that waits for APPLY
        Assert.StartsWith("This mod keeps this file: it stays in the game, or goes there with the next APPLY.", ConflictGrouping.KeepTip);
        Assert.StartsWith($"{Me} keeps 2 files: they stay in the game, or go there with the next APPLY. The other mods with these files", ConflictGrouping.KeepAllTip(2, Me));

        // a file another mod wins is never kept
        Assert.Empty(ConflictGrouping.Group([new ConflictInfo("a.ini", "X", false, [Me, "X"], "x", Undecided: true)])[0].Keepable);
    }

    [Fact]
    public void The_status_after_a_winner_choice_says_what_is_left()
    {
        ConflictInfo Open(string path) => new(path, null, false, [Me, "Billboard Swap"], Undecided: true);

        Assert.Equal("Winner chosen. Apply to update the game.", ConflictGrouping.WinnerChosenStatus(Me, [Won("a.ini", "X")], stillInConflict: false));
        // one file left: its own button is the only one
        Assert.Equal($"Winner chosen. {Me} is still held back: 1 more file has no winner yet. Press USE THIS MOD on that file.",
            ConflictGrouping.WinnerChosenStatus(Me, [Won("a.ini", "X"), Open("b.ini")], stillInConflict: true));
        // several left: the button on top takes them in one click, with the number it really shows
        Assert.Equal($"Winner chosen. {Me} is still held back: 2 more files have no winner yet. Press USE THIS MOD on each of them, or USE THIS MOD FOR ALL 3 FILES at the top of the tab.",
            ConflictGrouping.WinnerChosenStatus(Me, [Won("a.ini", "X"), Open("b.ini"), Open("c.ini"), Lost("d.ini", "x", "X")], stillInConflict: true));
        Assert.Equal($"{Me} is still held back by a conflict; see its Conflicts tab.", ConflictGrouping.StillUndecided(Me, [Won("a.ini", "X")]));
    }

    [Theory]
    [InlineData("r6/scripts/ncneon/one.reds", "r6/scripts/ncneon/two.reds")]
    [InlineData("archive/pc/mod/one.archive", "archive/pc/mod/two.archive")]
    public void A_winner_chosen_for_a_held_back_file_moves_it_out_of_the_held_back_group(string one, string two)
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (one, "from A"), (two, "from A"));
        var b = t.ImportZip("B", (one, "from B"), (two, "from B"));
        t.C.UpdateSelected(p => p.WithEntry(a.PackageId, true).WithEntry(b.PackageId, true)
            .WithOverride(a.PackageId, Capabilities.Redscript).WithOverride(b.PackageId, Capabilities.Redscript));
        ModOverview Mod(PackageManifest p) => OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == p.PackageId);
        ConflictInfo At(ModOverview m, string path) => m.Conflicts.Single(c => c.Path == path);

        // nothing chosen: both files held back, both mods in conflict
        var before = Mod(a);
        Assert.Equal(ModState.Conflict, before.State);
        Assert.All(before.Conflicts, c => { Assert.Null(c.WinnerId); Assert.True(c.Undecided); Assert.False(c.ThisModWins); });
        Assert.Equal(ConflictGroupKind.HeldBack, Assert.Single(ConflictGrouping.Group(before.Conflicts)).Kind);

        // USE THIS MOD on one row: that path is this mod's, the other is still held back, the mod is still in conflict
        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(one).Key, a.PackageId));
        var mid = Mod(a);
        Assert.Equal(ModState.Conflict, mid.State);
        Assert.True(At(mid, one).ThisModWins);
        Assert.Equal(a.PackageId, At(mid, one).WinnerId);
        Assert.True(At(mid, one).WinnerHeldBack);
        Assert.False(At(mid, one).Undecided);
        Assert.Null(At(mid, two).WinnerId);
        Assert.True(At(mid, two).Undecided);
        Assert.Equal([ConflictGroupKind.HeldBack, ConflictGroupKind.ThisMod], ConflictGrouping.Group(mid.Conflicts).Select(g => g.Kind));
        Assert.Equal($"Winner chosen. {a.ModName} is still held back: 1 more file has no winner yet. Press USE THIS MOD on that file.",
            ConflictGrouping.WinnerChosenStatus(a.ModName, mid.Conflicts, ModFilter.NeedsConflict(mid)));
        // the other mod sees the same choice
        var other = Mod(b);
        Assert.Equal(ModState.Conflict, other.State);
        Assert.Equal(a.PackageId, At(other, one).WinnerId);
        Assert.False(At(other, one).ThisModWins);
        Assert.Null(At(other, two).WinnerId);
        // nothing of it is in the game plan yet
        Assert.Empty(t.C.Preview().Snapshot.Files);

        // the second path: no conflict left on either mod, and the files really go into the game
        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(two).Key, a.PackageId));
        var after = Mod(a);
        Assert.NotEqual(ModState.Conflict, after.State);
        Assert.All(after.Conflicts, c => { Assert.True(c.ThisModWins); Assert.False(c.WinnerHeldBack); Assert.False(c.Undecided); });
        Assert.NotEqual(ModState.Conflict, Mod(b).State);
        Assert.All(Mod(b).Conflicts, c => Assert.Equal(a.PackageId, c.WinnerId));
        Assert.Equal("Winner chosen. Apply to update the game.", ConflictGrouping.WinnerChosenStatus(a.ModName, after.Conflicts, ModFilter.NeedsConflict(after)));
        Assert.All(t.C.Preview().Snapshot.Files, f => Assert.Equal(a.PackageId, f.OwnerPackageId));
        Assert.Equal(2, t.C.Preview().Snapshot.Files.Count);
    }

    [Fact]
    public void A_choice_naming_a_switched_off_mod_does_not_count()
    {
        const string path = "archive/pc/mod/x.archive";
        using var t = new TestEnv();
        var a = t.ImportZip("A", (path, "A"));
        var b = t.ImportZip("B", (path, "B"));
        var c = t.ImportZip("C", (path, "C"));
        foreach (var p in new[] { a, b, c }) t.C.SetEnabled(p.PackageId, true);
        t.C.UpdateSelected(p => p.WithWinner(GamePath.Parse(path).Key, c.PackageId));
        Assert.Equal(c.PackageId, Assert.Single(OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == a.PackageId).Conflicts).WinnerId);

        t.C.SetEnabled(c.PackageId, false);

        var mod = OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == a.PackageId);
        Assert.Equal(ModState.Conflict, mod.State);
        var file = Assert.Single(mod.Conflicts);
        Assert.Null(file.WinnerId);
        Assert.False(file.WinnerHeldBack);
        Assert.True(file.Undecided);
    }

    [Fact]
    public void More_than_five_files_fold_behind_show_all()
    {
        var files = Enumerable.Range(1, 7).Select(i => Lost(Archive($"hd_{i}"), "hd", "HD Reworked Project")).ToList();

        var g = Assert.Single(ConflictGrouping.Group(files));

        Assert.Equal(5, g.Shown.Count);
        Assert.Equal(2, g.Folded.Count);
        Assert.Equal("show all 7", ConflictGrouping.ShowAllLabel(g));
        Assert.Equal(g.Paths, g.Shown.Concat(g.Folded).Select(f => f.Path));
        Assert.Equal(7, g.Paths.Count);
        Assert.True(ConflictGrouping.ShowUseForAll([g]));
    }

    [Fact]
    public void Exactly_five_files_do_not_fold()
    {
        var files = Enumerable.Range(1, 5).Select(i => Lost($"r6/tweaks/{i}.yaml", "x", "X")).ToList();
        var g = Assert.Single(ConflictGrouping.Group(files));
        Assert.Equal(5, g.Shown.Count);
        Assert.Empty(g.Folded);
    }

    [Fact]
    public void Two_mods_with_the_same_name_stay_apart_by_id()
    {
        var groups = ConflictGrouping.Group([Lost("a.ini", "id1", "Same"), Lost("b.ini", "id2", "Same")]);
        Assert.Equal(2, groups.Count);
    }

    [Fact]
    public void The_overview_gives_the_winner_id_and_win_all_changes_only_that_group()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", ("archive/pc/mod/one.archive", "A"), ("archive/pc/mod/two.archive", "A"));
        var c = t.ImportZip("C", ("archive/pc/mod/three.archive", "C"));
        var b = t.ImportZip("B", ("archive/pc/mod/one.archive", "B"), ("archive/pc/mod/two.archive", "B"), ("archive/pc/mod/three.archive", "B"));
        foreach (var p in new[] { a, b, c }) t.C.SetEnabled(p.PackageId, true);
        t.C.UpdateSelected(p => p
            .WithWinner(GamePath.Parse("archive/pc/mod/one.archive").Key, a.PackageId)
            .WithWinner(GamePath.Parse("archive/pc/mod/two.archive").Key, a.PackageId)
            .WithWinner(GamePath.Parse("archive/pc/mod/three.archive").Key, c.PackageId));

        var groups = ConflictGrouping.Group(OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == b.PackageId).Conflicts);
        Assert.Equal([a.PackageId, c.PackageId], groups.Select(g => g.WinnerId));

        // what WIN ALL 2 AGAINST A does: the same winner choice as USE THIS MOD, for the paths of that group only
        var paths = groups[0].Paths;
        t.C.UpdateSelected(p => paths.Aggregate(p, (acc, path) => acc.WithWinner(GamePath.Parse(path).Key, b.PackageId)));

        var after = ConflictGrouping.Group(OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == b.PackageId).Conflicts);
        Assert.Equal([ConflictGroupKind.OtherMod, ConflictGroupKind.ThisMod], after.Select(g => g.Kind));
        Assert.Equal(c.PackageId, after[0].WinnerId);
        Assert.Equal(["archive/pc/mod/three.archive"], after[0].Paths);
        Assert.Equal(paths, after[1].Paths);
    }
}
