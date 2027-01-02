using System.Text.Json;

namespace Afterlife.Infrastructure;

/// <summary>
/// Where the library lives. Used by every AFTERLIFE start so all of them open the same install.
/// Stored in %APPDATA%\AFTERLIFE\settings.json; AFTERLIFE_LIBRARY overrides it.
/// </summary>
public sealed record AppSettings(string? LibraryRoot)
{
    /// <summary>The language to use when the next window opens. Missing on older installs.</summary>
    public string? LanguageCode { get; init; }

    /// <summary>Ask only on a fresh install. Portable copies can have a library but no settings file.</summary>
    public static string? StartupLanguage(string settingsFile, string libraryRoot)
    {
        if (File.Exists(settingsFile)) return Load(settingsFile).LanguageCode ?? "en";
        return IsInitialized(libraryRoot) ? "en" : null;
    }

    public static void SaveLanguage(string code, string? file = null) =>
        (Load(file) with { LanguageCode = code }).Save(file);

    /// <summary>Turns off decorative motion (scan sweep, breach animation, travelling dots). Spec v2.1: Reduce motion.</summary>
    public bool ReduceMotion { get; init; }
    /// <summary>Write an activity log (switches, imports, every planned file change with its reason) for finding problems.</summary>
    public bool ActivityLog { get; init; }
    /// <summary>Draw only the visible rows of the grouped mod list. Off until it has proven itself on real installs.</summary>
    public bool VirtualizeList { get; init; }
    /// <summary>Look for newer versions on Nexus Mods when AFTERLIFE starts. Off: only core mods are checked at start.</summary>
    public bool CheckUpdatesAuto { get; init; } = true;
    /// <summary>Look again every hour while AFTERLIFE stays open. Off: only core mods are checked then.</summary>
    public bool CheckUpdatesHourly { get; init; } = true;
    /// <summary>The automatic check looks only at core mods and the mods switched on in the selected profile.</summary>
    public bool CheckUpdatesActiveOnly { get; init; }
    /// <summary>Every mod is read in full once in this many days, besides the feed of changed mods. 0 switches it off.</summary>
    public int FullCheckDays { get; init; } = 7;
    /// <summary>
    /// An update puts the new version only into the selected profile; the other profiles keep the old one until they
    /// are updated too. Off: the new version takes the place of the old one in every profile.
    /// </summary>
    public bool UpdateOnlyActiveProfile { get; init; }
    /// <summary>Ask GitHub whether a newer AFTERLIFE is out. Null until the user chooses: see <see cref="AppVersionCheckOn"/>.</summary>
    public bool? CheckAppVersion { get; init; }
    /// <summary>When AFTERLIFE last asked for a newer version of itself; the check at start runs at most once a day.</summary>
    public DateTimeOffset? AppVersionCheckedAt { get; init; }
    /// <summary>The newer AFTERLIFE found by the last check and its release page; kept so the mark stays between starts.</summary>
    public string? NewerAppVersion { get; init; }
    public string? NewerAppVersionUrl { get; init; }

    /// <summary>The version check is on by default in the full edition and off in AFTERLIFE Offline.</summary>
    public bool AppVersionCheckOn(bool offline) => CheckAppVersion ?? !offline;

    public const string PortableLibraryFolderName = "AFTERLIFE Library";

    public static string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AFTERLIFE");

    public static string SettingsFile => Path.Combine(SettingsDirectory, "settings.json");

    public static string DefaultLibraryRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AFTERLIFE", "Library");

