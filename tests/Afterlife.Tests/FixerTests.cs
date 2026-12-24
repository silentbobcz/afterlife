using System.Text.Json;
using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>The drop box for FIXER: packages and removal requests in fixer/inbox, answers in fixer/outbox.</summary>
public class FixerTests
{
    private static string Manifest(string id, string version = "1", string kind = "quest", int schema = 1, params string[] requires) =>
        JsonSerializer.Serialize(new { schema, kind, id, name = "Quest " + id, version, author = "fixer", requires });

    private static TestEnv Open()
    {
        var t = new TestEnv();
        t.C.Fixer.SetEnabled(true, "full", "test");
        return t;
    }

    /// <summary>Puts a zip into the inbox the way FIXER does; returns its path there.</summary>
    private static string Drop(TestEnv t, string name, params (string Path, string Content)[] files)
    {
        var inbox = t.C.Fixer.Paths.Inbox;
        Directory.CreateDirectory(inbox);
        var dest = Path.Combine(inbox, name + ".zip");
        File.Move(t.Zip(name, files), dest, overwrite: true);
        return dest;
    }

    private const string QuestPath = "archive/pc/mod/q.archive";

    private static void DropRemoval(TestEnv t, string name, string id) =>
        File.WriteAllText(Path.Combine(t.C.Fixer.Paths.Inbox, name + ".json"), JsonSerializer.Serialize(new { schema = 1, kind = "remove", id }));

