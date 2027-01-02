using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>Local evidence is intentionally separate from the allowlisted clipboard text.</summary>
public sealed record RuntimeReview(string Local, string Preview);

public static class DiagnosticsRuntime
{
    private const int TailBytes = 512 * 1024;
    private const string Cet = "bin/x64/plugins/cyber_engine_tweaks";
    private const string Red = "red4ext/logs";
    private static readonly Regex Error = new(@"\[(?:error|critical|fatal)\s*\]|(?:^|\s)(?:runtime error|error loading module|sol: runtime error)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex Script = new(@"(?:red4ext/plugins/|bin/x64/plugins/|mods/)[^""'<>|:\r\n]{1,195}?\.(?:lua|dll)(?:$|[\s:'""),\]])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static RuntimeReview Read(string root, DateTimeOffset? since, IReadOnlyCollection<PackageManifest> packages,
        IReadOnlyDictionary<string, LedgerEntry> ledger)
    {
        var local = new StringBuilder();
        var copy = new StringBuilder(I18n.Text("Cyberpunk 2077 · runtime log review\n"));
        var byId = packages.GroupBy(p => p.PackageId).ToDictionary(g => g.Key, g => g.First());
        var owners = ledger.Values.Where(e => e.Kind == ArtifactKind.Payload && byId.ContainsKey(e.Owner))
            .GroupBy(e => e.Path.Replace('\\', '/'), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => byId[g.First().Owner], StringComparer.OrdinalIgnoreCase);
        var label = since.HasValue ? I18n.Text("Entries since the last APPLY or launch.") : I18n.Text("Session unknown. These logs may be old.");
        copy.AppendLine(label);
        foreach (var source in new[] { "RED4ext", "CET", I18n.Text("CET scripting") })
        {
            local.AppendLine(source);
            copy.AppendLine(source);
            try
            {
                var path = FindLog(root, source);
                if (path is null) { Both(I18n.Text("Log missing.")); continue; }
                if (File.GetLastWriteTimeUtc(path) < since) { Both(I18n.Text("Older session. Skipped.")); continue; }
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                Summarize(stream, source, root, since, owners, local, copy);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RegexMatchTimeoutException)
            {
                Both(I18n.Text("Could not read the log completely."));
            }
        }
        copy.AppendLine(I18n.Text("A path match shows file ownership only. The cause of any crash is unconfirmed."));
        return new RuntimeReview(label + Environment.NewLine + local, copy.ToString());
        void Both(string text) { local.AppendLine(text); copy.AppendLine(text); }
    }

    private static string? FindLog(string root, string source)
    {
        var dir = root;
        foreach (var part in (source == "RED4ext" ? Red : Cet).Split('/'))
        {
            dir = Path.Combine(dir, part);
            if (!Directory.Exists(dir)) return null;
            if (File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint)) throw new IOException();
        }
        var pattern = source switch { "RED4ext" => "red4ext*.log", "CET" => "cyber_engine_tweaks.log", _ => "scripting.log" };
        return new DirectoryInfo(dir).EnumerateFiles(pattern)
            .Where(f => !f.Attributes.HasFlag(FileAttributes.ReparsePoint))
            .Where(f => source != "RED4ext" || Regex.IsMatch(f.Name, @"^red4ext(?:-\d{4}(?:-\d{2}){5})?\.log$", RegexOptions.IgnoreCase))
            .OrderByDescending(f => f.LastWriteTimeUtc).ThenBy(f => f.Name).FirstOrDefault()?.FullName;
    }

    private static void Summarize(Stream stream, string source, string root, DateTimeOffset? since,
        Dictionary<string, PackageManifest> owners, StringBuilder local, StringBuilder copy)
    {
        var length = stream.Length;
        var tail = length > TailBytes;
        stream.Position = Math.Max(0, length - TailBytes);
        var bytes = new byte[(int)Math.Min(length, TailBytes)];
        var read = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        using var lines = new StringReader(Encoding.UTF8.GetString(bytes, 0, read));
        if (tail) lines.ReadLine();
        var found = new Dictionary<PackageManifest, int>();
        int other = 0, skipped = 0;
        while (lines.ReadLine() is { } line)
        {
            if (line.Length > 8192) { skipped++; continue; }
            if (!Error.IsMatch(line)) continue;
            if (since.HasValue && (!Timestamp(line, out var stamp) || stamp < since)) { skipped++; continue; }
            var owner = MatchFile(line.Replace('\\', '/'), source, root.Replace('\\', '/').TrimEnd('/'), owners);
            if (owner is null) other++;
            else found[owner] = found.GetValueOrDefault(owner) + 1;
        }
        string stats = I18n.Format($"{found.Values.Sum()} error lines with a deployed path · {other} without a unique match · {skipped} skipped")
            + (tail ? I18n.Text(" · last 512 KiB only") : "");
        local.AppendLine(stats);
        copy.AppendLine(stats);
        foreach (var (mod, count) in found.OrderByDescending(pair => pair.Value).Take(12))
        {
            local.AppendLine(I18n.Format($"  {mod.ModName} {mod.Version} · {count} path matches"));
            string id = long.TryParse(mod.NexusModId, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0
                ? I18n.Format($"Nexus mod {n}") : I18n.Text("Local package");
            copy.AppendLine(I18n.Format($"  {id} · {count} path matches"));
        }
    }

    private static bool Timestamp(string line, out DateTimeOffset stamp)
    {
        int end = line.IndexOf(']');
        stamp = default;
        if (!line.StartsWith('[') || end is < 20 or > 40) return false;
        return DateTimeOffset.TryParseExact(line[1..end].Replace(" UTC", " "),
            ["yyyy-MM-dd HH:mm:ss.FFFFFFF zzz", "yyyy-MM-dd HH:mm:ss.FFFFFFF"],
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out stamp);
    }

    private static PackageManifest? MatchFile(string line, string source, string root, Dictionary<string, PackageManifest> owners)
    {
        // Accept a complete game-relative path, a path rooted in this installation, or CET's mods/... notation.
        PackageManifest? result = null;
        foreach (Match m in Script.Matches(line))
        {
            if (m.Index > 0 && !" \t\"'([@".Contains(line[m.Index - 1]) &&
                !line[..m.Index].EndsWith(root + "/", StringComparison.OrdinalIgnoreCase)) continue;
            string file = m.Value.TrimEnd(' ', '\t', ':', '\'', '"', ')', ',', ']');
            if (file.StartsWith("mods/", StringComparison.OrdinalIgnoreCase) && source != "RED4ext") file = Cet + "/" + file;
            if (!owners.TryGetValue(file, out var owner)) continue;
            if (result != null && result != owner) return null;
            result = owner;
        }
        return result;
    }
}
