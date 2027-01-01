using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public sealed class DiagnosticsRuntimeTests
{
    private const string Red = "red4ext/logs/red4ext-2026-12-14-12-00-00.log";
    private const string Cet = "bin/x64/plugins/cyber_engine_tweaks";
    private const string Dll = "red4ext/plugins/Example/Example.dll";
    private const string Lua = Cet + "/mods/Foo/init.lua";
    private static readonly DateTimeOffset Boundary = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static RuntimeReview Read(TestEnv t, DateTimeOffset? since)
    {
        PackageManifest package = new("id", "mod", "Private Name", "private version", "local", null,
            "test", [], [], [], NexusModId: "123");
        var entries = new[] { Dll, Lua }.ToDictionary(p => p, p => new LedgerEntry(p, ArtifactKind.Payload, "id", "", 0, 0));
        return DiagnosticsRuntime.Read(t.Game, since, [package], entries);
    }

    [Fact]
    public void Reads_three_sources_and_copies_only_allowlisted_data()
    {
        using var t = new TestEnv();
        t.Write(Red, $"[2026-01-02 15:06:07.345] [error   ] '{t.GameFile(Dll)}' secret=abc\n");
        t.Write(Cet + "/scripting.log", @"[2026-01-02 15:06:07 UTC+01:00] [124] runtime error mods\Foo\init.lua:31 name@example.org");
        t.Write(Cet + "/cyber_engine_tweaks.log", "[2026-01-02 15:06:07 UTC-02:00] [error] Unknown file");
        var r = Read(t, Boundary);
        Assert.Equal(2, r.Local.Split("Private Name").Length - 1);
        Assert.Equal(2, r.Preview.Split("Nexus mod 123").Length - 1);
        Assert.Contains("1 without a unique match", r.Preview);
        foreach (var hidden in new[] { "Private", "private version", "secret", "Foo", "example.org", t.Game, "Example.dll" })
            Assert.DoesNotContain(hidden, r.Preview);
    }

    [Fact]
    public void Skips_old_files_and_old_entries_in_an_appended_log()
    {
        using var t = new TestEnv();
        t.Write(Red, $"[2026-01-02 15:06:07.345] [error] {Dll}");
        File.SetLastWriteTimeUtc(t.GameFile(Red), Boundary.AddDays(-1).UtcDateTime);
        t.Write(Cet + "/scripting.log", "[2024-12-31 23:00:00 UTC+05:00] [error] mods/Foo/init.lua\n[error] mods/Foo/init.lua");
        var r = Read(t, Boundary);
        Assert.Contains("Older session", r.Local);
        Assert.Contains("2 skipped", r.Local);
        Assert.Contains("Log missing", r.Local);
        Assert.DoesNotContain("Private Name", r.Local);
    }

    [Fact]
    public void A_mention_or_another_installation_never_matches_the_ledger()
    {
        using var t = new TestEnv();
        t.Write(Red, $"[info] loaded {Dll}\n[error] Example.dll\n[error] D:/Other/{Dll}\n[error] {Dll}.bak");
        var r = Read(t, null);
        Assert.Contains("Session unknown", r.Preview);
        Assert.Contains("3 without a unique match", r.Preview);
        Assert.DoesNotContain("Private Name", r.Local);
    }
}
