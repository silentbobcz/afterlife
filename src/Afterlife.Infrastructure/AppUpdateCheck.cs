using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Afterlife.Infrastructure;

/// <summary>A published release of AFTERLIFE: its tag as written by the source and the page that describes it.</summary>
public sealed record AppRelease(string Tag, string Url);

public enum AppUpdateOutcome { Newer, Newest, Unknown }

/// <summary>What one check found: a newer release, the newest version already, or unknown with the reason.</summary>
public sealed record AppUpdateResult(AppUpdateOutcome Outcome, string? Version = null, string? Url = null, string? Reason = null)
{
    public static AppUpdateResult Newest() => new(AppUpdateOutcome.Newest);
    public static AppUpdateResult Unknown(string reason) => new(AppUpdateOutcome.Unknown, Reason: reason);
}

/// <summary>A failure a source can name in words for the user ("GitHub did not answer in time").</summary>
public sealed class AppUpdateException(string reason) : Exception(reason);

/// <summary>
/// Where the list of AFTERLIFE releases comes from. GitHub today; a Nexus Mods source can be added later
/// without touching the window or the settings.
/// </summary>
public interface IAppReleaseSource
{
    /// <summary>Every published release (no drafts), in any order. Throws on any failure.</summary>
    Task<IReadOnlyList<AppRelease>> ListAsync(string appVersion, CancellationToken ct);
}

/// <summary>
/// Tells whether a newer AFTERLIFE is out. Only a notice: AFTERLIFE never downloads or installs itself.
/// Any failure (no network, rate limit, odd answer) is "unknown", written once to the activity log, never an error.
/// </summary>
public sealed class AppUpdateCheck(IAppReleaseSource source)
{
    /// <summary>The automatic check at start runs at most once in this time.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    private static string? s_lastLogged;

    public static AppUpdateCheck GitHub() => new(new GitHubReleaseSource());

    public async Task<AppUpdateResult> CheckAsync(string currentVersion, CancellationToken ct = default)
    {
        var current = SemVersion.TryParse(currentVersion);
        if (current is null) return Fail(I18n.Format($"the version of this build ({currentVersion}) is not a release version"));
        try
        {
            var releases = await source.ListAsync(currentVersion, ct).ConfigureAwait(false);
            var newest = Newest(releases, current);
            s_lastLogged = null;
            return newest is null ? AppUpdateResult.Newest() : new AppUpdateResult(AppUpdateOutcome.Newer, newest.Value.Version.ToString(), newest.Value.Release.Url);
        }
        catch (AppUpdateException ex) { return Fail(ex.Message); }
        catch (OperationCanceledException) { return Fail(I18n.Text("the release list did not come in time")); }
        catch (Exception ex) { return Fail(I18n.Text("unexpected answer (") + ex.GetType().Name + ")"); }
    }

    /// <summary>The newest release newer than <paramref name="current"/>; tags that are no version are skipped.</summary>
    public static (SemVersion Version, AppRelease Release)? Newest(IEnumerable<AppRelease> releases, SemVersion current)
    {
        (SemVersion Version, AppRelease Release)? best = null;
        foreach (var r in releases)
        {
            if (SemVersion.TryParse(r.Tag) is not { } v || v.CompareTo(current) <= 0) continue;
            if (best is null || v.CompareTo(best.Value.Version) > 0) best = (v, r);
        }
        return best;
    }

    /// <summary>The automatic check runs: never checked, or the last check is a day old (or in the future: the clock moved).</summary>
    public static bool Due(DateTimeOffset? lastCheck, DateTimeOffset now) =>
        lastCheck is not { } last || last > now || now - last >= Interval;