    /// <param name="file">The settings file; <see cref="SettingsFile"/> when null (tests pass a file of their own).</param>
    public static AppSettings Load(string? file = null)
    {
        file ??= SettingsFile;
        try
        {
            if (File.Exists(file))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file), Json.Options) ?? new AppSettings((string?)null);
        }
        catch (JsonException) { /* corrupt settings: fall back to defaults, never crash */ }
        return new AppSettings((string?)null);
    }

    /// <summary>
    /// Writes the whole object. Build it from <see cref="Load"/> read right before saving, never from an older copy:
    /// another part of the app (the version check, a Settings page) may have saved its own fields meanwhile.
    /// </summary>
    public void Save(string? file = null)
    {
        file ??= SettingsFile;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var tmp = file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json.Options));
        File.Move(tmp, file, overwrite: true);
    }

    /// <summary>Saves where the library lives and keeps every other saved field (first-run setup, library move).</summary>
    public static void SaveLibraryRoot(string root, string? file = null) => (Load(file) with { LibraryRoot = root }).Save(file);

    /// <summary>Explicit argument → environment variable → saved settings → library next to the exe → default.</summary>
    public static string ResolveLibrary(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot)) return Path.GetFullPath(explicitRoot);
        var env = Environment.GetEnvironmentVariable("AFTERLIFE_LIBRARY");
        if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
        var saved = Load().LibraryRoot;
        if (!string.IsNullOrWhiteSpace(saved)) return saved;
        var portable = Path.Combine(AppContext.BaseDirectory, PortableLibraryFolderName);
        return IsInitialized(portable) ? portable : DefaultLibraryRoot;
    }

    /// <summary>
    /// Library suggested on first run: a folder next to AFTERLIFE.exe when that place is usable,
    /// Otherwise %LOCALAPPDATA%. Returns the reason when the exe folder is not used.
    /// </summary>
    public static (string Path, string? FallbackReason) SuggestLibrary(string? gameRoot, string? exeDirectory = null, Func<string, bool>? canWrite = null,
        Func<string, bool>? isInstalled = null)
    {
        var exeDir = Path.GetFullPath(exeDirectory ?? AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
        var candidate = Path.Combine(exeDir, PortableLibraryFolderName);
        canWrite ??= CanWrite;
        isInstalled ??= HasUninstaller;
        string? reason = null;
        // a copy put there by the installer is replaced and removed by it: the library must not live in that folder
        if (isInstalled(exeDir)) reason = I18n.Text("AFTERLIFE was installed with the installer, which owns its folder");
        if (!string.IsNullOrWhiteSpace(gameRoot))
        {
            var game = Path.GetFullPath(gameRoot).TrimEnd(Path.DirectorySeparatorChar);
            if (exeDir.Equals(game, StringComparison.OrdinalIgnoreCase) || exeDir.StartsWith(game + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                reason = I18n.Text("AFTERLIFE.exe is inside the game folder");
        }
        foreach (var special in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Windows })
        {
            var sp = Environment.GetFolderPath(special);
            if (reason is null && sp.Length > 0 && exeDir.StartsWith(sp, StringComparison.OrdinalIgnoreCase)) reason = I18n.Text("AFTERLIFE.exe is in a protected Windows folder");
        }
        if (reason is null && exeDir.Contains(Path.DirectorySeparatorChar + "Temp", StringComparison.OrdinalIgnoreCase)) reason = I18n.Text("AFTERLIFE.exe runs from a temporary folder (unpacked zip?)");
        if (reason is null && !canWrite(exeDir)) reason = I18n.Text("the folder of AFTERLIFE.exe is not writable");
        return reason is null ? (candidate, null) : (DefaultLibraryRoot, reason);
    }

    /// <summary>The installer leaves its uninstaller (unins000.exe) next to AFTERLIFE.exe.</summary>
    private static bool HasUninstaller(string dir)
    {
        try { return Directory.Exists(dir) && Directory.EnumerateFiles(dir, "unins*.exe").Any(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static bool CanWrite(string dir)
    {
        try
        {
            var probe = Path.Combine(dir, ".afterlife-write-test-" + Guid.NewGuid().ToString("N")[..6]);
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }

    public static bool IsInitialized(string libraryRoot) => File.Exists(new LibraryPaths(libraryRoot).Database);
}
