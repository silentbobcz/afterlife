using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>One row per mod: which version the list shows, what is numbered, switched, exported and asked about.</summary>
public class ModRowsTests
{
    private const string ModFile = "archive/pc/mod/mod.archive";

    /// <summary>The selected profile lists Other, Mod 1.0 and Last, all on and in the game; Mod 2.0 is only in the library.</summary>
    private static (PackageManifest Other, PackageManifest Old, PackageManifest New, PackageManifest Last) Library(TestEnv t)
    {
        var other = t.ImportZip("Other", ("archive/pc/mod/other.archive", "o"));
        var last = t.ImportZip("Last", ("archive/pc/mod/last.archive", "l"));
        var old = t.ImportZip("Mod", (ModFile, "v1"));
        t.C.UpdateSelected(p => p.WithEntry(other.PackageId, true).WithEntry(old.PackageId, true).WithEntry(last.PackageId, true));
        t.ApplyOk();
        var neu = t.C.Import(new ImportRequest(t.Zip("Mod2", (ModFile, "v2")), "Mod", "2.0", ExistingModId: old.ModId)).Package!;
        return (other, old, neu, last);
    }

    private static ModRows Rows(TestEnv t) => ModRows.Of(OverviewBuilder.Build(t.C));

    private static ModOverview Row(TestEnv t, PackageManifest p) => OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == p.PackageId);

    private static Dictionary<string, PackageManifest> Packages(TestEnv t) => t.C.Store.GetPackages().ToDictionary(p => p.PackageId);

    [Fact]
    public void The_row_of_a_mod_is_the_version_the_profile_uses()
    {
        using var t = new TestEnv();
        var (other, old, neu, _) = Library(t);

        var rows = Rows(t);
        Assert.True(rows.IsRow(old.PackageId));
        Assert.False(rows.IsRow(neu.PackageId));
        Assert.True(rows.IsRow(other.PackageId));
        // what looks for the other version finds the row of the mod
        Assert.Equal(old.PackageId, rows.RowOf(neu.PackageId));
        Assert.Null(rows.RowOf("pkg-missing"));
        Assert.Equal(new[] { neu.PackageId, old.PackageId }, rows.VersionsOf(old.ModId).Select(p => p.PackageId).ToArray());

        t.C.UseVersion(t.C.SelectedProfile.Id, neu.PackageId);
        rows = Rows(t);
        Assert.True(rows.IsRow(neu.PackageId));
        Assert.False(rows.IsRow(old.PackageId));

        // a profile that has nothing of the mod shows the newest version, Mods off the one in the game
        t.C.SelectProfile(t.C.CreateProfile("Empty").Id);
        Assert.Equal(neu.PackageId, Rows(t).RowOf(old.PackageId));
        t.C.SelectProfile(ProfileState.ModsOffId);
        Assert.Equal(old.PackageId, Rows(t).RowOf(neu.PackageId));
    }

    [Fact]
    public void Two_versions_that_are_on_are_two_rows()
    {
        using var t = new TestEnv();
        var (_, old, neu, _) = Library(t);
        t.C.UpdateSelected(p => p.WithEntry(neu.PackageId, true));

        var rows = Rows(t);
        Assert.True(rows.IsRow(old.PackageId));
        Assert.True(rows.IsRow(neu.PackageId));
    }

    [Fact]
    public void An_old_profile_with_two_versions_off_shows_the_first_one_until_a_choice_leaves_one_entry()
    {
        using var t = new TestEnv();
        var (_, old, neu, _) = Library(t);
        t.C.UpdateSelected(p => p.WithEntry(old.PackageId, false).WithEntry(neu.PackageId, false));
        var before = t.C.SelectedProfile;

        var rows = Rows(t);
        Assert.True(rows.IsRow(old.PackageId));
        Assert.False(rows.IsRow(neu.PackageId));
        // the choice says it replaces the version the row shows
        Assert.Equal(old.PackageId, VersionChoice.Of(before, neu, Packages(t))!.Previous.PackageId);

        var s = t.C.UseVersion(before.Id, neu.PackageId);
        Assert.Contains(s.Entries, e => e.PackageId == neu.PackageId && !e.Enabled);
        Assert.DoesNotContain(s.Entries, e => e.PackageId == old.PackageId);
        Assert.Equal(neu.PackageId, Rows(t).RowOf(old.PackageId));

        // choosing the version the row shows settles it too
        t.C.UpdateSelected(p => p.WithEntry(old.PackageId, false));
        s = t.C.UseVersion(before.Id, neu.PackageId);
        Assert.DoesNotContain(s.Entries, e => e.PackageId == old.PackageId);
    }

    [Fact]
    public void Numbers_count_what_modlist_txt_lists()
    {
        using var t = new TestEnv();
        var (other, old, neu, last) = Library(t);
        var profile = t.C.SelectedProfile.Id;
        t.C.Reorder(profile, [last.PackageId, old.PackageId, other.PackageId]);
        t.C.RemoveFromProfile(profile, [old.PackageId]);
        var fresh = t.ImportZip("Fresh", ("archive/pc/mod/fresh.archive", "f"));
        t.ApplyOk();

        var rows = Rows(t);
        Assert.True(rows.IsRow(fresh.PackageId));
        Assert.False(rows.IsNumbered(fresh.PackageId)); // the profile does not list it
        Assert.True(rows.IsRemoved(rows.RowOf(old.PackageId)!));
        Assert.False(rows.IsNumbered(old.PackageId));
        Assert.False(rows.IsNumbered(neu.PackageId));

        var numbered = t.C.SelectedProfile.Entries.Select(e => e.PackageId).Where(rows.IsNumbered).ToList();
        Assert.Equal(new[] { last.PackageId, other.PackageId }, numbered.ToArray());
        Assert.Equal("last.archive\r\nother.archive\r\n", t.Read("archive/pc/mod/modlist.txt"));

        // the order that is saved and exported: rows only, without the removed mod and the other versions
        var order = rows.Ordered([last.PackageId, old.PackageId, neu.PackageId, other.PackageId, fresh.PackageId]);
        Assert.Equal(new[] { last.PackageId, other.PackageId, fresh.PackageId }, order.ToArray());
    }

    [Fact]
    public void In_the_default_order_a_mod_the_profile_does_not_list_has_a_number_too()
    {
        using var t = new TestEnv();
        var (other, _, neu, _) = Library(t);
        var fresh = t.ImportZip("Fresh", ("archive/pc/mod/fresh.archive", "f"));

        var rows = Rows(t);
        Assert.True(rows.IsNumbered(other.PackageId));
        Assert.True(rows.IsNumbered(fresh.PackageId));
        Assert.False(rows.IsNumbered(neu.PackageId)); // another version is no row
    }

    [Fact]
    public void A_collection_brings_back_no_removed_mod_and_never_a_second_version()
    {
        using var t = new TestEnv();
        var (other, old, neu, last) = Library(t);
        var profile = t.C.SelectedProfile.Id;
        t.C.RemoveFromProfile(profile, [last.PackageId]);
        t.C.UseVersion(profile, neu.PackageId);
        t.C.SetEnabledMany(profile, [other.PackageId], false);

        // the collection already had the old version: the choice of the user stays
        CollectionSwitch.SwitchOn(t.C, profile, [other.PackageId, old.PackageId, last.PackageId], new HashSet<string> { old.PackageId });
        var s = t.C.SelectedProfile;
        Assert.True(s.IsEnabled(other.PackageId));
        Assert.True(s.IsEnabled(neu.PackageId));
        Assert.False(s.IsEnabled(old.PackageId));
        Assert.DoesNotContain(s.Entries, e => e.PackageId == last.PackageId);
        Assert.Contains(last.ModId, s.RemovedMods);

        // a package that is new in the collection takes the place of the other version
        CollectionSwitch.SwitchOn(t.C, profile, [old.PackageId]);
        s = t.C.SelectedProfile;
        Assert.True(s.IsEnabled(old.PackageId));
        Assert.DoesNotContain(s.Entries, e => e.PackageId == neu.PackageId);
    }

    [Fact]
    public void After_one_of_two_versions_is_switched_off_the_other_row_says_what_leaves()
    {
        using var t = new TestEnv();
        var old = t.ImportZip("Mod", (ModFile, "v1"));
        var neu = t.C.Import(new ImportRequest(t.Zip("Mod2", ("archive/pc/mod/second.archive", "v2")), "Mod", "2.0", ExistingModId: old.ModId)).Package!;
        t.C.UpdateSelected(p => p.WithEntry(old.PackageId, true).WithEntry(neu.PackageId, true));
        t.ApplyOk();

        t.C.SetEnabledMany(t.C.SelectedProfile.Id, [old.PackageId], false);

        Assert.Contains("The game still has 1.0 too.", Row(t, neu).Explanation);
    }

    [Fact]
    public void A_bulk_switch_takes_no_other_version_and_ends_no_removal()
    {
        using var t = new TestEnv();
        var (other, old, neu, last) = Library(t);
        var profile = t.C.SelectedProfile.Id;
        t.C.RemoveFromProfile(profile, [last.PackageId]);
        t.C.SetEnabledMany(profile, [other.PackageId, old.PackageId], false);

        var ids = Rows(t).Switchable([other.PackageId, neu.PackageId, old.PackageId, last.PackageId]);
        Assert.Equal(new[] { other.PackageId, old.PackageId }, ids.ToArray());

        var s = t.C.SetEnabledMany(profile, ids, true);
        Assert.True(s.IsEnabled(old.PackageId));
        Assert.False(s.IsEnabled(neu.PackageId));
        Assert.Contains(last.ModId, s.RemovedMods);
        Assert.DoesNotContain(s.Entries, e => e.PackageId == last.PackageId || e.PackageId == neu.PackageId);
    }

    [Fact]
    public void A_removed_mod_is_not_offered_as_a_requirement()
    {
        using var t = new TestEnv();
        var cet = t.ImportZip("CET", ("bin/x64/plugins/cyber_engine_tweaks.asi", "asi"), ("bin/x64/version.dll", "v"));
        var mod = t.ImportZip("Lua mod", ("bin/x64/plugins/cyber_engine_tweaks/mods/Lua/init.lua", "x"));
        Assert.Single(OverviewBuilder.InactiveRequirements(OverviewBuilder.Build(t.C), [mod.PackageId]));

        t.C.RemoveFromProfile(t.C.SelectedProfile.Id, [cet.PackageId]);

        Assert.Empty(OverviewBuilder.InactiveRequirements(OverviewBuilder.Build(t.C), [mod.PackageId]));
    }

    [Fact]
    public void After_a_choice_the_one_row_says_that_the_game_still_has_the_other_version()
    {
        using var t = new TestEnv();
        var (_, old, neu, _) = Library(t);
        var profile = t.C.SelectedProfile.Id;

        t.C.UseVersion(profile, neu.PackageId);
        var row = Row(t, neu);
        Assert.Equal(ModState.PendingUpdate, row.State);
        Assert.Equal("↻ PENDING · APPLY", row.StateLabel);
        Assert.Equal("The game still has 1.0. APPLY CHANGES replaces it with 2.0.", row.Explanation);

        // switched off: the version in the game leaves
        t.C.SetEnabledMany(profile, [neu.PackageId], false);
        row = Row(t, neu);
        Assert.Equal(ModState.PendingRemoval, row.State);
        Assert.StartsWith("The game still has 1.0.", row.Explanation);

        t.C.SetEnabledMany(profile, [neu.PackageId], true);
        t.ApplyOk();
        Assert.Equal("v2", t.Read(ModFile));
        Assert.DoesNotContain("The game still has", Row(t, neu).Explanation);
    }

    [Fact]
    public void A_removed_mod_says_where_it_still_is_and_is_neither_on_nor_off()
    {
        using var t = new TestEnv();
        var (_, old, _, _) = Library(t);
        var profile = t.C.SelectedProfile;
        t.C.CreateProfile("Photo", profile.Id);
        t.C.RemoveFromProfile(profile.Id, [old.PackageId]);

        Assert.Equal(ModState.PendingRemoval, Row(t, old).State); // still in the game
        t.ApplyOk();
        var o = OverviewBuilder.Build(t.C);
        var row = o.Mods.Single(m => m.Package.PackageId == ModRows.Of(o).RowOf(old.PackageId));
        Assert.Equal("– NOT IN THIS PROFILE", row.StateLabel);
        Assert.Contains("Photo", row.Explanation);
        var facets = ModFilter.Facets(row, ModBlock.Mods, []);
        Assert.DoesNotContain(ModFilter.On, facets);
        Assert.DoesNotContain(ModFilter.Off, facets);
    }

    [Fact]
    public void The_exported_list_has_neither_other_versions_nor_removed_mods()
    {
        using var t = new TestEnv();
        var (_, old, _, last) = Library(t);
        var profile = t.C.SelectedProfile.Id;
        t.C.SetEnabledMany(profile, [old.PackageId], false);
        t.C.RemoveFromProfile(profile, [last.PackageId]);

        var list = ModListExport.Rows(OverviewBuilder.Build(t.C), ExportScope.SelectedAfterApply, includeOff: true);

        Assert.Equal(new[] { "Mod 1.0", "Other 1.0" }, list.Select(r => $"{r.Name} {r.Version}").Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Old_versions_nobody_needs_are_offered_for_deletion()
    {
        using var t = new TestEnv();
        var (_, old, neu, _) = Library(t);
        List<string> Ask(IReadOnlySet<string> inGame, string? stored, bool needed = false) =>
            OldVersions.Unused(t.C.Store.GetPackages().ToList(), t.C.Profiles.ToList(), inGame, _ => needed, OldVersions.Read(stored)).Select(x => x.Old.PackageId).ToList();
        var nothing = new HashSet<string>();

        Assert.Empty(Ask(nothing, null)); // the profile uses the old version
        t.C.ReplaceVersion(old.PackageId, neu.PackageId);
        Assert.Equal(new[] { old.PackageId }, Ask(nothing, null).ToArray());
        Assert.Empty(Ask(new HashSet<string> { old.PackageId }, null)); // in the game
        Assert.Empty(Ask(nothing, null, needed: true)); // in a collection

        // a version an older release stored as kept is left alone; another old version is not
        var stored = old.PackageId;
        Assert.Empty(Ask(nothing, stored));
        var third = t.C.Import(new ImportRequest(t.Zip("Mod3", (ModFile, "v3")), "Mod", "3.0", ExistingModId: old.ModId)).Package!;
        t.C.ReplaceVersion(neu.PackageId, third.PackageId);
        Assert.Equal(new[] { neu.PackageId }, Ask(nothing, stored).ToArray());
    }

    [Fact]
    public void An_update_keeps_the_last_three_versions_before_the_newest()
    {
        using var t = new TestEnv();
        var first = t.ImportZip("Mod", (ModFile, "v1"));
        t.C.UpdateSelected(p => p.WithEntry(first.PackageId, true));
        var ids = new List<string> { first.PackageId };
        for (var i = 2; i <= 6; i++)
        {
            var next = t.C.Import(new ImportRequest(t.Zip("Mod" + i, (ModFile, "v" + i)), "Mod", i + ".0", ExistingModId: first.ModId)).Package!;
            t.C.ReplaceVersion(ids[^1], next.PackageId);
            ids.Add(next.PackageId);
        }
        // the import times of one test run can fall together: spread them, the oldest version first
        var start = DateTimeOffset.UtcNow.AddDays(-10);
        var packages = t.C.Store.GetPackages().Select(p => p with { ImportedAt = start.AddDays(ids.IndexOf(p.PackageId)) }).ToList();
        var mod = new HashSet<string> { first.ModId };
        string[] Surplus(IReadOnlySet<string> inGame, string? stored = null, bool needed = false, IReadOnlySet<string>? mods = null, int keep = OldVersions.KeptBack) =>
            OldVersions.Surplus(packages, t.C.Profiles.ToList(), inGame, _ => needed, OldVersions.Read(stored), mods ?? mod, keep)
                .Select(p => p.PackageId).OrderBy(ids.IndexOf).ToArray();
        var nothing = new HashSet<string>();

        // 6.0 is the newest and the profile's version; 5.0, 4.0 and 3.0 stay, 2.0 and 1.0 go
        Assert.Equal(new[] { ids[0], ids[1] }, Surplus(nothing));
        Assert.Equal(new[] { ids[0], ids[1], ids[2], ids[3], ids[4] }, Surplus(nothing, keep: 0));
        Assert.Equal(new[] { ids[1] }, Surplus(new HashSet<string> { ids[0] })); // in the game
        Assert.Empty(Surplus(nothing, needed: true)); // in a collection
        Assert.Equal(new[] { ids[0] }, Surplus(nothing, stored: ids[1])); // kept by the owner in an older release
        Assert.Empty(Surplus(nothing, mods: new HashSet<string>())); // only the mods that were updated are tidied

        // a profile that went back to the oldest version keeps it, and it takes no place among the three
        t.C.UseVersion(t.C.SelectedProfile.Id, ids[0]);
        Assert.Equal(new[] { ids[1] }, Surplus(nothing));
    }
}