    /// <summary>
    /// A newer release found earlier that is still newer than this build (gone once the user has updated).
    /// One stored before release tags had to start with v (a test build such as 1.0.0-beta.OAUTH2.1) is not shown;
    /// the next daily check replaces it.
    /// </summary>
    public static AppUpdateResult? KnownNewer(AppSettings settings, string currentVersion) =>
        settings.NewerAppVersion is { } v && settings.NewerAppVersionUrl is { } url && !GitHubReleaseSource.IsSkippedTagPage(url)
        && SemVersion.TryParse(v) is { } newer && SemVersion.TryParse(currentVersion) is { } current && newer.CompareTo(current) > 0
            ? new AppUpdateResult(AppUpdateOutcome.Newer, v, url)
            : null;

    /// <summary>
    /// The settings after a check: the time, and the newer release found (cleared when this build is the newest).
    /// A failed check changes nothing, so the next start tries again.
    /// </summary>
    public static AppSettings Remember(AppSettings settings, AppUpdateResult result, DateTimeOffset now) => result.Outcome switch
    {
        AppUpdateOutcome.Newer => settings with { AppVersionCheckedAt = now, NewerAppVersion = result.Version, NewerAppVersionUrl = result.Url },
        AppUpdateOutcome.Newest => settings with { AppVersionCheckedAt = now, NewerAppVersion = null, NewerAppVersionUrl = null },
        _ => settings,
    };

    private static AppUpdateResult Fail(string reason)
    {
        // a check that keeps failing the same way (offline for days) writes one line, not one per start
        if (reason != s_lastLogged) ActivityLog.Write("app", "version check: could not check: " + reason);
        s_lastLogged = reason;
        return AppUpdateResult.Unknown(reason);
    }
}

/// <summary>
/// The releases on GitHub. Asks for the whole list, not /releases/latest, which skips pre-releases. The request carries
/// only the app name and version in the User-Agent: no key, no token, nothing about the user, the game or the mods.
/// </summary>
public sealed class GitHubReleaseSource(HttpClient? client = null) : IAppReleaseSource
{
    public const string ReleasesApi = "https://api.github.com/repos/silentbobcz/afterlife/releases?per_page=30";
    public const string ReleasesPage = "https://github.com/silentbobcz/afterlife/releases";
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static readonly Lazy<HttpClient> Shared = new(() => new HttpClient { Timeout = Timeout });

    public async Task<IReadOnlyList<AppRelease>> ListAsync(string appVersion, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, ReleasesApi);
        req.Headers.UserAgent.Add(new ProductInfoHeaderValue("AFTERLIFE", appVersion));
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        HttpResponseMessage resp;
        try { resp = await (client ?? Shared.Value).SendAsync(req, ct).ConfigureAwait(false); }
        catch (HttpRequestException) { throw new AppUpdateException(I18n.Text("no connection to GitHub")); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { throw new AppUpdateException(I18n.Text("GitHub did not answer in time")); }
        using (resp)
        {
            if (resp.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                throw new AppUpdateException(I18n.Text("GitHub allows only a few checks an hour; try again later"));
            if (!resp.IsSuccessStatusCode) throw new AppUpdateException(I18n.Format($"GitHub answered {(int)resp.StatusCode}"));
            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            try { return Parse(body); }
            catch (JsonException) { throw new AppUpdateException(I18n.Text("GitHub sent an answer AFTERLIFE does not understand")); }
        }
    }

    /// <summary>
    /// The published releases in the answer; drafts and tags that are not release tags are left out.
    /// Test builds for Nexus Mods stay on GitHub under tags without the v (1.0.0-beta.OAUTH2.1); by semver
    /// "OAUTH2" sorts after any number, so without this rule beta.9 would offer a test build as the newest version.
    /// </summary>
    public static IReadOnlyList<AppRelease> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException(I18n.Text("not a list of releases"));
        var list = new List<AppRelease>();
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.Object) continue;
            if (e.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True) continue;
            if (!e.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String || !IsReleaseTag(tag.GetString())) continue;
            var url = e.TryGetProperty("html_url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
            list.Add(new AppRelease(tag.GetString()!.Trim(), SafeUrl(url)));
        }
        return list;
    }

    /// <summary>A release tag is v followed by a version (v1.0.0-beta.9); any other tag is a test build or no release.</summary>
    public static bool IsReleaseTag(string? tag)
    {
        var t = tag?.Trim();
        return t is { Length: > 1 } && t[0] == 'v' && char.IsAsciiDigit(t[1]) && SemVersion.TryParse(t) is not null;
    }

    /// <summary>The page of a GitHub release whose tag is not a release tag (stored by an older build); other pages are kept.</summary>
    public static bool IsSkippedTagPage(string url)
    {
        const string marker = "/releases/tag/";
        var at = url.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        return at >= 0 && !IsReleaseTag(Uri.UnescapeDataString(url[(at + marker.Length)..].TrimEnd('/')));
    }

    /// <summary>Only a page on github.com is opened in the browser; anything else falls back to the list of releases.</summary>
    public static string SafeUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ? uri.AbsoluteUri : ReleasesPage;
}

