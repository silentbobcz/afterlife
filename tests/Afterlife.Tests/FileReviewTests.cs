using Afterlife.Core;
using Afterlife.Infrastructure;
using System.Text.Json;

namespace Afterlife.Tests;

public class FileReviewTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static PackageManifest Add(TestEnv t, string mod, string file, string? existing = null, string? content = null)
    {
        var path = t.Zip(file, ($"archive/pc/mod/{mod}.archive", content ?? file));
        return t.C.Import(new ImportRequest(path, "Mod " + mod, "1.5.9", existing, NexusModId: mod, NexusFileId: file)).Package!;
    }

    [Theory]
    [InlineData("v1.5.9 - Requires Cyberpunk 2077 2.51 (use another file for 2.50).", "2.5", GameSupport.Unsupported)]
    [InlineData("v1.5.9 - Cyberpunk 2077 2.50 ONLY (2.51 players use main).", "2.5", GameSupport.Supported)]
    [InlineData("For game version 2.51\n<br />* fixes", "2.51", GameSupport.Supported)]
    [InlineData("For game version 2.51", "2.50", GameSupport.Unverified)]
    [InlineData("Requires CP2077 2.51+", "2.50", GameSupport.Unverified)]
    [InlineData("Does not work on game version 2.51", "2.51", GameSupport.Unverified)]
    [InlineData("Requires CP2077 2.51.", null, GameSupport.Unverified)]
    [InlineData("Requires CP2077 2.50.", "2.51", GameSupport.Unverified)]
    [InlineData("CP2077 2.50 ONLY", "2.51", GameSupport.Unsupported)]
    [InlineData("For game version 2.51 (not supported on 2.51 yet)", "2.51", GameSupport.Unverified)]
    [InlineData("For game version 2.51\nDoes not work on 2.51", "2.51", GameSupport.Unverified)]
    [InlineData("For game version 2.51 (2.50 only)", "2.51", GameSupport.Unverified)]
    [InlineData("For game version 2.51<br />Only compatible with 2.50.", "2.51", GameSupport.Unverified)]
    [InlineData("For game version 2.51\n<b>Doesn't</b> work on 2.51.", "2.51", GameSupport.Unverified)]
    [InlineData("For game version 2.51\nUnsupported on 2.51", "2.51", GameSupport.Unverified)]
    [InlineData("Requires CP2077 2.51. For 2.50, use v1.5.9 in Old Files.", "2.51", GameSupport.Supported)]
    [InlineData("For game version 2.51<br />* Key binding settings no longer close the game on 2.51.", "2.51", GameSupport.Supported)]
    public void Read_only_clear_file_claims(string text, string? game, GameSupport result)
    {
        var file = new NexusFile("100", "Mod", "1.5.9", "MAIN", 0, null) { Description = text };
        var evidence = FileEvidence.Of(file, [file], Now);
        Assert.Equal(result, FileEvidence.Check(evidence, null, game, Now).Support);
        Assert.Equal(GameSupport.Unverified, FileEvidence.Check(evidence, null, game, Now.AddDays(8)).Support);
    }

    [Fact]
    public void Confirmed_file_and_same_version_alternative_remain_distinct_after_restart_and_switch()
    {
        using var t = new TestEnv();
        var a = Add(t, "30", "1");
        var b = Add(t, "40", "2");
        var d = Add(t, "40", "4", b.ModId, "2");
        Assert.NotEqual(b.PackageId, d.PackageId);
        Assert.Empty(t.C.DuplicateGroups());
        var rule = new FileRule(new("30", "1"), "author notes", Now, [[new("40", "2"), new("40", "3")]], "Save outside first.");
        var file = Path.Combine(t.LibraryRoot, "file-requirements.json");
        File.WriteAllText(file, Json.Serialize(new[] { rule }));
        t.C.UpdateSelected(p => p.WithEntry(a.PackageId, true).WithEntry(b.PackageId, true));
        t.ApplyOk();
        var profile = t.C.SelectedProfile.Id;
        var other = t.C.CreateProfile("Keep", profile);
        t.C.UseVersion(profile, d.PackageId);
        t.Restart();
        var preview = OverviewBuilder.Build(t.C);
        string RuleOf(InstallOverview view) => view.Mods.Single(m => m.Package.PackageId == a.PackageId).FileChecks.Last();
        Assert.Contains("library match", RuleOf(preview));
        Assert.Contains("selected no match (40/#4)", RuleOf(preview));
        Assert.Contains("in game match (40/#2)", RuleOf(preview));
        Assert.Contains("after APPLY no match", RuleOf(preview));
        Assert.True(t.C.Profiles.Single(p => p.Id == other.Id).IsEnabled(b.PackageId));
        t.C.UseVersion(profile, b.PackageId);
        Assert.Contains("after APPLY match", RuleOf(OverviewBuilder.Build(t.C)));
        t.C.UpdateSelected(p => p.WithEntry(a.PackageId, false));
        Assert.Contains(OverviewBuilder.Build(t.C).ReviewLines, l => l.Contains("Save outside first."));
        File.WriteAllText(file, Json.Serialize(new[] { rule with { CheckedAt = Now.AddDays(-10) } }));
        Assert.Contains("stale", RuleOf(OverviewBuilder.Build(t.C)));
        File.WriteAllText(file, "[null]");
        Assert.Contains(OverviewBuilder.Build(t.C).ReviewLines, l => l.Contains("Could not verify"));
    }

    [Fact]
    public void Page_empty_is_not_a_failed_query_and_title_is_only_a_hint()
    {
        using var t = new TestEnv();
        Add(t, "4885", "185709");
        t.Write("archive/pc/ep1/expansion.archive", "fake");
        using var doc = JsonDocument.Parse("""
            {"data":{"mod":{"legacyModRequirementsEnabled":true,"modRequirements":{"nexusRequirements":{"nodes":[]}}},
            "modFiles":[{"modId":4885,"fileId":185709,"name":"Mod Settings v0.2.38 for 2.50","version":"0.2.38","date":1795983925},
            {"modId":4885,"fileId":191439,"name":"Mod Settings","description":"For game version 2.51","date":1797272864}]}}
            """);
        var details = NexusPageDetails.Parse(doc.RootElement, "4885");
        var page = new NexusModInfo("4885", "Mod Settings", null, null, null, 0, 0, null, [], Now)
            { Files = details.Files, RequirementsKnown = details.Known };
        NexusInfo.Save(t.C.Store, page);
        var overview = OverviewBuilder.Build(t.C);
        Assert.Contains("archive files detected", overview.GameDetails);
        var row = Assert.Single(overview.Mods);
        Assert.Contains("none listed", row.RequirementsEvidence);
        Assert.Equal(GameSupport.Unverified, row.Patch.Support);
        Assert.Contains("name suggests 2.50", row.Patch.Reason);
        Assert.Equal(GameSupport.Supported, FileEvidence.Check(page.Files["191439"], null, "2.51", DateTimeOffset.UtcNow).Support);
        using var failure = JsonDocument.Parse("""{"errors":[{}],"data":{"mod":null}}""");
        Assert.False(NexusPageDetails.Parse(failure.RootElement, "4885").Known);
        NexusInfo.Save(t.C.Store, page with { RequirementsKnown = false });
        Assert.Contains("unverified", Assert.Single(OverviewBuilder.Build(t.C).Mods).RequirementsEvidence);
        using var replaced = JsonDocument.Parse("""
            {"data":{"mod":{"legacyModRequirementsEnabled":false,"modRequirements":{"nexusRequirements":{"nodes":[{"modId":100}]}}}}}
            """);
        var disabled = NexusPageDetails.Parse(replaced.RootElement, "4885");
        Assert.True(disabled.LegacyDisabled);
        Assert.Empty(disabled.Requirements);
    }

    [Fact]
    public void Update_follows_replacement_and_reports_date_tag_conflict_without_promoting_old_tag()
    {
        using var doc = JsonDocument.Parse("""
            {"files":[{"file_id":198183,"name":"StreetCameras 1.9.3","version":"4","uploaded_timestamp":1798652495},
            {"file_id":199081,"name":"StreetCameras 1.11.4","version":"1","uploaded_timestamp":1798799233}],
            "file_updates":[{"old_file_id":198183,"new_file_id":199081}]}
            """);
        var page = NexusClient.ParseFiles("42810", doc.RootElement);
        var update = NexusUpdates.Find(page, "198183", "4", Now)!;
        Assert.Equal("199081", update.FileId);
        Assert.Contains("tag 4", update.Evidence!.Conflict);
        Assert.Contains("2027-01-01", update.Evidence.Label);
        Assert.Contains("2026-12-30", update.Evidence.Label);
        Assert.Null(NexusUpdates.Find(page, "199081", "1", Now));
    }
}
