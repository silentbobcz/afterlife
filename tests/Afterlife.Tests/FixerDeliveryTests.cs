using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class FixerDeliveryTests
{
    private const string Target = "archive/pc/mod/q.archive";
    private const string FileName = "q-1.zip";

    private static TestEnv Open()
    {
        var t = new TestEnv();
        t.C.Fixer.SetEnabled(true, "full", "test");
        return t;
    }

    private static string Drop(TestEnv t, string value = "A", string file = FileName)
    {
        var dest = Path.Combine(t.C.Fixer.Paths.Inbox, file);
        File.Move(t.Zip("input", ("fixer.json", """{"schema":1,"id":"q","kind":"quest"}"""), (Target, value)), dest, true);
        return dest;
    }

    private static string Reply(TestEnv t, string file = FileName) => Path.Combine(t.C.Fixer.Paths.Outbox, file + ".result.json");
    private static FixerResult Read(TestEnv t, string file = FileName) => Json.Deserialize<FixerResult>(File.ReadAllText(Reply(t, file)));
    private static FixerResult Last(TestEnv t) => Json.Deserialize<FixerResult>(t.C.Store.GetMeta("fixer.last:q")!);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Applied_survives_a_locked_reply_and_restart_with_an_empty_inbox(bool newer)
    {
        using var t = Open();
        Drop(t);
        var first = Assert.Single(t.C.Fixer.Process());
        FixerResult applied;
        // Unix allows replacing an open file. Block the atomic writer's temporary path there.
        var tmp = Reply(t) + ".tmp";
        if (!OperatingSystem.IsWindows()) Directory.CreateDirectory(tmp);
        using (OperatingSystem.IsWindows() ? File.Open(Reply(t), FileMode.Open, FileAccess.Read, FileShare.Read) : null)
        {
            t.ApplyOk();
            t.C.Fixer.AfterApply();
            Assert.Equal(first, Read(t));
            applied = Last(t);
            Assert.Equal("applied", applied.Status);
            Assert.Empty(Directory.GetFiles(t.C.Fixer.Paths.Inbox));
            Assert.True(FixerService.HasPending(t.LibraryRoot));
            t.Restart();
            Assert.Empty(t.C.Fixer.Process());
            Assert.Equal(first, Read(t));
            if (newer)
            {
                Drop(t, "B", "q-2.zip");
                Assert.Single(t.C.Fixer.Process());
                t.ApplyOk();
                t.C.Fixer.AfterApply();
                Assert.Equal("applied", Read(t, "q-2.zip").Status);
            }
        }
        if (!OperatingSystem.IsWindows()) Directory.Delete(tmp);
        var latest = Last(t);
        t.Restart();
        Assert.Empty(t.C.Fixer.Process());
        Assert.Equal(applied, Read(t));
        Assert.Equal(latest, Last(t));
        Assert.Equal(newer ? "B" : "A", t.Read(Target));
        Assert.False(FixerService.HasPending(t.LibraryRoot));
        t.C.Fixer.AfterApply();
        Assert.Equal(applied, Read(t));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Interrupted_delivery_or_archive_never_reexecutes_the_request(bool blockReply)
    {
        using var t = Open();
        var input = Drop(t);
        var bytes = File.ReadAllBytes(input);
        var paths = t.C.Fixer.Paths;
        var blocked = blockReply ? paths.Outbox : paths.Done;
        Directory.Move(blocked, blocked + ".saved");
        File.WriteAllText(blocked, "occupied");
        var first = Assert.Single(t.C.Fixer.Process());
        Assert.Equal(bytes, File.ReadAllBytes(input));
        if (!blockReply) Assert.Equal(first, Read(t));
        t.C.SetEnabled(first.PackageId!, false);
        t.Restart();
        t.C.Fixer.Announce("full", "test");
        Assert.True(FixerService.HasPending(t.LibraryRoot));
        Assert.Empty(t.C.Fixer.Process());
        Assert.Equal(bytes, File.ReadAllBytes(input));
        t.C.Fixer.SetEnabled(false, "full", "test");
        t.Restart();
        File.Delete(blocked);
        Directory.Move(blocked + ".saved", blocked);
        Assert.Empty(t.C.Fixer.Process());
        Assert.True(File.Exists(input));
        t.C.Fixer.SetEnabled(true, "full", "test");
        Assert.Empty(t.C.Fixer.Process());
        Assert.Equal(first, Read(t));
        Assert.False(File.Exists(input));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(paths.Done, FileName)));
        File.WriteAllBytes(input, bytes);
        t.Restart();
        Assert.Empty(t.C.Fixer.Process());
        Assert.Equal(first, Read(t));
        Assert.False(t.C.SelectedProfile.IsEnabled(first.PackageId!));
        Assert.Single(t.C.Store.GetPackages());
        Assert.False(FixerService.HasPending(t.LibraryRoot));
    }

    [Fact]
    public void Locked_input_prevents_the_move_but_not_the_receipt_or_a_later_request()
    {
        if (!OperatingSystem.IsWindows()) return; // Windows sharing rules prohibit the rename
        using var t = Open();
        var input = Drop(t);
        var bytes = File.ReadAllBytes(input);
        FixerResult first;
        using (File.Open(input, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            first = Assert.Single(t.C.Fixer.Process());
            Assert.Equal(first, Read(t));
            Assert.Equal(bytes, File.ReadAllBytes(input));
            t.Restart();
            Drop(t, "B", "q-2.zip");
            var second = Assert.Single(t.C.Fixer.Process());
            Assert.Equal("q-2.zip", second.File);
        }
        t.Restart();
        Assert.Empty(t.C.Fixer.Process());
        Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(t.C.Fixer.Paths.Done, FileName)));
        Assert.Equal(first, Read(t));
        Assert.Equal("q-2.zip", Last(t).File);
        t.ApplyOk();
        Assert.Equal("B", t.Read(Target));
    }

    [Fact]
    public void Pending_confirmation_survives_retention_and_an_exclusive_lock()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var t = Open();
        Drop(t);
        Assert.Single(t.C.Fixer.Process());
        var data = File.ReadAllBytes(Drop(t, "B"));
        var first = Assert.Single(t.C.Fixer.Process());
        var archived = Assert.Single(Directory.GetFiles(t.C.Fixer.Paths.Done), path => Path.GetFileName(path).StartsWith(FileName + ".", StringComparison.Ordinal));
        Assert.Equal(data, File.ReadAllBytes(archived));
        File.SetLastWriteTimeUtc(archived, DateTime.UtcNow.AddDays(-1));
        using (File.Open(Reply(t), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            t.ApplyOk();
            t.C.Fixer.AfterApply();
            for (var i = 0; i < 21; i++) File.WriteAllText(Path.Combine(t.C.Fixer.Paths.Inbox, $"remove-x-{i}.json"), "{}");
            Assert.Equal(21, t.C.Fixer.Process().Count);
            Assert.Equal(data, File.ReadAllBytes(archived));
            Assert.Equal("applied", Last(t).Status);
        }
        t.Restart();
        Assert.Empty(t.C.Fixer.Process());
        Assert.Equal(Last(t), Read(t));
        Assert.Equal(first.PackageId, Last(t).PackageId);
    }

    [Fact]
    public void A_new_name_for_the_same_bytes_gets_a_distinct_receipt()
    {
        using var t = Open();
        Drop(t);
        var first = Assert.Single(t.C.Fixer.Process());
        t.ApplyOk();
        File.Copy(Path.Combine(t.C.Fixer.Paths.Done, FileName), Path.Combine(t.C.Fixer.Paths.Inbox, "q-2.zip"));
        var next = Assert.Single(t.C.Fixer.Process());
        Assert.True(next.Status == "imported", next.Message);
        Assert.Equal(first.PackageId, next.PackageId);
        Assert.Equal("applied", Read(t, next.File).Status);
        Assert.Equal(first, Read(t));
    }

    [Fact]
    public void Replayed_removal_does_not_switch_off_a_later_reinstall()
    {
        using var t = Open();
        Drop(t);
        var first = Assert.Single(t.C.Fixer.Process());
        t.ApplyOk();
        t.C.Fixer.AfterApply();
        const string remove = "remove-q-1.json";
        var input = Path.Combine(t.C.Fixer.Paths.Inbox, remove);
        const string json = """{"schema":1,"id":"q","kind":"remove"}""";
        File.WriteAllText(input, json);
        var removed = Assert.Single(t.C.Fixer.Process());
        Assert.Equal("removed", removed.Status);
        Assert.Equal("A", t.Read(Target));
        Drop(t, "A", "q-2.zip");
        Assert.Single(t.C.Fixer.Process());
        var latest = Last(t);
        File.WriteAllText(input, json);
        t.Restart();
        Assert.Empty(t.C.Fixer.Process());
        Assert.True(t.C.SelectedProfile.IsEnabled(first.PackageId!));
        Assert.Equal(latest, Last(t));
        Assert.Equal(removed, Read(t, remove));
    }

    [Fact]
    public void Changed_bytes_with_identical_name_length_and_time_are_a_new_request()
    {
        using var t = Open();
        var input = Drop(t);
        var original = File.ReadAllBytes(input);
        var written = File.GetLastWriteTimeUtc(input);
        var first = Assert.Single(t.C.Fixer.Process());
        Drop(t, "B");
        File.SetLastWriteTimeUtc(input, written);
        Assert.Equal(original.Length, new FileInfo(input).Length);
        var second = Assert.Single(t.C.Fixer.Process());
        Assert.NotEqual(first.PackageId, second.PackageId);
        File.WriteAllBytes(input, original);
        t.Restart();
        Assert.Empty(t.C.Fixer.Process());
        Assert.Equal(second, Read(t));
        t.ApplyOk();
        Assert.Equal("B", t.Read(Target));
    }

    [Fact]
    public void Pruning_a_rejection_cannot_resurrect_a_previous_request_under_that_name()
    {
        using var t = Open();
        Drop(t);
        Assert.Single(t.C.Fixer.Process());
        File.WriteAllText(Path.Combine(t.C.Fixer.Paths.Inbox, FileName), "bad zip");
        Assert.Equal("rejected", Assert.Single(t.C.Fixer.Process()).Status);
        File.SetLastWriteTimeUtc(Reply(t), DateTime.UtcNow.AddDays(-1));
        for (var i = 0; i < 21; i++) File.WriteAllText(Path.Combine(t.C.Fixer.Paths.Inbox, $"remove-x-{i}.json"), "{}");
        Assert.Equal(21, t.C.Fixer.Process().Count);
        Assert.False(File.Exists(Reply(t)));
        t.Restart();
        t.ApplyOk();
        t.C.Fixer.AfterApply();
        Assert.False(File.Exists(Reply(t)));
    }
}
