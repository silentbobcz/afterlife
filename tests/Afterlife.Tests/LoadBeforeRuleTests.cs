using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>
/// LOAD BEFORE in the Conflicts tab finds the mod that wins the file by its package id, so two mods with the same name
/// are never mixed up; a held-back winner (no id) offers no LOAD BEFORE.
/// </summary>
public class LoadBeforeRuleTests
{
    private sealed record Row(string Name, LoadBeforeSlot Slot);

    private static Row Mod(string id, string name, bool inNew = false, bool core = false, bool layer = false, bool canToggle = true) =>
        new(name, new LoadBeforeSlot(id, canToggle, core, layer, InModsBlock: !inNew && !core, InNewBlock: inNew));

    private static Row? Target(IEnumerable<Row> rows, string modId, string? winnerId) =>
        LoadBeforeRule.Target(rows, r => r.Slot, modId, winnerId);

    [Fact]
    public void Two_mods_with_the_same_name_move_before_the_one_that_really_wins()
    {
        var rows = new List<Row>
        {
            Mod("me", "Night City Neon"),
            Mod("hd-old", "HD Reworked Project"),
            Mod("hd-new", "HD Reworked Project"),
        };
        var groups = ConflictGrouping.Group(
        [
            new ConflictInfo("archive/pc/mod/hd_a.archive", "HD Reworked Project", false, ["Night City Neon", "HD Reworked Project"], "hd-new"),
        ]);
        var group = Assert.Single(groups);
        Assert.True(group.OffersRowLoadBefore);

        var target = Target(rows, "me", group.WinnerId);

        Assert.NotNull(target);
        Assert.Equal("hd-new", target.Slot.PackageId);
        Assert.Equal("hd-old", Target(rows, "me", "hd-old")!.Slot.PackageId);
    }

    [Fact]
    public void A_held_back_winner_offers_no_load_before()
    {
        var rows = new List<Row> { Mod("me", "Night City Neon"), Mod("bs", "Billboard Swap") };
        var groups = ConflictGrouping.Group(
        [
            new ConflictInfo("archive/pc/mod/signs.archive", null, false, ["Night City Neon", "Billboard Swap"]),
        ]);
        var held = Assert.Single(groups);
        Assert.Equal(ConflictGroupKind.HeldBack, held.Kind);

        Assert.Null(Target(rows, "me", held.WinnerId));
    }

    [Fact]
    public void The_other_conditions_stay_as_they_were()
    {
        var rows = new List<Row>
        {
            Mod("me", "Night City Neon"),
            Mod("fresh", "Fresh Mod", inNew: true),
            Mod("fresh2", "Fresh Two", inNew: true),
            Mod("core", "Codeware", core: true),
            Mod("layer", "Neon Layer", layer: true),
            Mod("locked", "Locked Mod", canToggle: false),
        };

        Assert.Null(Target(rows, "me", "fresh"));          // a mod never moves into NEW
        Assert.Equal("fresh2", Target(rows, "fresh", "fresh2")!.Slot.PackageId);
        Assert.Equal("me", Target(rows, "fresh", "me")!.Slot.PackageId);
        Assert.Null(Target(rows, "me", "core"));
        Assert.Null(Target(rows, "me", "layer"));
        Assert.Null(Target(rows, "layer", "me"));
        Assert.Null(Target(rows, "locked", "me"));
        Assert.Null(Target(rows, "me", "me"));
        Assert.Null(Target(rows, "me", "missing"));
    }
}