    private static JsonElement ResultOf(TestEnv t, string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(t.C.Fixer.Paths.Outbox, file + ".result.json"))).RootElement;

    private static string StatusOf(TestEnv t, string file) => ResultOf(t, file).GetProperty("status").GetString()!;

    [Theory]
    [InlineData("B", false)]
    [InlineData("B", true)]
    [InlineData("A", false)]
    public void Every_quest_file_must_match_the_winner_even_when_another_mod_owns_it(string content, bool extraFiles)
    {
        using var t = Open();
        var files = new List<(string, string)> { ("fixer.json", Manifest("q")), (QuestPath, "A") };
        if (extraFiles) files.AddRange([("archive/pc/mod/a.archive", "A"), ("archive/pc/mod/z.archive", "Z")]);
        Drop(t, "q-1", files.ToArray());
        var quest = Assert.Single(t.C.Fixer.Process());
        var other = t.ImportZip("Other", (content == "A" ? "archive/pc/mod/Q.archive" : QuestPath, content));
        var key = GamePath.Parse(QuestPath).Key;
        t.C.UpdateSelected(p => p.WithEntry(other.PackageId, true).WithWinner(key, other.PackageId));
        t.ApplyOk();
        t.C.Fixer.AfterApply();

        var snapshot = Json.Deserialize<DeploymentSnapshot>(t.C.Store.GetLastGeneration()!.SnapshotJson);
        Assert.Contains(quest.PackageId!, snapshot.IncludedPackages);
        var winner = snapshot.Files.Single(f => GamePath.Parse(f.Path).Key == key);
        Assert.Equal(other.PackageId, winner.OwnerPackageId);
        Assert.Equal(content, t.Read(winner.Path));
        var result = ResultOf(t, quest.File);
        Assert.Equal(quest.PackageId, result.GetProperty("packageId").GetString());
        if (content == "A")
        {
            Assert.Equal("applied", StatusOf(t, quest.File));
            return;
        }

        Assert.Equal("imported", StatusOf(t, quest.File));
        Assert.Contains(QuestPath, result.GetProperty("message").GetString());
        t.Restart();
        t.C.SetEnabled(other.PackageId, false);
        t.C.Fixer.AfterApply(); // a profile edit has not changed the completed generation
        Assert.Equal(result.GetRawText(), ResultOf(t, quest.File).GetRawText());
        t.ApplyOk();
        t.C.Fixer.AfterApply();
        Assert.Equal("A", t.Read(QuestPath));
        Assert.Equal("applied", StatusOf(t, quest.File));
        var applied = ResultOf(t, quest.File);
        Assert.Equal(quest.PackageId, applied.GetProperty("packageId").GetString());
        t.Restart();
        t.C.Fixer.AfterApply();
        Assert.Equal(applied.GetRawText(), ResultOf(t, quest.File).GetRawText());
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("missing winner")]
    [InlineData("missing target")]
    [InlineData("changed target")]
    public void Incomplete_content_cannot_confirm_a_quest(string fault)
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q")), (QuestPath, "A"));
        var quest = Assert.Single(t.C.Fixer.Process());
        t.ApplyOk();
        var package = t.C.Store.GetPackage(quest.PackageId!)!;
        var file = Assert.Single(package.Files);
        switch (fault)
        {
            case "empty": t.C.Store.UpdatePackage(package with { Files = [] }); break;
            case "missing winner":
                t.C.Store.UpdatePackage(package with { Files = [file, file with { Target = "archive/pc/mod/missing.archive" }] });
                break;
            case "missing target": File.Delete(t.GameFile(QuestPath)); break;
            case "changed target": t.Write(QuestPath, "B"); break;
        }
        t.C.Fixer.AfterApply();
        Assert.Equal("imported", StatusOf(t, quest.File));
        Assert.NotEqual(quest.Message, ResultOf(t, quest.File).GetProperty("message").GetString());
        t.C.Store.UpdatePackage(package);
        t.Write(QuestPath, "A");
        t.C.Fixer.AfterApply();
        Assert.Equal("applied", StatusOf(t, quest.File));
    }

    [Fact]
    public void Pending_recovery_blocks_confirmation_until_the_previous_generation_is_restored()
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q")), (QuestPath, "A"));
        var quest = Assert.Single(t.C.Fixer.Process());
        t.ApplyOk();
        t.C.SetEnabled(quest.PackageId!, false);
        t.Fs.CrashAt = t.Fs.MutationCount + 1;
        Assert.Throws<SimulatedCrashException>(() => t.C.Apply());
        t.Restart();
        Assert.NotNull(t.C.Store.GetUnfinishedOperation());
        t.C.Fixer.AfterApply();
        Assert.Equal("imported", StatusOf(t, quest.File));
        Assert.True(t.C.Recover(RecoveryChoice.ReturnToPreviousGeneration).Followup.Succeeded);
        t.C.Fixer.AfterApply();
        Assert.Equal("A", t.Read(QuestPath));
        Assert.Equal("applied", StatusOf(t, quest.File));
    }

    [Fact]
    public void Only_the_latest_request_for_a_reused_package_is_confirmed()
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q")), (QuestPath, "A"));
        var first = Assert.Single(t.C.Fixer.Process());
        t.ApplyOk();
        Drop(t, "q-2", ("fixer.json", Manifest("q", "2")), (QuestPath, "A"));
        var second = Assert.Single(t.C.Fixer.Process());
        Assert.Equal(first.PackageId, second.PackageId);
        Assert.Equal("imported", StatusOf(t, first.File));
        Assert.Equal("applied", StatusOf(t, second.File));
        Assert.Equal(second.File, ResultOf(t, second.File).GetProperty("file").GetString());
    }

    [Fact]
    public void A_rejected_request_reusing_the_filename_keeps_its_own_reply()
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q")), (QuestPath, "A"));
        var first = Assert.Single(t.C.Fixer.Process());
        Drop(t, "q-1", (QuestPath, "bad request"));
        Assert.Equal("rejected", Assert.Single(t.C.Fixer.Process()).Status);
        t.ApplyOk();
        t.C.Fixer.AfterApply();
        Assert.Equal("A", t.Read(QuestPath));
        Assert.Equal("rejected", StatusOf(t, first.File));
    }

    [Fact]
    public void Identical_files_do_not_confirm_a_package_outside_the_generation()
    {
        using var t = Open();
        var other = t.ImportZip("Other", (QuestPath, "A"));
        t.C.SetEnabled(other.PackageId, true);
        t.ApplyOk();
        Drop(t, "q-1", ("fixer.json", Manifest("q")), (QuestPath, "A"));
        var quest = Assert.Single(t.C.Fixer.Process());
        t.C.Fixer.AfterApply();
        Assert.Equal("imported", StatusOf(t, quest.File));
        t.ApplyOk();
        t.C.Fixer.AfterApply();
        Assert.Equal("applied", StatusOf(t, quest.File));
    }

    [Fact]
    public void Off_by_default_and_the_inbox_is_not_read()
    {
        using var t = new TestEnv();
        Assert.False(t.C.Fixer.Enabled);
        t.C.Fixer.Announce("full", "test");
        Assert.False(Directory.Exists(t.C.Fixer.Paths.Root)); // a library that never used it gets no folder

        var zip = Drop(t, "q-1", ("fixer.json", Manifest("q")), ("archive/pc/mod/q.archive", "a"));
        Assert.Empty(t.C.Fixer.Process());
        Assert.True(File.Exists(zip));
        Assert.Empty(t.C.Store.GetPackages());
    }

    [Fact]
    public void Status_file_says_whether_the_drop_box_is_on()
    {
        using var t = new TestEnv();
        t.C.Fixer.SetEnabled(true, "offline", "1.2.3");
        var s = JsonDocument.Parse(File.ReadAllText(t.C.Fixer.Paths.Status)).RootElement;
        Assert.Equal(1, s.GetProperty("schema").GetInt32());
        Assert.True(s.GetProperty("enabled").GetBoolean());
        Assert.Equal("AFTERLIFE", s.GetProperty("app").GetString());
        Assert.Equal("offline", s.GetProperty("edition").GetString());
        Assert.Equal("1.2.3", s.GetProperty("version").GetString());
        Assert.True(Directory.Exists(t.C.Fixer.Paths.Inbox));

        t.Restart();
        Assert.True(t.C.Fixer.Enabled);
        t.C.Fixer.SetEnabled(false, "offline", "1.2.3");
        s = JsonDocument.Parse(File.ReadAllText(t.C.Fixer.Paths.Status)).RootElement;
        Assert.False(s.GetProperty("enabled").GetBoolean());
    }

    [Fact]
    public void Package_goes_to_the_library_the_selected_profile_and_the_category()
    {
        using var t = Open();
        Drop(t, "q-1",
            ("fixer.json", Manifest("q", "2026-11-20T1015", "quest", 1, Capabilities.Codeware, "framework:nope")),
            ("archive/pc/mod/q.archive", "a"), ("archive/pc/mod/q.archive.xl", "x"), ("r6/scripts/q/q.reds", "func f() {}"));
        var r = Assert.Single(t.C.Fixer.Process());
        Assert.Equal(FixerResult.Imported, r.Status);
        Assert.Contains("framework:nope", r.Message);

        var p = Assert.Single(t.C.Store.GetPackages());
        Assert.Equal("fixer-q", p.ModId);
        Assert.Equal("Quest q", p.ModName);
        Assert.Equal("2026-11-20T1015", p.Version);
        Assert.Equal(3, p.Files.Count); // fixer.json is not a game file
        Assert.True(t.C.SelectedProfile.IsEnabled(p.PackageId));
        Assert.Contains(p.Requirements, x => x.Capability == Capabilities.Codeware && x.Origin == FixerService.RequirementOrigin);

        var layout = BlockLayout.FromJson(t.C.Store.GetMeta(BlockLayout.StoreKey));
        var category = layout.CategoryIdOf(p.PackageId);
        Assert.NotNull(category);
        Assert.Equal(FixerService.CategoryName, layout.Categories.Single(c => c.Id == category).Name);

        Assert.Empty(Directory.GetFiles(t.C.Fixer.Paths.Inbox));
        Assert.True(File.Exists(Path.Combine(t.C.Fixer.Paths.Done, "q-1.zip")));
        var json = ResultOf(t, "q-1.zip");
        Assert.Equal(1, json.GetProperty("schema").GetInt32());
        Assert.Equal("q-1.zip", json.GetProperty("file").GetString());
        Assert.Equal("q", json.GetProperty("id").GetString());
        Assert.Equal("imported", json.GetProperty("status").GetString());
        Assert.Equal(p.PackageId, json.GetProperty("packageId").GetString());

        // what FIXER listed stays when the requirements are derived from the files again
        t.C.RefreshRequirements();
        var again = t.C.Store.GetPackage(p.PackageId)!.Requirements;
        Assert.Contains(again, x => x.Capability == Capabilities.Codeware && x.Origin == FixerService.RequirementOrigin);
        Assert.Contains(again, x => x.Capability == Capabilities.Redscript);
        Assert.Contains(again, x => x.Capability == Capabilities.ArchiveXl);
    }

    [Fact]
    public void A_file_still_being_written_waits()
    {
        using var t = Open();
        var zip = Drop(t, "q-1", ("fixer.json", Manifest("q")), ("archive/pc/mod/q.archive", "a"));
        File.Move(zip, zip + ".part");
        Assert.False(FixerService.HasPending(t.LibraryRoot));
        Assert.Empty(t.C.Fixer.Process());

        File.Move(zip + ".part", zip);
        Assert.True(FixerService.HasPending(t.LibraryRoot));
        Assert.Single(t.C.Fixer.Process());
        Assert.False(FixerService.HasPending(t.LibraryRoot));
        Assert.Empty(t.C.Fixer.Process());
    }

    [Fact]
    public void Identical_files_do_not_give_fixer_ownership_of_a_manual_mod()
    {
        using var t = Open();
        var a = t.ImportZip("Manual", ("archive/pc/mod/q.archive", "a"));
        t.C.SetEnabled(a.PackageId, true);
        var photo = t.C.CreateProfile("Photo", t.C.SelectedProfile.Id);
        Drop(t, "q-1", ("fixer.json", Manifest("q")), ("archive/pc/mod/q.archive", "a"));
        var quest = Assert.Single(t.C.Fixer.Process());
        Assert.Equal(FixerResult.Imported, quest.Status);
        Assert.NotEqual(a.PackageId, quest.PackageId);
        Assert.Empty(t.C.DuplicateGroups());
        DropRemoval(t, "remove-q", "q");
        t.C.Fixer.Process();
        Assert.True(t.C.SelectedProfile.IsEnabled(a.PackageId));
        Assert.True(t.C.Store.GetProfile(photo.Id)!.IsEnabled(a.PackageId));
        Assert.False(t.C.SelectedProfile.IsEnabled(quest.PackageId!));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rebuild_keeps_the_users_off_or_removed_choice(bool removed)
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q")), ("archive/pc/mod/q.archive", "a"));
        var first = Assert.Single(t.C.Fixer.Process()).PackageId!;
        if (removed) t.C.RemoveFromProfile(t.C.SelectedProfile.Id, [first]);
        else t.C.SetEnabled(first, false);
        Drop(t, "q-2", ("fixer.json", Manifest("q", "2")), ("archive/pc/mod/q.archive", "b"));
        var second = Assert.Single(t.C.Fixer.Process()).PackageId!;
        Assert.False(t.C.SelectedProfile.IsEnabled(second));
        Assert.Equal(removed, t.C.SelectedProfile.IsRemoved("fixer-q"));
    }

    [Fact]
    public void A_new_build_takes_the_place_of_the_old_one()
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q", "1")), ("archive/pc/mod/q.archive", "a"));
        t.C.Fixer.Process();
        var first = Assert.Single(t.C.Store.GetPackages());
        var photo = t.C.CreateProfile("Photo");
        t.C.SetEnabledMany(photo.Id, [first.PackageId], true);

        Drop(t, "q-2", ("fixer.json", Manifest("q", "2")), ("archive/pc/mod/q.archive", "b"));
        var r = Assert.Single(t.C.Fixer.Process());
        var second = Assert.Single(t.C.Store.GetPackages()); // the old build never reached the game: gone at once
        Assert.NotEqual(first.PackageId, second.PackageId);
        Assert.Equal(second.PackageId, r.PackageId);
        Assert.Equal("2", second.Version);
        Assert.True(t.C.SelectedProfile.IsEnabled(second.PackageId));
        Assert.True(t.C.Store.GetProfile(photo.Id)!.IsEnabled(second.PackageId));
        Assert.NotNull(BlockLayout.FromJson(t.C.Store.GetMeta(BlockLayout.StoreKey)).CategoryIdOf(second.PackageId));
    }

    [Fact]
    public void Apply_puts_the_quest_in_the_game_and_the_result_says_so()
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q", "1")), ("archive/pc/mod/q.archive", "a"));
        t.C.Fixer.Process();
        Assert.Equal("imported", StatusOf(t, "q-1.zip"));
        t.ApplyOk();
        t.C.Fixer.AfterApply();
        Assert.Equal("a", t.Read("archive/pc/mod/q.archive"));
        Assert.Equal("applied", StatusOf(t, "q-1.zip"));

        Drop(t, "q-2", ("fixer.json", Manifest("q", "2")), ("archive/pc/mod/q.archive", "b"));
        t.C.Fixer.Process();
        Assert.Equal(2, t.C.Store.GetPackages().Count); // the old build is still in the game
        Assert.Equal("imported", StatusOf(t, "q-2.zip"));
        Assert.Equal("a", t.Read("archive/pc/mod/q.archive"));

        t.ApplyOk();
        t.C.Fixer.AfterApply();
        Assert.Equal("b", t.Read("archive/pc/mod/q.archive"));
        Assert.Equal("2", Assert.Single(t.C.Store.GetPackages()).Version);
        Assert.Equal("applied", StatusOf(t, "q-2.zip"));
    }

    [Fact]
    public void An_older_build_a_profile_chose_stays_in_the_library_also_while_it_is_off()
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q", "1")), ("archive/pc/mod/q.archive", "a"));
        t.C.Fixer.Process();
        var first = Assert.Single(t.C.Store.GetPackages());
        var photo = t.C.CreateProfile("Photo").Id;
        t.ApplyOk();
        Drop(t, "q-2", ("fixer.json", Manifest("q", "2")), ("archive/pc/mod/q.archive", "b"));
        t.C.Fixer.Process();
        t.C.UseVersion(photo, first.PackageId); // listed, switched off

        t.ApplyOk();
        t.C.Fixer.AfterApply();
        Assert.Equal("b", t.Read("archive/pc/mod/q.archive"));
        Assert.NotNull(t.C.Store.GetPackage(first.PackageId));

        // once the profile goes over to the new build, the old one is a leftover
        t.C.UseVersion(photo, t.C.Store.GetPackages().Single(p => p.Version == "2").PackageId);
        t.C.Fixer.AfterApply();
        Assert.Equal("2", Assert.Single(t.C.Store.GetPackages()).Version);
    }

    [Fact]
    public void A_new_build_replaces_the_older_one_the_selected_profile_chose()
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q", "1")), ("archive/pc/mod/q.archive", "a"));
        t.C.Fixer.Process();
        var first = Assert.Single(t.C.Store.GetPackages());
        t.ApplyOk();
        Drop(t, "q-2", ("fixer.json", Manifest("q", "2")), ("archive/pc/mod/q.archive", "b"));
        t.C.Fixer.Process();
        t.C.UseVersion(t.C.SelectedProfile.Id, first.PackageId);

        Drop(t, "q-3", ("fixer.json", Manifest("q", "3")), ("archive/pc/mod/q.archive", "c"));
        var r = Assert.Single(t.C.Fixer.Process());

        Assert.True(t.C.SelectedProfile.IsEnabled(r.PackageId!));
        Assert.DoesNotContain(t.C.SelectedProfile.Entries, e => e.PackageId == first.PackageId);
    }

    [Fact]
    public void Protected_quest_can_leave_one_profile_and_still_be_restored_after_restart()
    {
        using var t = Open();
        const string path = "archive/pc/mod/q.archive";
        Drop(t, "q-1", ("fixer.json", Manifest("q")), (path, "original"));
        var id = Assert.Single(t.C.Fixer.Process()).PackageId!;
        t.ApplyOk();
        Assert.Null(RestorePoints.ExplainProtection(t.C.Store, [id]).Reason);
        var point = RestorePoints.Save(t.C, "Playable");
        var other = t.C.CreateProfile("Keep", point.Profile.Id);
        t.C.SelectProfile(point.Profile.Id);
        t.C.Store.SetMeta("hunter.protected", Json.Serialize(new[] { id }));
        var both = RestorePoints.ExplainProtection(t.C.Store, [id]);
        Assert.True(both.Hunting);
        Assert.Contains("Playable", both.Reason);
        Assert.Contains("Crash Hunter", both.Reason);
        t.C.Store.SetMeta("hunter.protected", "");
        var saved = RestorePoints.ExplainProtection(t.C.Store, [id]);
        Assert.False(saved.Hunting);
        Assert.Equal("Protected by restore point Playable.", saved.Reason);
        Assert.Single(t.C.DeleteEverywhere([id]).Kept);
        t.C.RemoveFromProfile(point.Profile.Id, [id]);
        Assert.Equal("original", t.Read(path));
        t.ApplyOk();
        t.Restart();
        Assert.Null(t.Read(path));
        Assert.True(t.C.Store.GetProfile(other.Id)!.IsEnabled(id));
        Assert.True(t.C.SelectedProfile.IsRemoved("fixer-q"));
        var restored = Assert.Single(RestorePoints.List(t.C.Store));
        RestorePoints.CreateCopy(t.C, RestorePoints.Review(t.C, restored.Profile, restored), "Recovered");
        t.ApplyOk();
        Assert.Equal("original", t.Read(path));
    }

    [Fact]
    public void Removal_switches_the_quest_off_everywhere_and_apply_takes_it_out()
    {
        using var t = Open();
        Drop(t, "q-1", ("fixer.json", Manifest("q", "1")), ("archive/pc/mod/q.archive", "a"));
        t.C.Fixer.Process();
        var p = Assert.Single(t.C.Store.GetPackages());
        var photo = t.C.CreateProfile("Photo");
        t.C.SetEnabledMany(photo.Id, [p.PackageId], true);
        t.ApplyOk();

        DropRemoval(t, "remove-q-1", "q");
        var r = Assert.Single(t.C.Fixer.Process());
        Assert.Equal(FixerResult.Removed, r.Status);
        Assert.Contains("APPLY CHANGES", r.Message);
        Assert.False(t.C.SelectedProfile.IsEnabled(p.PackageId));
        Assert.False(t.C.Store.GetProfile(photo.Id)!.IsEnabled(p.PackageId));
        Assert.Single(t.C.Store.GetPackages()); // stays in the library
        Assert.Equal("a", t.Read("archive/pc/mod/q.archive"));
        t.ApplyOk();
        Assert.Null(t.Read("archive/pc/mod/q.archive"));

        // a quest AFTERLIFE never had is not on either: FIXER may forget it
        DropRemoval(t, "remove-zzz-1", "zzz");
        r = Assert.Single(t.C.Fixer.Process());
        Assert.Equal(FixerResult.Removed, r.Status);
        Assert.Null(r.PackageId);

        // the same build sent again is the same package, switched on again
        Drop(t, "q-2", ("fixer.json", Manifest("q", "1")), ("archive/pc/mod/q.archive", "a"));
        r = Assert.Single(t.C.Fixer.Process());
        Assert.Equal(FixerResult.Imported, r.Status);
        Assert.Equal(p.PackageId, Assert.Single(t.C.Store.GetPackages()).PackageId);
        Assert.True(t.C.SelectedProfile.IsEnabled(p.PackageId));
    }

    [Fact]
    public void What_cannot_be_read_is_rejected_and_leaves_the_inbox()
    {
        using var t = Open();
        Drop(t, "nomanifest", ("archive/pc/mod/a.archive", "a"));
        Drop(t, "schema2", ("fixer.json", Manifest("q", "1", "quest", 2)), ("archive/pc/mod/a.archive", "a"));
        Drop(t, "badid", ("fixer.json", Manifest("Bad Id")), ("archive/pc/mod/a.archive", "a"));
        Drop(t, "badkind", ("fixer.json", Manifest("q", "1", "remove")), ("archive/pc/mod/a.archive", "a"));
        Drop(t, "nofiles", ("fixer.json", Manifest("empty")), ("readme.txt", "hi"));
        File.WriteAllText(Path.Combine(t.C.Fixer.Paths.Inbox, "remove-broken.json"), "{ not json");

        var results = t.C.Fixer.Process();
        Assert.Equal(6, results.Count);
        Assert.All(results, r => Assert.Equal(FixerResult.Rejected, r.Status));
        Assert.Empty(t.C.Store.GetPackages());
        Assert.Empty(Directory.GetFiles(t.C.Fixer.Paths.Inbox));
        Assert.Equal(6, Directory.GetFiles(t.C.Fixer.Paths.Done).Length);
        Assert.Contains("schema 2", ResultOf(t, "schema2.zip").GetProperty("message").GetString());
        Assert.Equal("rejected", StatusOf(t, "remove-broken.json"));
    }

    [Fact]
    public void With_mods_off_selected_the_quest_only_waits_in_the_library()
    {
        using var t = Open();
        t.C.SelectProfile(ProfileState.ModsOffId);
        Drop(t, "q-1", ("fixer.json", Manifest("q")), ("archive/pc/mod/q.archive", "a"));
        var r = Assert.Single(t.C.Fixer.Process());
        Assert.Equal(FixerResult.Imported, r.Status);
        Assert.Contains("Select a profile", r.Message);
        var p = Assert.Single(t.C.Store.GetPackages());
        Assert.False(t.C.Store.GetProfile("street")!.IsEnabled(p.PackageId));
    }
}
