using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class QuarantineRestoreTests
{
    private const string Big = "archive/pc/mod/Big.archive";
    private const string Deep = "r6/scripts/Old/deep/a.reds";
    private const string One = "archive/pc/mod/one.archive";
    private const string Two = "archive/pc/mod/two.archive";
    private const string Three = "archive/pc/mod/three.archive";
    private const string RestoreTemp = ".afl-restore.tmp";

    private static GamePath[] Paths(params string[] paths) => paths.Select(p => GamePath.Parse(p)).ToArray();

    private static string StoredFile(Quarantine q, string batchId, string path) =>
        Path.Combine(q.Root, batchId, "files", path.Replace('/', Path.DirectorySeparatorChar));

    private static string ManifestFile(Quarantine q, string batchId) => Path.Combine(q.Root, batchId, "manifest.json");

    private static bool HasBatchFolders(Quarantine q) => Directory.Exists(q.Root) && Directory.EnumerateDirectories(q.Root).Any();

    [Fact]
    public void On_the_same_volume_a_file_comes_back_by_rename_without_a_read()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        t.Write(Deep, "script");
        var before = t.Tree();
        var fs = new CountingFileOps(t.Fs);
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), fs);
        var removed = q.Remove(t.Game, Paths(Big, Deep), "Old");
        Assert.Equal(2, removed.Moved);
        var hashes = fs.Hashes;

        var back = q.Restore(t.Game, removed.BatchId!);

        Assert.Equal(2, back.Moved);
        Assert.Empty(back.Skipped);
        Assert.Equal(hashes, fs.Hashes); // nothing is read on the way back
        Assert.Equal(0, fs.Copies);
        Assert.Equal(0, fs.Deletes);
        Assert.Equal(before, t.Tree());
        Assert.Empty(q.List());
        Assert.False(HasBatchFolders(q));
    }

    [Fact]
    public void When_the_rename_is_refused_the_file_comes_back_by_a_verified_copy()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        var before = t.Tree();
        var fs = new CountingFileOps(t.Fs);
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), fs, (_, _, _) => false);
        var removed = q.Remove(t.Game, Paths(Big), "Old");
        var (hashes, copies) = (fs.Hashes, fs.Copies);

        var back = q.Restore(t.Game, removed.BatchId!);

        Assert.Equal(1, back.Moved);
        Assert.Equal(hashes + 1, fs.Hashes); // the copy is read once more to compare it with the manifest
        Assert.Equal(copies + 1, fs.Copies);
        Assert.Equal(before, t.Tree());
        Assert.False(HasBatchFolders(q));
    }

    [Fact]
    public void A_stored_file_that_no_longer_matches_the_manifest_does_not_come_back()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        t.Write(Deep, "script");
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs);
        var removed = q.Remove(t.Game, Paths(Big, Deep), "Old");
        // another size: the rename is not even tried; the same size: the forced copy path finds the other content
        File.WriteAllText(StoredFile(q, removed.BatchId!, Big), "something much longer");
        File.WriteAllText(StoredFile(q, removed.BatchId!, Deep), "SCRIPT");

        var copying = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs,
            (source, target, meta) => !source.EndsWith("a.reds", StringComparison.Ordinal) && SameVolumeMove.TryRename(source, target, meta));
        var back = copying.Restore(t.Game, removed.BatchId!);

        Assert.Equal(0, back.Moved);
        Assert.Equal(new[] { Big, Deep }, back.Skipped);
        Assert.Null(t.Read(Big));
        Assert.Null(t.Read(Deep));
        Assert.False(File.Exists(t.GameFile(Big) + RestoreTemp));
        Assert.False(File.Exists(t.GameFile(Deep) + RestoreTemp));
        Assert.True(File.Exists(StoredFile(q, removed.BatchId!, Big)));
        Assert.True(File.Exists(StoredFile(q, removed.BatchId!, Deep)));
        Assert.Equal(2, Assert.Single(q.List()).Pending);
    }

    [Fact]
    public void An_occupied_target_in_the_game_is_skipped_and_the_rest_comes_back()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        t.Write(Deep, "script");
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs);
        var removed = q.Remove(t.Game, Paths(Big, Deep), "Old");
        t.Write(Big, "new one");

        var back = q.Restore(t.Game, removed.BatchId!);

        Assert.Equal(1, back.Moved);
        Assert.Equal(new[] { Big }, back.Skipped);
        Assert.Equal("new one", t.Read(Big));
        Assert.Equal("script", t.Read(Deep));
        Assert.Equal("big mod", File.ReadAllText(StoredFile(q, removed.BatchId!, Big)));
        var batch = Assert.Single(q.List());
        Assert.Equal(1, batch.Pending);

        // once the place is free the stored file goes back
        File.Delete(t.GameFile(Big));
        Assert.Equal(1, q.Restore(t.Game, batch.Id).Moved);
        Assert.Equal("big mod", t.Read(Big));
        Assert.Empty(q.List());
    }

    [Fact]
    public void A_target_that_appears_during_the_restore_is_not_overwritten()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        var lib = new LibraryPaths(t.LibraryRoot);
        var removed = new Quarantine(lib, t.Fs).Remove(t.Game, Paths(Big), "Old");
        // the newcomer lands after the restore looked at the target: the rename refuses, and so does the copy path
        var q = new Quarantine(lib, t.Fs, (source, target, meta) =>
        {
            File.WriteAllText(target, "somebody else");
            return SameVolumeMove.TryRename(source, target, meta);
        });

        var back = q.Restore(t.Game, removed.BatchId!);

        Assert.Equal(0, back.Moved);
        Assert.Equal(new[] { Big }, back.Skipped);
        Assert.Equal("somebody else", t.Read(Big));
        Assert.False(File.Exists(t.GameFile(Big) + RestoreTemp));
        Assert.Equal("big mod", File.ReadAllText(StoredFile(q, removed.BatchId!, Big)));
        Assert.Equal(1, Assert.Single(q.List()).Pending);
    }

    [Fact]
    public void A_file_already_back_in_the_game_is_settled_instead_of_skipped()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        var before = t.Tree();
        // the copy path stopped after the file went back and before the stored copy was deleted: it is in both places
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs);
        var removed = q.Remove(t.Game, Paths(Big), "Old");
        t.Write(Big, "big mod");

        var back = q.Restore(t.Game, removed.BatchId!);

        Assert.Equal(0, back.Moved);
        Assert.Empty(back.Skipped);
        Assert.Equal(before, t.Tree());
        Assert.Empty(q.List());
        Assert.False(HasBatchFolders(q));
    }

    [Fact]
    public void A_restore_cut_short_leaves_each_file_in_one_place_and_the_next_one_finishes()
    {
        using var t = new TestEnv();
        t.Write(One, "1");
        t.Write(Two, "2");
        t.Write(Three, "3");
        var before = t.Tree();
        var lib = new LibraryPaths(t.LibraryRoot);
        var q = new Quarantine(lib, t.Fs);
        var removed = q.Remove(t.Game, Paths(One, Two, Three), "Manual");
        Assert.Equal(3, removed.Moved);
        var id = removed.BatchId!;
        var manifestBefore = File.ReadAllText(ManifestFile(q, id));

        var calls = 0;
        var crashing = new Quarantine(lib, t.Fs, (source, target, meta) =>
            ++calls == 2 ? throw new SimulatedCrashException("rename") : SameVolumeMove.TryRename(source, target, meta));
        Assert.Throws<SimulatedCrashException>(() => crashing.Restore(t.Game, id));

        // one went back, two did not: each file is in exactly one place
        Assert.Equal("1", t.Read(One));
        Assert.False(File.Exists(StoredFile(q, id, One)));
        Assert.Null(t.Read(Two));
        Assert.True(File.Exists(StoredFile(q, id, Two)));
        Assert.Null(t.Read(Three));
        Assert.True(File.Exists(StoredFile(q, id, Three)));
        Assert.Equal(2, Assert.Single(q.List()).Pending);

        // a power loss would not even have written that: the manifest on disk still says nothing went back
        File.WriteAllText(ManifestFile(q, id), manifestBefore);
        Assert.Equal(3, Assert.Single(q.List()).Pending);

        var back = q.Restore(t.Game, id);

        Assert.Equal(2, back.Moved);
        Assert.Empty(back.Skipped);
        Assert.Equal(before, t.Tree());
        Assert.Empty(q.List());
        Assert.False(HasBatchFolders(q));
    }

    [Fact]
    public void The_manifest_is_replaced_whole_and_leaves_no_temp_file()
    {
        using var t = new TestEnv();
        t.Write(One, "1");
        t.Write(Two, "2");
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs);
        var removed = q.Remove(t.Game, Paths(One, Two), "Manual");
        t.Write(One, "new one");

        q.Restore(t.Game, removed.BatchId!);

        Assert.False(File.Exists(ManifestFile(q, removed.BatchId!) + ".tmp"));
        var batch = Assert.Single(q.List());
        Assert.Equal(new[] { false, true }, batch.Files.Select(f => f.Restored).ToArray());
    }
}
