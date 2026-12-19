using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class ProfileLocksTests
{
    [Fact]
    public void Pinning_a_new_row_preserves_the_order_of_a_restored_profile()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var b = t.ImportZip("B", ("archive/pc/mod/b.archive", "b"));
        var c = t.C;
        c.SetEnabled(a.PackageId, true);
        c.Reorder(c.SelectedProfile.Id, [a.PackageId]);
        t.ApplyOk();
        var point = RestorePoints.Save(c, "One");
        var copy = RestorePoints.CreateCopy(c, RestorePoints.Review(c, point.Profile, point), "Copy");
        ProfileLocks.Set(c, copy, b.ModId, true, b.PackageId);
        Assert.True(RestorePoints.KeepsOrder(c.Store, c.SelectedProfile));
        Assert.False(c.SelectedProfile.IsEnabled(b.PackageId));
    }

    [Fact]
    public void Removing_another_mod_keeps_the_deployed_versions_requirement_exception()
    {
        using var t = new TestEnv();
        var c = t.C;
        const string path = "bin/x64/plugins/cyber_engine_tweaks/mods/needs/init.lua";
        var old = t.ImportZip("NeedsCet", (path, "old"));
        var other = t.ImportZip("Other", ("archive/pc/mod/other.archive", "other"));
        c.UpdateSelected(p => p.WithEntry(old.PackageId, true).WithOverride(old.PackageId, Capabilities.Cet).WithEntry(other.PackageId, true));
        t.ApplyOk();
        var next = c.Import(new ImportRequest(t.Zip("New", (path, "new")), "NeedsCet", "2", ExistingModId: old.ModId)).Package!;
        c.UseVersion(c.SelectedProfile.Id, next.PackageId);
        Assert.Single(c.DeleteEverywhere([other.PackageId]).Deleted);
        Assert.Equal("old", t.Read(path));
        Assert.True(c.SelectedProfile.IsEnabled(next.PackageId));
    }

    [Fact]
    public void A_partial_delete_does_not_deactivate_dependents_of_a_locked_provider()
    {
        using var t = new TestEnv();
        var c = t.C;
        var cet = t.ImportZip("CET", ("bin/x64/plugins/cyber_engine_tweaks.asi", "asi"), ("bin/x64/version.dll", "loader"));
        var child = t.ImportZip("NeedsCet", ("bin/x64/plugins/cyber_engine_tweaks/mods/needs/init.lua", "x"));
        var other = t.ImportZip("Other", ("archive/pc/mod/other.archive", "other"));
        c.SetEnabledMany(c.SelectedProfile.Id, [cet.PackageId, child.PackageId, other.PackageId], true);
        ProfileLocks.Set(c, c.SelectedProfile, cet.ModId, true, cet.PackageId);
        var deps = c.DependentsOf([Capabilities.Cet]);
        var result = c.LibraryService.DeleteEverywhere([cet.PackageId, other.PackageId], switchOff: deps);
        Assert.Single(result.Kept);
        Assert.Single(result.Deleted);
        Assert.Equal(0, result.SwitchedOff);
        Assert.True(c.SelectedProfile.IsEnabled(child.PackageId));
        ProfileLocks.Set(c, c.SelectedProfile, cet.ModId, false);
        Assert.Equal(1, c.LibraryService.DeleteEverywhere([cet.PackageId], switchOff: deps).SwitchedOff);
        Assert.False(c.SelectedProfile.IsEnabled(child.PackageId));
    }

    [Fact]
    public void Pinning_a_library_only_row_does_not_enable_it_or_switch_another_profile()
    {
        using var t = new TestEnv();
        var c = t.C;
        var mod = t.ImportZip("Library only", ("archive/pc/mod/lib.archive", "one"));
        var photo = c.CreateProfile("Photo", c.SelectedProfile.Id);
        ProfileLocks.Set(c, c.SelectedProfile, mod.ModId, true, mod.PackageId);
        Assert.True(c.SelectedProfile.IsLocked(mod.ModId));
        Assert.False(c.SelectedProfile.IsEnabled(mod.PackageId));
        Assert.False(c.Store.GetProfile(photo.Id)!.IsLocked(mod.ModId));
        Assert.Equal("1.0", Assert.Single(ProfileLocks.List(c.SelectedProfile, c.Store.GetPackages())).Version);
        Assert.Null(t.Read("archive/pc/mod/lib.archive"));
    }

    [Fact]
    public void Unlock_and_undo_keep_the_same_active_version_and_existing_deployment()
    {
        using var t = new TestEnv();
        var c = t.C;
        const string path = "archive/pc/mod/old.archive";
        var mod = t.ImportZip("Mod", (path, "old"));
        c.SetEnabled(mod.PackageId, true);
        t.ApplyOk();
        var next = c.Import(new ImportRequest(t.Zip("New", (path, "new")), "Mod", "2", ExistingModId: mod.ModId)).Package!;
        Assert.Throws<InvalidOperationException>(() => ProfileLocks.Set(c, c.SelectedProfile, mod.ModId, true, next.PackageId));
        ProfileLocks.Set(c, c.SelectedProfile, mod.ModId, true, mod.PackageId);
        var locked = c.SelectedProfile;
        ProfileLocks.Set(c, locked, mod.ModId, false);
        Assert.Empty(ProfileLocks.List(c.SelectedProfile, c.Store.GetPackages()));
        Assert.True(c.SelectedProfile.IsEnabled(mod.PackageId));
        Assert.False(c.SelectedProfile.IsEnabled(next.PackageId));
        Assert.Throws<InvalidOperationException>(() => ProfileLocks.Set(c, locked, mod.ModId, true));
        ProfileLocks.Set(c, c.SelectedProfile, mod.ModId, true);
        Assert.Throws<InvalidOperationException>(() => c.UseVersion(c.SelectedProfile.Id, next.PackageId));
        Assert.Equal("old", t.Read(path));
        Assert.False(OverviewBuilder.Build(c).MembershipChanged);
    }

    [Fact]
    public void A_stale_dialog_cannot_edit_another_profile_or_a_removed_mod()
    {
        using var t = new TestEnv();
        var c = t.C;
        var mod = t.ImportZip("Mod", ("archive/pc/mod/m.archive", "one"));
        var old = c.SelectedProfile;
        var other = c.CreateProfile("Other");
        c.SelectProfile(other.Id);
        Assert.Throws<InvalidOperationException>(() => ProfileLocks.Set(c, old, mod.ModId, true, mod.PackageId));
        var removed = c.SelectedProfile with { RemovedMods = [mod.ModId] };
        c.Store.SaveProfile(removed);
        Assert.Throws<InvalidOperationException>(() => ProfileLocks.Set(c, removed, mod.ModId, true, mod.PackageId));
        Assert.False(c.SelectedProfile.IsLocked(mod.ModId));
        c.SelectProfile(ProfileState.ModsOffId);
        Assert.Throws<InvalidOperationException>(() => ProfileLocks.Set(c, c.SelectedProfile, mod.ModId, true, mod.PackageId));
    }
}
