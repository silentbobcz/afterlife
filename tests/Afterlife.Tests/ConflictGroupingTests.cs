using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>
/// The Conflicts tab groups the files of the selected mod by the mod that wins them now: one WIN ALL per winner,
/// one LOAD BEFORE per group with .archive files, big groups folded, the files this mod wins last.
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
        Assert.Equal("all .archive · load order decides", ConflictGrouping.Line(hd));
        Assert.Equal("WIN ALL 5 AGAINST HD REWORKED PROJECT", ConflictGrouping.WinAllLabel(hd));
        Assert.True(hd.OffersGroupLoadBefore);
        Assert.Equal("LOAD BEFORE HD REWORKED PROJECT", ConflictGrouping.LoadBeforeLabel(ConflictGrouping.Who(hd)));
        Assert.Equal($"{Me} now wins 5 files against HD Reworked Project. Apply to update the game.", ConflictGrouping.WinAllStatus(hd, Me));

        // WIN ALL takes exactly the files of its group
        var up = groups[1];
        Assert.Equal(conflicts.Where(c => c.WinnerId == "up").Select(c => c.Path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase), up.Paths);
        Assert.Equal("2 of 4 are .archive · load order decides only those", ConflictGrouping.Line(up));
        Assert.EndsWith("That decides the 2 .archive files only; for the other 2 use WIN ALL.", ConflictGrouping.LoadBeforeTip(up, Me));

        var blc = groups[2];
        Assert.Equal("no .archive · only the winner choice decides", ConflictGrouping.Line(blc));
        Assert.False(blc.OffersGroupLoadBefore);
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
        Assert.False(held.OffersGroupLoadBefore);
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
    public void One_mod_and_one_file_keeps_both_buttons_on_the_row_and_none_on_top()
    {
        var groups = ConflictGrouping.Group([Lost(Archive("hd_reworked_signs"), "hd", "HD Reworked Project")]);

        var g = Assert.Single(groups);
        Assert.Equal("HD Reworked Project wins 1 file", ConflictGrouping.Header(g));
        Assert.Null(ConflictGrouping.Line(g));
        Assert.False(g.OffersWinAll);
        Assert.False(g.OffersGroupLoadBefore);
        Assert.True(g.OffersRowLoadBefore);
        Assert.False(ConflictGrouping.ShowUseForAll(groups));
        Assert.Empty(g.Folded);
    }

    [Fact]
    public void A_one_file_group_without_an_archive_has_no_load_before()
    {
        var g = Assert.Single(ConflictGrouping.Group([Lost("r6/tweaks/a.yaml", "x", "X")]));
        Assert.False(g.OffersRowLoadBefore);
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
