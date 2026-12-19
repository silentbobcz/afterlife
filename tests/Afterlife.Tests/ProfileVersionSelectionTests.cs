using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class ProfileVersionSelectionTests
{
    private static (PackageManifest old, PackageManifest active) Legacy(TestEnv t, bool existingLock = false)
    {
        const string path = "archive/pc/mod/mod.archive";
        var a = t.ImportZip("Mod", (path, "old"));
        var b = t.C.Import(new ImportRequest(t.Zip("New", (path, "new")), "Mod", "2.0", ExistingModId: a.ModId)).Package!;
        t.C.UpdateSelected(p => p.WithEntry(a.PackageId, false).WithEntry(b.PackageId, true));
        if (existingLock) t.C.UpdateSelected(p => p with { LockedModIds = [b.ModId] });
        else ProfileLocks.Set(t.C, t.C.SelectedProfile, b.ModId, true, b.PackageId);
        return (a, b);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Locked_version_survives_off_then_on_in_an_older_profile(bool existingLock)
    {
        using var t = new TestEnv();
        var (old, active) = Legacy(t, existingLock);
        var c = t.C;
        t.ApplyOk();
        Assert.Equal("new", t.Read("archive/pc/mod/mod.archive"));
        Assert.True(ModRows.Of(OverviewBuilder.Build(c)).IsRow(active.PackageId));
        c.SetEnabled(active.PackageId, false);
        t.Restart();
        c = t.C;
        var row = ModRows.Of(OverviewBuilder.Build(c)).RowOf(active.PackageId)!;
        Assert.Equal(active.PackageId, row);
        Assert.Equal(active.Version, Assert.Single(ProfileLocks.List(c.SelectedProfile, c.Store.GetPackages())).Version);
        c.SetEnabled(old.PackageId, true);
        Assert.False(c.SelectedProfile.IsEnabled(old.PackageId));
        c.SetEnabled(row, true);
        Assert.Equal(new[] { old.PackageId, active.PackageId }, c.SelectedProfile.Entries.Select(e => e.PackageId));
        Assert.True(c.SelectedProfile.IsLocked(active.ModId));
        t.ApplyOk();
        Assert.Equal("new", t.Read("archive/pc/mod/mod.archive"));
    }

    [Fact]
    public void Locks_list_names_only_the_pinned_version()
    {
        using var t = new TestEnv();
        var (_, active) = Legacy(t);
        Assert.Equal(active.Version, Assert.Single(ProfileLocks.List(t.C.SelectedProfile, t.C.Store.GetPackages())).Version);
    }

    [Fact]
    public void Normal_profile_keeps_locked_version_through_updates_restart_restore_and_cleanup()
    {
        using var t = new TestEnv();
        const string path = "archive/pc/mod/mod.archive";
        var c = t.C;
        var a = t.ImportZip("Mod", (path, "old"));
        c.SetEnabled(a.PackageId, true);
        t.ApplyOk();
        var other = c.CreateProfile("Photo", c.SelectedProfile.Id);
        ProfileLocks.Set(c, c.SelectedProfile, a.ModId, true, a.PackageId);
        var point = RestorePoints.Save(c, "Before");
        var b = c.Import(new ImportRequest(t.Zip("New", (path, "new")), "Mod", "2.0", ExistingModId: a.ModId)).Package!;
        c.ReplaceVersion(a.PackageId, b.PackageId);
        Assert.True(c.Store.GetProfile(other.Id)!.IsEnabled(b.PackageId));
        c.SetEnabled(a.PackageId, false);
        c.SetEnabled(ModRows.Of(OverviewBuilder.Build(c)).RowOf(a.PackageId)!, true);
        t.Restart();
        c = t.C;
        Assert.True(c.SelectedProfile.IsEnabled(a.PackageId));
        Assert.Single(c.DeleteEverywhere([a.PackageId]).Kept);
        var copy = RestorePoints.CreateCopy(c, RestorePoints.Review(c, point.Profile, point), "Recovered");
        Assert.True(copy.IsLocked(a.ModId));
        t.ApplyOk();
        Assert.Equal("old", t.Read(path));
    }

    [Fact]
    public void A_new_profile_copied_from_a_restore_keeps_the_custom_order_guard()
    {
        using var t = new TestEnv();
        var c = t.C;
        var a = t.ImportZip("A", ("archive/pc/mod/a.archive", "A"));
        var b = t.ImportZip("B", ("archive/pc/mod/b.archive", "B"));
        c.SetEnabledMany(c.SelectedProfile.Id, [a.PackageId, b.PackageId], true);
        c.Reorder(c.SelectedProfile.Id, [b.PackageId, a.PackageId]);
        t.ApplyOk();
        var point = RestorePoints.Save(c, "Before");
        var restored = RestorePoints.CreateCopy(c, RestorePoints.Review(c, point.Profile, point), "Recovered");
        Assert.True(RestorePoints.KeepsOrder(c.Store, restored));
        var duplicate = c.CreateProfile("Photo", restored.Id);
        Assert.True(RestorePoints.KeepsOrder(c.Store, duplicate));
        t.Restart();
        c = t.C;
        var saved = c.Store.GetProfile(duplicate.Id)!;
        Assert.True(RestorePoints.KeepsOrder(c.Store, saved));
        Assert.Equal(restored.ArchiveOrder.Order, saved.ArchiveOrder.Order);
        Assert.False(RestorePoints.KeepsOrder(c.Store, c.Reorder(saved.Id, [a.PackageId, b.PackageId])));
        Assert.True(RestorePoints.KeepsOrder(c.Store, c.Store.GetProfile(restored.Id)!));
    }

    [Fact]
    public void A_disabled_pin_survives_unlock_undo_copy_and_compare()
    {
        using var t = new TestEnv();
        var (old, active) = Legacy(t, existingLock: true);
        var c = t.C;
        c.SetEnabledMany(c.SelectedProfile.Id, [old.PackageId, active.PackageId], false);
        ProfileLocks.Set(c, c.SelectedProfile, active.ModId, false);
        var unlocked = c.SelectedProfile;
        Assert.True(ModRows.Of(OverviewBuilder.Build(c)).IsRow(active.PackageId));
        ProfileLocks.Set(c, unlocked, active.ModId, true);
        var copy = c.CreateProfile("Copy", unlocked.Id);
        var packages = c.Store.GetPackages();
        var compare = new ProfileComparison(unlocked, copy, packages);
        var transferred = compare.Transfer(new HashSet<string> { "mod:" + active.ModId });
        Assert.Equal(active.Version, Assert.Single(ProfileLocks.List(transferred, packages)).Version);
        c.SetEnabledMany(copy.Id, [old.PackageId, active.PackageId], true);
        var updated = c.Store.GetProfile(copy.Id)!;
        Assert.False(updated.IsEnabled(old.PackageId));
        Assert.True(updated.IsEnabled(active.PackageId));
        Assert.False(c.SelectedProfile.IsEnabled(active.PackageId));
    }

    [Fact]
    public void A_global_switch_off_keeps_an_existing_lock_on_the_right_build()
    {
        using var t = new TestEnv();
        var (old, active) = Legacy(t, existingLock: true);
        t.C.LibraryService.DeactivateEverywhere([old.PackageId, active.PackageId]);
        Assert.True(ModRows.Of(OverviewBuilder.Build(t.C)).IsRow(active.PackageId));
        Assert.False(t.C.SelectedProfile.IsEnabled(active.PackageId));
    }

    [Fact]
    public void A_lock_cannot_pick_an_inactive_backup_or_guess_between_two_active_versions()
    {
        using var t = new TestEnv();
        var (old, active) = Legacy(t, existingLock: true);
        var c = t.C;
        ProfileLocks.Set(c, c.SelectedProfile, active.ModId, false);
        Assert.Throws<InvalidOperationException>(() => ProfileLocks.Set(c, c.SelectedProfile, old.ModId, true, old.PackageId));
        c.SetEnabled(old.PackageId, true);
        Assert.Throws<InvalidOperationException>(() => ProfileLocks.Set(c, c.SelectedProfile, active.ModId, true, active.PackageId));
        Assert.False(c.SelectedProfile.IsLocked(active.ModId));
    }
}
