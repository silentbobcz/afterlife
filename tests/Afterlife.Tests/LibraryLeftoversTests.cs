using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class LibraryLeftoversTests
{
    private const string Lost = "pkg-0123456789ab";
    private const string Other = "pkg-ba9876543210";

    /// <summary>A package folder nothing in the store knows about, as a crash or a blocked delete would leave it.</summary>
    internal static string MakeFolder(TestEnv env, string id, params (string Path, string Content)[] files)
    {
        var root = env.C.Library.PackageRoot(id);
        Directory.CreateDirectory(Path.Combine(root, "files"));
        foreach (var (path, content) in files)
        {
            var file = Path.Combine(root, "files", path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, content);
        }
        return root;
    }

    /// <summary>The finder as it looks eleven minutes from now: what the test just wrote is old enough.</summary>
    internal static LibraryLeftovers Later(TestEnv env) =>
        new(env.C.Library, env.C.Store, env.C.GameRoot) { Now = () => DateTimeOffset.UtcNow.AddMinutes(11) };

    private static LibraryLeftovers RightNow(TestEnv env) => new(env.C.Library, env.C.Store, env.C.GameRoot);

    [Fact]
    public void A_folder_with_a_record_is_never_listed()
    {
        using var env = new TestEnv();
        var mod = env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        MakeFolder(env, Lost, ("archive/pc/mod/lost_one.archive", "12345"));

        var found = Assert.Single(Later(env).Find());
        Assert.Equal(Lost, found.Id);
        Assert.Equal("lost_one", found.Name);
        Assert.Equal(5, found.Bytes);

        // asking for the folder of a real mod by name deletes nothing either
        var result = Later(env).Delete(new[] { mod.PackageId });
        Assert.Empty(result.Deleted);
        Assert.Single(result.Kept);
        Assert.True(File.Exists(env.C.Library.PackageFile(mod.PackageId, mod.Files[0].StoredPath)));
    }

    [Fact]
    public void A_record_matches_its_folder_whatever_the_case_of_the_name()
    {
        using var env = new TestEnv();
        var mod = env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var upper = "pkg-" + Lost[4..].ToUpperInvariant();
        var root = MakeFolder(env, upper, ("archive/pc/mod/x.archive", "x"));
        env.C.Store.AddPackage(mod with { PackageId = Lost, ModId = "mod-other" });

        Assert.Empty(Later(env).Find());
        Assert.Empty(Later(env).Delete(new[] { upper }).Deleted);
        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public void A_folder_a_profile_still_names_is_not_a_leftover()
    {
        using var env = new TestEnv();
        env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var root = MakeFolder(env, Lost, ("archive/pc/mod/x.archive", "x"));
        var profile = env.C.SelectedProfile;
        env.C.Store.SaveProfile(profile with { Entries = profile.Entries.Append(new ProfileEntry(Lost, false)).ToList() });

        Assert.Empty(Later(env).Find());
        Assert.Empty(Later(env).Delete(new[] { Lost }).Deleted);
        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public void A_young_folder_is_skipped()
    {
        using var env = new TestEnv();
        env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var root = MakeFolder(env, Lost, ("archive/pc/mod/x.archive", "x"));

        Assert.Empty(RightNow(env).Find());
        var result = RightNow(env).Delete(new[] { Lost });
        Assert.Empty(result.Deleted);
        Assert.Single(result.Kept);
        Assert.True(Directory.Exists(root));

        Assert.Single(Later(env).Find());
    }

    [Fact]
    public void Only_folders_named_like_packages_are_looked_at()
    {
        using var env = new TestEnv();
        env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var copy = MakeFolder(env, Lost + " - Copy", ("archive/pc/mod/x.archive", "x"));
        var own = MakeFolder(env, "my backup", ("notes.txt", "x"));

        Assert.Empty(Later(env).Find());
        Assert.Empty(Later(env).Delete(new[] { Lost + " - Copy", "my backup", "..", "." }).Deleted);
        Assert.True(Directory.Exists(copy));
        Assert.True(Directory.Exists(own));
        Assert.True(Directory.Exists(env.C.Library.Packages));
    }

    [Fact]
    public void Without_a_store_nothing_is_listed_or_deleted()
    {
        using var env = new TestEnv();
        env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var root = MakeFolder(env, Lost, ("archive/pc/mod/x.archive", "x"));
        var blind = new LibraryLeftovers(env.C.Library, null, env.C.GameRoot) { Now = () => DateTimeOffset.UtcNow.AddMinutes(11) };

        Assert.Empty(blind.Find());
        var result = blind.Delete(new[] { Lost });
        Assert.Empty(result.Deleted);
        Assert.Single(result.Kept);
        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public void A_store_that_knows_none_of_the_folders_lists_nothing()
    {
        // an empty or foreign database next to somebody's mods: every folder would look like a leftover
        using var env = new TestEnv();
        var root = MakeFolder(env, Lost, ("archive/pc/mod/x.archive", "x"));
        MakeFolder(env, Other, ("archive/pc/mod/y.archive", "y"));

        Assert.Empty(Later(env).Find());
        Assert.Empty(Later(env).Delete(new[] { Lost, Other }).Deleted);
        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public void Nothing_is_listed_or_deleted_while_the_install_is_locked()
    {
        using var env = new TestEnv();
        env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var root = MakeFolder(env, Lost, ("archive/pc/mod/x.archive", "x"));

        using (InstallLock.Acquire(env.C.Library, env.C.GameRoot))
        {
            Assert.Empty(Later(env).Find());
            var result = Later(env).Delete(new[] { Lost });
            Assert.Empty(result.Deleted);
            Assert.Single(result.Kept);
            Assert.True(Directory.Exists(root));
        }
        Assert.Single(Later(env).Find());
    }

    [Fact]
    public void Delete_checks_again_and_keeps_a_folder_recorded_since_the_list()
    {
        using var env = new TestEnv();
        var mod = env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var root = MakeFolder(env, Lost, ("archive/pc/mod/x.archive", "x"));
        var gone = MakeFolder(env, Other, ("archive/pc/mod/y.archive", "y"));
        var listed = Later(env).Find().Select(f => f.Id).ToList();
        Assert.Equal(2, listed.Count);

        // between the list and the click the folder gets its record
        env.C.Store.AddPackage(mod with { PackageId = Lost, ModId = "mod-late" });
        var result = Later(env).Delete(listed);

        Assert.Equal(Other, Assert.Single(result.Deleted).Id);
        var kept = Assert.Single(result.Kept);
        Assert.Equal(Lost, kept.Id);
        Assert.False(kept.InUse);
        Assert.True(File.Exists(Path.Combine(root, "files", "archive", "pc", "mod", "x.archive")));
        Assert.False(Directory.Exists(gone));
    }

    [Fact]
    public void A_folder_held_by_another_program_is_reported_and_kept_whole()
    {
        using var env = new TestEnv();
        env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var root = MakeFolder(env, Lost, ("archive/pc/mod/a_first.archive", "1"), ("r6/scripts/held/main.reds", "2"));
        var free = MakeFolder(env, Other, ("archive/pc/mod/y.archive", "yy"));
        var held = Path.Combine(root, "files", "r6", "scripts", "held", "main.reds");
        var first = Path.Combine(root, "files", "archive", "pc", "mod", "a_first.archive");
        File.SetAttributes(first, File.GetAttributes(first) | FileAttributes.ReadOnly); // as an import stores it

        using (new FileStream(held, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var result = Later(env).Delete(new[] { Lost, Other });
            var kept = Assert.Single(result.Kept);
            Assert.Equal(Lost, kept.Id);
            Assert.True(kept.InUse);
            Assert.Equal(Other, Assert.Single(result.Deleted).Id);
            Assert.Equal(2, result.Freed);
        }
        // not half deleted: the file nobody held is still there
        Assert.True(File.Exists(first));
        Assert.True(File.Exists(held));
        Assert.False(Directory.Exists(free));

        // once the other program lets go, the same click works (read-only files included)
        var again = Later(env).Delete(new[] { Lost });
        Assert.Empty(again.Kept);
        Assert.Equal(Lost, Assert.Single(again.Deleted).Id);
        Assert.False(Directory.Exists(root));
        Assert.Empty(Later(env).Find());
    }

    [Fact]
    public void A_link_inside_a_folder_is_never_followed()
    {
        using var env = new TestEnv();
        env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var root = MakeFolder(env, Lost, ("archive/pc/mod/x.archive", "x"));
        var outside = Path.Combine(env.Root, "outside");
        Directory.CreateDirectory(outside);
        var precious = Path.Combine(outside, "precious.txt");
        File.WriteAllText(precious, "keep me");
        try { Directory.CreateSymbolicLink(Path.Combine(root, "files", "link"), outside); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; } // links need a privilege on this machine

        Assert.Empty(Later(env).Find());
        var result = Later(env).Delete(new[] { Lost });
        Assert.Empty(result.Deleted);
        Assert.Single(result.Kept);
        Assert.True(File.Exists(precious));
        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public void An_interrupted_change_that_waits_for_recovery_lists_nothing()
    {
        using var env = new TestEnv();
        var mod = env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        var root = MakeFolder(env, Lost, ("archive/pc/mod/x.archive", "x"));
        env.C.SetEnabled(mod.PackageId, true);
        env.Fs.CrashAt = env.Fs.MutationCount + 1;
        Assert.Throws<SimulatedCrashException>(() => env.C.Apply());
        env.Restart();
        Assert.NotNull(env.C.PendingRecovery);

        Assert.Empty(Later(env).Find());
        Assert.Empty(Later(env).Delete(new[] { Lost }).Deleted);
        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public void The_name_comes_from_the_files_or_is_missing()
    {
        using var env = new TestEnv();
        env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        MakeFolder(env, Lost, ("mods/night_city/info.json", "{ \"name\": \"Night City Lights\", \"version\": \"2.4\" }"));
        MakeFolder(env, Other, ("readme.txt", "nothing that names a mod"));

        var found = Later(env).Find().ToDictionary(f => f.Id);
        Assert.Equal("Night City Lights 2.4", found[Lost].Name);
        Assert.Null(found[Other].Name);
    }
}

// Even tests outside this collection write to the same static log during imports and deployments.
[CollectionDefinition("activity log", DisableParallelization = true)]
public sealed class ActivityLogCollection { }

[Collection("activity log")] // switches the one static log
public class LibraryLeftoversLogTests
{
    [Fact]
    public void Every_deleted_and_every_kept_folder_goes_to_the_activity_log()
    {
        using var env = new TestEnv();
        env.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        const string gone = "pkg-0123456789ab", stays = "pkg-ba9876543210";
        LibraryLeftoversTests.MakeFolder(env, gone, ("archive/pc/mod/x.archive", "x"));
        var held = Path.Combine(LibraryLeftoversTests.MakeFolder(env, stays, ("archive/pc/mod/y.archive", "y")), "files", "archive", "pc", "mod", "y.archive");
        var (oldDir, oldOn) = (ActivityLog.Directory, ActivityLog.Enabled);
        try
        {
            ActivityLog.Directory = Path.Combine(env.Root, "logs");
            ActivityLog.Enabled = true;
            using (new FileStream(held, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                LibraryLeftoversTests.Later(env).Delete(new[] { gone, stays });
            var text = File.ReadAllText(ActivityLog.CurrentFile);
            Assert.Contains($"deleted leftover folder {gone}", text);
            Assert.Contains($"kept leftover folder {stays} (in use by another program)", text);
        }
        finally
        {
            ActivityLog.Enabled = oldOn;
            ActivityLog.Directory = oldDir;
        }
    }
}
