using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class UpdateBatchTests
{
    private static readonly ProfileState Street = ProfileState.Create("a", "Street");
    private static readonly ProfileState Photo = ProfileState.Create("b", "Photo");

    [Fact]
    public void Separate_runs_capture_implicit_choices_and_only_apply_the_profiles_that_changed()
    {
        var ids = new List<string> { Photo.Id };
        var web = new UpdateBatch(Street, 2, ids, website: true);
        ids.Clear();
        var dropped = new UpdateBatch(Street, 2, [Street.Id]);
        dropped.Changes.Add(("x", "", "", [Street.Id]));
        web.Changes.Add(("x", "", "", [Photo.Id]));
        Assert.Equal([Photo.Id], web.Targets);
        Assert.Equal(UpdateApply.None, web.ApplyFor(Street, true, 2));
        Assert.Equal(UpdateApply.Confirm, dropped.ApplyFor(Street, true, 3));
        Assert.Equal(UpdateApply.None, dropped.ApplyFor(Photo, true, 3));
        Assert.Equal(UpdateApply.None, dropped.ApplyFor(Street, false, 3));
        var direct = new UpdateBatch(Street, 0, [Street.Id, Photo.Id]);
        direct.Changes.Add(("x", "", "", [Photo.Id]));
        Assert.Equal(UpdateApply.None, direct.ApplyFor(Street, true, 2));
        direct.Changes.Add(("y", "", "", [Street.Id]));
        Assert.Equal(UpdateApply.Automatic, direct.ApplyFor(Street, true, 2));
        Assert.Equal(UpdateApply.Confirm, direct.ApplyFor(Street.WithEntry("another", true), true, 2));
    }

    [Fact]
    public void A_page_is_for_one_file_and_has_one_outcome_even_when_two_versions_wait_for_it()
    {
        var batch = new UpdateBatch(Street, 0, [Street.Id]);
        var file = new NexusUpdate("1", "2", "v2", "A", true, DateTimeOffset.UtcNow);
        var queue = new UpdateWebQueue(batch, [("A", file, "old"), ("A", file, "older"),
            ("B", file with { FileId = "3" }, "b"), ("C", file with { ModId = "2" }, "c")]);
        var link = new NxmLink(NxmLink.Cyberpunk, "1", "2", null, null);
        var page = queue.Current!;
        Assert.Equal(3, queue.Left);
        Assert.Equal(["old", "older"], page.PackageIds);
        Assert.False(queue.Begin(link with { FileId = "3" }));
        Assert.False(queue.Begin(link with { ModId = "2" }));
        Assert.True(queue.Begin(link));
        Assert.False(queue.Begin(link));
        Assert.False(queue.Finish(page, UpdateFileResult.Skipped));
        Assert.True(queue.Finish(page, UpdateFileResult.Arrived));
        Assert.False(queue.Finish(page, UpdateFileResult.Skipped));
        Assert.True(queue.Finish(queue.Current!, UpdateFileResult.Skipped));
        Assert.True(queue.Begin(link with { ModId = "2" }));
        Assert.True(queue.Finish(queue.Current!, UpdateFileResult.Failed));
        Assert.Null(queue.Current);
        Assert.Equal([UpdateFileResult.Arrived, UpdateFileResult.Skipped, UpdateFileResult.Failed],
            queue.Results.Select(o => o.Result));
    }

    [Fact]
    public void A_disabled_locked_version_survives_bulk_updates_collection_switches_and_cleanup()
    {
        using var t = new TestEnv();
        var c = t.C;
        var old = t.ImportZip("Mod", ("archive/pc/mod/mod.archive", "v1"));
        c.SetEnabled(old.PackageId, true);
        var street = c.SelectedProfile;
        var photo = c.CreateProfile("Photo", street.Id);
        c.Store.SaveProfile(photo.WithEntry(old.PackageId, false) with { LockedModIds = [old.ModId] });
        var next = c.Import(new ImportRequest(t.Zip("Mod2", ("archive/pc/mod/mod.archive", "v2")),
            "Mod", "2.0", ExistingModId: old.ModId, NexusFileId: "22")).Package!;
        c.ReplaceVersion(old.PackageId, next.PackageId);
        c.ReplaceVersionIn(old.PackageId, next.PackageId, [photo.Id]);
        CollectionSwitch.SwitchOn(c, photo.Id, [next.PackageId]);
        c.SetEnabledMany(photo.Id, [next.PackageId], true);
        var saved = c.Store.GetProfile(photo.Id)!;
        Assert.True(saved.IsLocked(old.ModId));
        Assert.True(ProfileUpdates.Has(saved, old.PackageId));
        Assert.False(saved.IsEnabled(old.PackageId));
        Assert.False(ProfileUpdates.Has(saved, next.PackageId));
        Assert.True(c.SelectedProfile.IsEnabled(next.PackageId));
        Assert.Throws<InvalidOperationException>(() => c.UseVersion(photo.Id, next.PackageId));
        Assert.Contains("locked in Photo", Assert.Single(c.DeleteEverywhere([old.PackageId]).Kept).Reason);
        Assert.Contains("locked in Photo", Assert.Single(c.DeleteFromLibrary([old.PackageId]).Kept).Reason);
        Assert.True(ProfileUpdates.Has(c.Store.GetProfile(photo.Id)!, old.PackageId));
        Assert.Empty(OldVersions.Surplus(c.Store.GetPackages(), c.Profiles, new HashSet<string>(), _ => false,
            new HashSet<string>(), new HashSet<string> { old.ModId }, 0));
        c.Store.SaveProfile(saved with { LockedModIds = [] });
        c.ReplaceVersionIn(old.PackageId, next.PackageId, [photo.Id]);
        Assert.True(ProfileUpdates.Has(c.Store.GetProfile(photo.Id)!, next.PackageId));
    }
}
