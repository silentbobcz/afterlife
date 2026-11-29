using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>What a restore from Removed reports about the files it skipped, and how it keeps its manifest on the way.</summary>
public class RestoreReportTests
{
    private const string Missing = "archive/pc/mod/Big.archive";
    private const string Damaged = "archive/pc/mod/two.archive";
    private const string Taken = "archive/pc/mod/one.archive";
    private const string Fine = "r6/scripts/Old/deep/a.reds";

    private static GamePath[] Paths(params string[] paths) => paths.Select(p => GamePath.Parse(p)).ToArray();

    private static string StoredFile(Quarantine q, string batchId, string path) =>
        Path.Combine(q.Root, batchId, "files", path.Replace('/', Path.DirectorySeparatorChar));

    [Fact]
    public void Each_skipped_file_carries_its_reason()
    {
        using var t = new TestEnv();
        t.Write(Missing, "big mod");
        t.Write(Damaged, "two");
        t.Write(Taken, "one");
        t.Write(Fine, "script");
        // the copy path, so that a stored copy of the right size and the wrong content is read and found out
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs, (_, _, _) => false);
        var removed = q.Remove(t.Game, Paths(Missing, Damaged, Taken, Fine), "Old");
        Assert.Equal(4, removed.Moved);
        Assert.Empty(removed.SkippedWhy);
        File.Delete(StoredFile(q, removed.BatchId!, Missing));
        File.WriteAllText(StoredFile(q, removed.BatchId!, Damaged), "TWO");
        t.Write(Taken, "new one");

        var back = q.Restore(t.Game, removed.BatchId!);

        Assert.Equal(1, back.Moved);
        Assert.Equal(new[] { Missing, Damaged, Taken }, back.Skipped);
        Assert.Equal(
            new[]
            {
                new SkippedRestore(Missing, RestoreSkip.StoredCopyBad),
                new SkippedRestore(Damaged, RestoreSkip.StoredCopyBad),
                new SkippedRestore(Taken, RestoreSkip.PlaceTaken),
            },
            back.SkippedWhy);
        Assert.Null(t.Read(Missing));
        Assert.Null(t.Read(Damaged));
        Assert.Equal("new one", t.Read(Taken));
        Assert.Equal("script", t.Read(Fine));
        // the batch stays in the list with what did not go back
        Assert.Equal(3, Assert.Single(q.List()).Pending);

        Assert.Equal(
            $"Restored 1 file. Skipped 1 because a file with the same name is in the game now: {Taken}. " +
            $"Skipped 2 because their stored copies are missing or damaged: {Missing}, {Damaged}.",
            back.RestoreMessage("Old"));
    }

    [Fact]
    public void A_missing_stored_copy_is_not_reported_as_a_file_in_the_game()
    {
        using var t = new TestEnv();
        t.Write(Missing, "big mod");
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs);
        var removed = q.Remove(t.Game, Paths(Missing), "Old");
        File.Delete(StoredFile(q, removed.BatchId!, Missing));

        var back = q.Restore(t.Game, removed.BatchId!);

        Assert.Equal(0, back.Moved);
        Assert.Equal(new SkippedRestore(Missing, RestoreSkip.StoredCopyBad), Assert.Single(back.SkippedWhy));
        Assert.Equal($"Restored 0 files. Skipped 1 because its stored copy is missing or damaged: {Missing}.", back.RestoreMessage("Old"));
    }

    [Fact]
    public void The_message_names_at_most_three_paths_of_each_kind()
    {
        var taken = Enumerable.Range(1, 5).Select(i => $"archive/pc/mod/t{i}.archive").ToList();
        var bad = new[] { "r6/scripts/x.reds" };
        var result = new RemovalResult("batch", 120, taken.Concat(bad).ToList())
        {
            SkippedWhy = taken.Select(p => new SkippedRestore(p, RestoreSkip.PlaceTaken))
                .Concat(bad.Select(p => new SkippedRestore(p, RestoreSkip.StoredCopyBad))).ToList(),
        };

        Assert.Equal(
            "Restored 120 files. Skipped 5 because files with the same names are in the game now: " +
            "archive/pc/mod/t1.archive, archive/pc/mod/t2.archive, archive/pc/mod/t3.archive and 2 more. " +
            "Skipped 1 because its stored copy is missing or damaged: r6/scripts/x.reds.",
            result.RestoreMessage("Old"));
        Assert.Equal("Old is back in the game.", new RemovalResult("batch", 3, []).RestoreMessage("Old"));
    }

    [Fact]
    public void A_large_restore_writes_its_manifest_along_the_way()
    {
        using var t = new TestEnv();
        var count = Quarantine.ManifestEvery + 50;
        var files = Enumerable.Range(0, count).Select(i => $"archive/pc/mod/f{i:000}.archive").ToArray();
        foreach (var f in files) t.Write(f, "x");
        var before = t.Tree();

        string? manifest = null;
        var calls = 0;
        int? restoredOnDisk = null;
        // the rename of file 201 looks at the manifest on disk: the first 200 must be written down by then
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs, (source, target, meta) =>
        {
            if (manifest is not null && ++calls == Quarantine.ManifestEvery + 1)
                restoredOnDisk = Json.Deserialize<RemovedBatch>(File.ReadAllText(manifest)).Files.Count(f => f.Restored);
            return SameVolumeMove.TryRename(source, target, meta);
        });
        var removed = q.Remove(t.Game, Paths(files), "Many");
        Assert.Equal(count, removed.Moved);
        manifest = Path.Combine(q.Root, removed.BatchId!, "manifest.json");

        var back = q.Restore(t.Game, removed.BatchId!);

        Assert.Equal(count, back.Moved);
        Assert.Empty(back.Skipped);
        Assert.Equal(Quarantine.ManifestEvery, restoredOnDisk);
        Assert.Equal(before, t.Tree());
        Assert.Empty(q.List());
    }
}