/// <summary>A version by SemVer 2.0 (MAJOR.MINOR.PATCH, an optional pre-release part, build metadata ignored); a leading v is allowed.</summary>
public sealed class SemVersion : IComparable<SemVersion>
{
    public int Major { get; }
    public int Minor { get; }
    public int Patch { get; }
    public IReadOnlyList<string> PreRelease { get; }

    private SemVersion(int major, int minor, int patch, IReadOnlyList<string> pre)
    {
        Major = major;
        Minor = minor;
        Patch = patch;
        PreRelease = pre;
    }

    public static SemVersion? TryParse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var s = text.Trim();
        if (s[0] is 'v' or 'V') s = s[1..];
        var plus = s.IndexOf('+');
        if (plus >= 0) s = s[..plus];
        var dash = s.IndexOf('-');
        var core = (dash >= 0 ? s[..dash] : s).Split('.');
        if (core.Length != 3) return null;
        var nums = new int[3];
        for (var i = 0; i < 3; i++)
            if (!int.TryParse(core[i], NumberStyles.None, CultureInfo.InvariantCulture, out nums[i])) return null;
        string[] pre = [];
        if (dash >= 0)
        {
            pre = s[(dash + 1)..].Split('.');
            if (pre.Any(p => p.Length == 0 || !p.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))) return null;
        }
        return new SemVersion(nums[0], nums[1], nums[2], pre);
    }

    public int CompareTo(SemVersion? other)
    {
        if (other is null) return 1;
        var c = Major.CompareTo(other.Major);
        if (c == 0) c = Minor.CompareTo(other.Minor);
        if (c == 0) c = Patch.CompareTo(other.Patch);
        if (c != 0) return c;
        // a release is newer than any of its pre-releases
        if (PreRelease.Count == 0 || other.PreRelease.Count == 0) return other.PreRelease.Count.CompareTo(PreRelease.Count) switch { > 0 => 1, < 0 => -1, _ => 0 };
        for (var i = 0; i < Math.Min(PreRelease.Count, other.PreRelease.Count); i++)
        {
            c = ComparePart(PreRelease[i], other.PreRelease[i]);
            if (c != 0) return c;
        }
        return PreRelease.Count.CompareTo(other.PreRelease.Count);
    }

    /// <summary>Numbers compare as numbers and sort before words; words compare by their characters.</summary>
    private static int ComparePart(string a, string b)
    {
        var an = a.All(char.IsAsciiDigit);
        var bn = b.All(char.IsAsciiDigit);
        if (an && bn)
        {
            var byLength = a.TrimStart('0').Length.CompareTo(b.TrimStart('0').Length);
            return byLength != 0 ? byLength : string.CompareOrdinal(a.TrimStart('0'), b.TrimStart('0'));
        }
        if (an) return -1;
        if (bn) return 1;
        return string.CompareOrdinal(a, b);
    }

    public override string ToString() =>
        $"{Major}.{Minor}.{Patch}" + (PreRelease.Count > 0 ? "-" + string.Join('.', PreRelease) : "");
}
