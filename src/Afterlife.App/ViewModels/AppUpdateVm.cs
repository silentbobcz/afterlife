using System.IO;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>
/// Whether a newer AFTERLIFE is out: the switch and CHECK NOW in Settings → 03 Updates and the NEW VERSION mark at the
/// top of the window. One instance for the whole run, so the window and the Settings panel show the same state.
/// Only a notice: AFTERLIFE never downloads or installs itself.
/// </summary>
public sealed partial class AppUpdateVm : ObservableObject
{
    public static AppUpdateVm Shared { get; } = new();

    private readonly AppUpdateCheck _check = AppUpdateCheck.GitHub();
    private bool _loading;

    private AppUpdateVm()
    {
        var saved = AppSettings.Load();
        _loading = true;
        IsOn = Supported && saved.AppVersionCheckOn(AppEdition.Offline);
        _loading = false;
        if (IsOn && AppUpdateCheck.KnownNewer(saved, AppInfo.Version) is { } known) Show(known, saved.AppVersionCheckedAt);
        else if (saved.AppVersionCheckedAt is { } at) Result = I18n.Format($"Last checked {Time(at)}");
    }

    /// <summary>The test build has a version of its own and does not check.</summary>
    public bool Supported => !AppEdition.OAuthPreview;

    public string CurrentVersion => I18n.Format($"You have AFTERLIFE {AppInfo.Version}{(AppEdition.Offline ? I18n.Text(" · Offline") : "")}");
    public string Hint => Supported
        ? I18n.Text("AFTERLIFE asks GitHub for the list of its releases once a day at start; the request carries only the version of AFTERLIFE. It only tells you: download the new version yourself.")
        : I18n.Text("The test build does not check for new versions.");

    [ObservableProperty] private bool _isOn;
    [ObservableProperty] private bool _checking;
    [ObservableProperty] private string? _result;
    [ObservableProperty] private Tone _resultTone = Tone.Neutral;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNewVersion), nameof(MarkText), nameof(MarkTip))]
    private string? _newVersion;

    private string? _releaseUrl;

    public bool HasNewVersion => NewVersion is not null;
    public string MarkText => I18n.Format($"NEW VERSION {NewVersion}");
    public string MarkTip => I18n.Format($"{CurrentVersion} · opens the release page on GitHub");

    partial void OnIsOnChanged(bool value)
    {
        if (_loading) return;
        var current = AppSettings.Load();
        (current with { LibraryRoot = current.LibraryRoot ?? AppSettings.ResolveLibrary(null), CheckAppVersion = value }).Save();
        if (!value) { NewVersion = null; _releaseUrl = null; }
        else if (AppUpdateCheck.KnownNewer(current, AppInfo.Version) is { } known) Show(known, current.AppVersionCheckedAt);
    }

    /// <summary>At start: only with the switch on and at most once in 24 hours. Never throws.</summary>
    public async Task CheckAtStartAsync()
    {
        if (!Supported || !IsOn) return;
        try
        {
            if (!AppUpdateCheck.Due(AppSettings.Load().AppVersionCheckedAt, DateTimeOffset.Now)) return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
        await RunAsync();
    }

    /// <summary>CHECK NOW in Settings: always asks, whatever the time of the last check.</summary>
    [RelayCommand]
    private Task CheckNow() => Supported ? RunAsync() : Task.CompletedTask;

    [RelayCommand]
    private void OpenRelease() => AppLinks.Open(_releaseUrl ?? GitHubReleaseSource.ReleasesPage);

    private async Task RunAsync()
    {
        if (Checking) return;
        Checking = true;
        Result = I18n.Text("Checking…");
        ResultTone = Tone.Info;
        try
        {
            var result = await _check.CheckAsync(AppInfo.Version);
            var now = DateTimeOffset.Now;
            var current = AppSettings.Load();
            AppUpdateCheck.Remember(current with { LibraryRoot = current.LibraryRoot ?? AppSettings.ResolveLibrary(null) }, result, now).Save();
            Show(result, now);
            ActivityLog.Write("app", "version check: " + (result.Outcome switch
            {
                AppUpdateOutcome.Newer => $"AFTERLIFE {result.Version} is out",
                AppUpdateOutcome.Newest => "this is the newest version",
                _ => I18n.Text("unknown"),
            }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // the settings file could not be written: the result is still shown for this run
            Result = I18n.Text("Could not save the result: ") + ex.Message;
            ResultTone = Tone.Warn;
        }
        finally { Checking = false; }
    }

    private void Show(AppUpdateResult result, DateTimeOffset? at)
    {
        var when = at is { } t ? I18n.Format($" · checked {Time(t)}") : "";
        switch (result.Outcome)
        {
            case AppUpdateOutcome.Newer:
                NewVersion = result.Version;
                _releaseUrl = result.Url;
                Result = I18n.Format($"AFTERLIFE {result.Version} is out{when}");
                ResultTone = Tone.Info;
                break;
            case AppUpdateOutcome.Newest:
                NewVersion = null;
                _releaseUrl = null;
                Result = I18n.Format($"You have the newest version{when}");
                ResultTone = Tone.Ok;
                break;
            default:
                Result = I18n.Format($"Could not check: {result.Reason}{when}");
                ResultTone = Tone.Warn;
                break;
        }
    }

    private static string Time(DateTimeOffset t) => t.ToLocalTime().ToString("d MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}
