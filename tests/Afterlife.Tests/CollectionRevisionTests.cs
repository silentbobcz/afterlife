using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class CollectionRevisionTests
{
    private static CollectionRecord Install(TestEnv t, out PackageManifest mod)
    {
        mod = t.ImportZip("Main", ("archive/pc/mod/a.archive", "v1"));
        t.C.SetEnabled(mod.PackageId, true);
        var rev = CollectionTests.Api();
        var record = new CollectionRecord(rev with { Items = [rev.Items.First()] }, t.C.SelectedProfile.Id,
            new Dictionary<string, string> { ["file:11"] = mod.PackageId }, [], [], true, DateTimeOffset.UtcNow);
        CollectionStore.Save(t.C.Store, record);
        return record;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_independent_profile_keeps_its_package_when_a_collection_leaves(bool enabled)
    {
        using var t = new TestEnv();
        var r = Install(t, out var mod);
        var photo = t.C.CreateProfile("Photo", t.C.SelectedProfile.Id);
        t.C.SetEnabledMany(photo.Id, [mod.PackageId], enabled);
        var (remove, keep) = CollectionLogic.RemovalPlan(r, [r], OverviewBuilder.Build(t.C));
        Assert.Empty(remove);
        Assert.Contains("Photo", Assert.Single(keep).KeptBecause);
    }

    [Fact]
    public void A_cancelled_or_damaged_replacement_does_not_change_the_live_collection_or_either_profile()
    {
        using var t = new TestEnv();
        var r = Install(t, out var old);
        t.C.UpdateSelected(p => p.WithWinner("mod/a", old.PackageId).WithOverride(old.PackageId, "framework:other"));
        var photo = t.C.CreateProfile("Photo", t.C.SelectedProfile.Id);
        var next = r.Revision with { Revision = 4, Items = [r.Revision.Items.First() with { FileId = "12" }] };
        var staged = CollectionRevision.Stage(t.C, r, next);
        Assert.False(CollectionRevision.Complete(t.C, r.Slug));
        Assert.True(t.C.SelectedProfile.IsEnabled(old.PackageId));

        var replacement = t.ImportZip("Next", ("archive/pc/mod/a.archive", "v2"));
        CollectionRevision.Save(t.C.Store, staged with { PackageOf = new Dictionary<string, string> { ["file:12"] = replacement.PackageId } });
        Assert.Equal(replacement.PackageId, Assert.Single(CollectionRevision.StagedPackages(t.C.Store)));
        var path = t.C.Library.PackageFile(replacement.PackageId, replacement.Files.Single().StoredPath);
        File.SetAttributes(path, FileAttributes.Normal);
        File.WriteAllText(path, "XX");
        Assert.Throws<InvalidOperationException>(() => CollectionRevision.Complete(t.C, r.Slug));
        Assert.True(t.C.SelectedProfile.IsEnabled(old.PackageId));
        Assert.Equal(r.Revision.Revision, CollectionStore.Load(t.C.Store, r.Slug)!.Revision.Revision);
        File.WriteAllText(path, "v2");
        Assert.True(CollectionRevision.Complete(t.C, r.Slug));
        Assert.True(t.C.SelectedProfile.IsEnabled(replacement.PackageId));
        Assert.Equal(replacement.PackageId, t.C.SelectedProfile.PathWinners["mod/a"]);
        Assert.Equal(replacement.PackageId, Assert.Single(t.C.SelectedProfile.Overrides).PackageId);
        Assert.False(t.C.SelectedProfile.IsEnabled(old.PackageId));
        Assert.True(t.C.Store.GetProfile(photo.Id)!.IsEnabled(old.PackageId));
        Assert.NotNull(t.C.Store.GetPackage(old.PackageId));
        Assert.Null(CollectionRevision.Pending(t.C.Store, r.Slug));
        Assert.Empty(CollectionRevision.StagedPackages(t.C.Store));
    }

    [Fact]
    public void One_collection_cannot_switch_another_collections_version_in_the_same_profile()
    {
        using var t = new TestEnv();
        var r = Install(t, out var old);
        CollectionStore.Save(t.C.Store, r with { Revision = r.Revision with { Slug = "other" } });
        var revision = r.Revision with { Revision = 4, Items = [r.Revision.Items.First() with { FileId = "12" }] };
        var staged = CollectionRevision.Stage(t.C, r, revision);
        var next = t.C.Import(new ImportRequest(t.Zip("new", ("archive/pc/mod/a.archive", "v2")),
            "Main", "2", ExistingModId: old.ModId)).Package!;
        CollectionRevision.Save(t.C.Store, staged with { PackageOf = new Dictionary<string, string> { ["file:12"] = next.PackageId } });
        Assert.Throws<InvalidOperationException>(() => CollectionRevision.Complete(t.C, r.Slug));
        Assert.True(t.C.SelectedProfile.IsEnabled(old.PackageId));
        Assert.False(t.C.SelectedProfile.IsEnabled(next.PackageId));
        Assert.Equal(r.Revision.Revision, CollectionStore.Load(t.C.Store, r.Slug)!.Revision.Revision);
    }

    [Fact]
    public void A_lock_taken_during_a_download_prevents_a_revision_from_dropping_the_mod()
    {
        using var t = new TestEnv();
        var r = Install(t, out var old);
        var next = r.Revision with { Revision = 4, Items = [] };
        CollectionRevision.Stage(t.C, r, next);
        t.C.UpdateSelected(p => p with { LockedModIds = [old.ModId] });
        Assert.Throws<InvalidOperationException>(() => CollectionRevision.Complete(t.C, r.Slug));
        Assert.True(t.C.SelectedProfile.IsEnabled(old.PackageId));
        Assert.Throws<InvalidOperationException>(() => CollectionRevision.Stage(t.C, r, next));
    }

    [Fact]
    public void An_add_on_from_the_same_page_keeps_the_main_file_on()
    {
        using var t = new TestEnv();
        var r = Install(t, out var main);
        var addon = t.ImportZip("Addon", ("archive/pc/mod/b.archive", "b"));
        t.C.Store.UpdatePackage(main with { NexusModId = "101", NexusFileId = "11" });
        t.C.Store.UpdatePackage(addon with { NexusModId = "101", NexusFileId = "12" });
        var rev = r.Revision with { Revision = 4, Items = [r.Revision.Items[0], r.Revision.Items[0] with { FileId = "12" }] };
        var diff = CollectionLogic.Diff(r.Revision, rev);
        Assert.Single(diff.Added);
        Assert.Empty(diff.Updated);
        CollectionRevision.Stage(t.C, r, rev);
        Assert.True(CollectionRevision.Complete(t.C, r.Slug));
        Assert.True(t.C.SelectedProfile.IsEnabled(main.PackageId));
        Assert.True(t.C.SelectedProfile.IsEnabled(addon.PackageId));
    }
}
