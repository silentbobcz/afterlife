using System.Net;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class AppUpdateCheckTests
{
    /// <summary>Answers every request with one status and body and remembers what was asked; never reaches GitHub.</summary>
    private sealed class FakeGitHub(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private sealed class Throwing(Exception ex) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromException<HttpResponseMessage>(ex);
    }

    private static string Release(string tag, bool draft = false, bool pre = true) =>
        "{\"tag_name\":\"" + tag + "\",\"html_url\":\"https://github.com/silentbobcz/afterlife/releases/tag/" + tag + "\",\"draft\":" + (draft ? "true" : "false")
        + ",\"prerelease\":" + (pre ? "true" : "false") + "}";

    private static AppUpdateCheck Check(HttpMessageHandler handler) => new(new GitHubReleaseSource(new HttpClient(handler)));

    [Theory]
    [InlineData("1.0.0-beta.9", "1.0.0-beta.10")]
    [InlineData("1.0.0-beta.10", "1.0.0")]
    [InlineData("1.0.0-beta.9", "1.0.0")]
    [InlineData("1.0.0-alpha.4", "1.0.0-beta.1")]
    [InlineData("1.0.0-beta", "1.0.0-beta.1")]
    [InlineData("1.0.0", "1.0.1")]
    [InlineData("1.9.0", "1.10.0")]
    [InlineData("v1.0.0-beta.8", "1.0.0-beta.9")]
    public void Versions_compare_by_semver(string older, string newer)
    {
        var a = SemVersion.TryParse(older)!;
        var b = SemVersion.TryParse(newer)!;
        Assert.True(a.CompareTo(b) < 0);
        Assert.True(b.CompareTo(a) > 0);
    }

    [Fact]
    public void A_tag_with_or_without_v_and_build_metadata_is_the_same_version()
    {
        Assert.Equal(0, SemVersion.TryParse("v1.0.0-beta.8")!.CompareTo(SemVersion.TryParse("1.0.0-beta.8+abc")));
        Assert.Equal("1.0.0-beta.8", SemVersion.TryParse("V1.0.0-beta.8")!.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData("v1.0")]
    [InlineData("1.0.0.0")]
    [InlineData("1.0.0-")]
    [InlineData("1.0.0-beta..1")]
    [InlineData("1.x.0")]
    public void A_broken_tag_is_no_version(string tag) => Assert.Null(SemVersion.TryParse(tag));

    [Fact]
    public async Task A_newer_pre_release_is_found_and_broken_tags_and_drafts_are_skipped()
    {
        var json = "[" + string.Join(",", Release("v1.0.0-beta.12", draft: true), Release("nightly"), Release("v1.0.0-beta.10"), Release("1.0.0-beta.9"),
            Release("v1.0.0-beta.7")) + "]";
        var handler = new FakeGitHub(HttpStatusCode.OK, json);
        var result = await Check(handler).CheckAsync("1.0.0-beta.8");
        Assert.Equal(AppUpdateOutcome.Newer, result.Outcome);
        Assert.Equal("1.0.0-beta.10", result.Version);
        Assert.Equal("https://github.com/silentbobcz/afterlife/releases/tag/v1.0.0-beta.10", result.Url);
        var req = Assert.Single(handler.Asked);
        Assert.Equal(GitHubReleaseSource.ReleasesApi, req.RequestUri!.AbsoluteUri);
        Assert.Contains("AFTERLIFE/1.0.0-beta.8", req.Headers.UserAgent.ToString());
        Assert.Null(req.Headers.Authorization);
    }

    [Fact]
    public void Drafts_are_left_out_of_the_list()
    {
        var list = GitHubReleaseSource.Parse("[" + Release("v2.0.0", draft: true) + "," + Release("v1.0.0") + "]");
        Assert.Equal("v1.0.0", Assert.Single(list).Tag);
    }

    [Fact]
    public async Task Only_release_tags_with_v_are_offered_and_a_test_build_is_skipped()
    {
        var withNext = "[" + string.Join(",", Release("v1.0.0-beta.9"), Release("1.0.0-beta.OAUTH2.1"), Release("v1.0.0-beta.10")) + "]";
        var result = await Check(new FakeGitHub(HttpStatusCode.OK, withNext)).CheckAsync("1.0.0-beta.9");
        Assert.Equal(AppUpdateOutcome.Newer, result.Outcome);
        Assert.Equal("1.0.0-beta.10", result.Version);

        var withoutNext = "[" + string.Join(",", Release("v1.0.0-beta.9"), Release("1.0.0-beta.OAUTH2.1")) + "]";
        Assert.Equal(AppUpdateOutcome.Newest, (await Check(new FakeGitHub(HttpStatusCode.OK, withoutNext)).CheckAsync("1.0.0-beta.9")).Outcome);
        Assert.Equal("v1.0.0-beta.9", Assert.Single(GitHubReleaseSource.Parse(withoutNext)).Tag);
    }

    [Theory]
    [InlineData("v1.0.0-beta.9", true)]
    [InlineData("v1.0.0", true)]
    [InlineData("1.0.0-beta.OAUTH2.1", false)]
    [InlineData("1.0.0-beta.9", false)]
    [InlineData("V1.0.0", false)]
    [InlineData("vnext", false)]
    [InlineData("v", false)]
    [InlineData(null, false)]
    public void A_release_tag_is_v_and_a_version(string? tag, bool release) => Assert.Equal(release, GitHubReleaseSource.IsReleaseTag(tag));

    [Fact]
    public void A_stored_test_build_is_not_shown()
    {
        var stored = new AppSettings((string?)null)
        {
            NewerAppVersion = "1.0.0-beta.OAUTH2.1",
            NewerAppVersionUrl = "https://github.com/silentbobcz/afterlife/releases/tag/1.0.0-beta.OAUTH2.1",
        };
        Assert.Null(AppUpdateCheck.KnownNewer(stored, "1.0.0-beta.9"));
        var release = stored with { NewerAppVersion = "1.0.0-beta.10", NewerAppVersionUrl = "https://github.com/silentbobcz/afterlife/releases/tag/v1.0.0-beta.10" };
        Assert.Equal("1.0.0-beta.10", AppUpdateCheck.KnownNewer(release, "1.0.0-beta.9")?.Version);
    }

    [Fact]
    public async Task The_newest_version_is_reported_when_nothing_is_newer()
    {
        var result = await Check(new FakeGitHub(HttpStatusCode.OK, "[" + Release("v1.0.0-beta.8") + "," + Release("v1.0.0-beta.7") + "]")).CheckAsync("1.0.0-beta.8");
        Assert.Equal(AppUpdateOutcome.Newest, result.Outcome);
        Assert.Null(result.Version);
    }

    [Fact]
    public void A_page_outside_github_falls_back_to_the_list_of_releases()
    {
        Assert.Equal(GitHubReleaseSource.ReleasesPage, GitHubReleaseSource.SafeUrl("https://example.com/x"));
        Assert.Equal(GitHubReleaseSource.ReleasesPage, GitHubReleaseSource.SafeUrl("http://github.com/x"));
        Assert.Equal(GitHubReleaseSource.ReleasesPage, GitHubReleaseSource.SafeUrl(null));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "[]")]
    [InlineData(HttpStatusCode.TooManyRequests, "[]")]
    [InlineData(HttpStatusCode.InternalServerError, "oops")]
    [InlineData(HttpStatusCode.OK, "{\"message\":\"odd\"}")]
    [InlineData(HttpStatusCode.OK, "not json")]
    public async Task A_failure_returns_unknown(HttpStatusCode status, string body)
    {
        var result = await Check(new FakeGitHub(status, body)).CheckAsync("1.0.0-beta.8");
        Assert.Equal(AppUpdateOutcome.Unknown, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
    }

    [Fact]
    public async Task No_network_and_a_timeout_return_unknown()
    {
        var offline = await Check(new Throwing(new HttpRequestException("no route"))).CheckAsync("1.0.0-beta.8");
        var slow = await Check(new Throwing(new TaskCanceledException())).CheckAsync("1.0.0-beta.8");
        Assert.Equal(AppUpdateOutcome.Unknown, offline.Outcome);
        Assert.Equal(AppUpdateOutcome.Unknown, slow.Outcome);
    }

    [Fact]
    public async Task A_build_without_a_release_version_returns_unknown_without_asking()
    {
        var handler = new FakeGitHub(HttpStatusCode.OK, "[]");
        Assert.Equal(AppUpdateOutcome.Unknown, (await Check(handler).CheckAsync("dev")).Outcome);
        Assert.Empty(handler.Asked);
    }

    [Fact]
    public void The_check_at_start_runs_at_most_once_in_24_hours()
    {
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        Assert.True(AppUpdateCheck.Due(null, now));
        Assert.False(AppUpdateCheck.Due(now.AddHours(-23), now));
        Assert.True(AppUpdateCheck.Due(now.AddHours(-24), now));
        Assert.True(AppUpdateCheck.Due(now.AddDays(3), now)); // the clock moved back
    }

    [Fact]
    public void The_check_is_on_by_default_in_the_full_edition_and_off_in_offline()
    {
        var fresh = new AppSettings((string?)null);
        Assert.True(fresh.AppVersionCheckOn(offline: false));
        Assert.False(fresh.AppVersionCheckOn(offline: true));
        Assert.True((fresh with { CheckAppVersion = true }).AppVersionCheckOn(offline: true));
        Assert.False((fresh with { CheckAppVersion = false }).AppVersionCheckOn(offline: false));
    }

    [Fact]
    public void A_known_newer_release_is_remembered_until_this_build_catches_up()
    {
        var now = DateTimeOffset.Now;
        var found = AppUpdateCheck.Remember(new AppSettings((string?)null), new AppUpdateResult(AppUpdateOutcome.Newer, "1.0.0-beta.9", GitHubReleaseSource.ReleasesPage), now);
        Assert.Equal(now, found.AppVersionCheckedAt);
        Assert.Equal("1.0.0-beta.9", AppUpdateCheck.KnownNewer(found, "1.0.0-beta.8")?.Version);
        Assert.Null(AppUpdateCheck.KnownNewer(found, "1.0.0-beta.9"));
        Assert.Null(AppUpdateCheck.Remember(found, AppUpdateResult.Newest(), now).NewerAppVersion);
        var failed = AppUpdateCheck.Remember(found, AppUpdateResult.Unknown("no connection"), now.AddDays(2));
        Assert.Equal(now, failed.AppVersionCheckedAt); // a failed check is tried again at the next start
        Assert.Equal("1.0.0-beta.9", failed.NewerAppVersion);
    }

    [Fact]
    public void The_new_settings_survive_a_save_and_load()
    {
        var at = new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
        var s = new AppSettings("lib") { CheckAppVersion = false, AppVersionCheckedAt = at, NewerAppVersion = "1.0.0", NewerAppVersionUrl = GitHubReleaseSource.ReleasesPage };
        var back = Json.Deserialize<AppSettings>(Json.Serialize(s));
        Assert.False(back.CheckAppVersion);
        Assert.Equal(at, back.AppVersionCheckedAt);
        Assert.Equal("1.0.0", back.NewerAppVersion);
        Assert.Null(Json.Deserialize<AppSettings>("{\"libraryRoot\":\"lib\"}").CheckAppVersion);
    }

    [Fact]
    public void The_first_run_setup_keeps_the_result_of_a_version_check_saved_meanwhile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "afterlife-tests", "settings-" + Guid.NewGuid().ToString("N")[..8]);
        var file = Path.Combine(dir, "settings.json");
        try
        {
            // the version check at start saves its result while the setup window is still open
            var at = new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
            AppUpdateCheck.Remember(AppSettings.Load(file), new AppUpdateResult(AppUpdateOutcome.Newer, "1.0.0-beta.9", GitHubReleaseSource.ReleasesPage), at).Save(file);

            var lib = Path.Combine(dir, "Library");
            AppSettings.SaveLibraryRoot(lib, file);

            var back = AppSettings.Load(file);
            Assert.Equal(lib, back.LibraryRoot);
            Assert.Equal(at, back.AppVersionCheckedAt);
            Assert.Equal("1.0.0-beta.9", back.NewerAppVersion);
            Assert.Equal(GitHubReleaseSource.ReleasesPage, back.NewerAppVersionUrl);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
