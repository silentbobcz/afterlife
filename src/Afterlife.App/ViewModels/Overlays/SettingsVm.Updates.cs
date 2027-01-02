using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>Which profiles an update of a mod changes, and the old versions updates leave in the library.</summary>
public sealed partial class SettingsVm
{
    /// <summary>An update asks which of the profiles that use the mod get the new version; the others keep the old one until they are updated.</summary>
    [ObservableProperty] private bool _updateOnlyActiveProfile = AppSettings.Load().UpdateOnlyActiveProfile;

    public string UpdateProfileHint => I18n.Text("On: when other profiles use the mod too, an update asks which of them get the new version; only the selected profile is ticked. ")
        + I18n.Text("The others keep the old version, and UPDATE in such a profile takes the new version from the library, ")
        + I18n.Text("without a download. An update then deletes no old version at all. While Mods off is selected an update changes every profile. ")
        + I18n.Text("You can choose the version for each profile in MOD DETAILS.");

    /// <summary>Older versions nothing uses, as the last look found them; the main window model finds and deletes them.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOldVersions), nameof(OldVersionsSummary), nameof(OldVersionsSize))]
    private IReadOnlyList<PackageManifest> _oldVersions = [];

    public bool HasOldVersions => OldVersions.Count > 0;
    public string OldVersionsSize => Size(OldVersions.Sum(p => p.Files.Sum(f => f.Size)));
    public string OldVersionsSummary => HasOldVersions
        ? I18n.Format($"{Plural.Of(OldVersions.Count, "old version")} that nothing uses · {OldVersionsSize}")
        : I18n.Text("No old version that nothing uses.");
    public string OldVersionsHint => I18n.Text("After an update the old version stays in the library, so a profile can go back to it in MOD DETAILS: ")
        + I18n.Format($"the last {Afterlife.Infrastructure.OldVersions.KeptBack} versions before the newest one, or every version while “Ask which profiles get the new version” is on. ")
        + I18n.Text("A version that a profile, a collection or the game uses is never deleted.");

    public void LoadOldVersionsLater() => _ = _a.LoadOldVersions(this);

    [RelayCommand]
    private async Task DeleteOldVersions()
    {
        Busy = true;
        try { await _a.DeleteOldVersions(this); }
        finally { Busy = false; }
    }

    /// <summary>Saves this one field into the settings as they are now; every update reads it again.</summary>
    partial void OnUpdateOnlyActiveProfileChanged(bool value)
    {
        var current = AppSettings.Load();
        if (current.UpdateOnlyActiveProfile == value) return;
        (current with { LibraryRoot = current.LibraryRoot ?? AppSettings.ResolveLibrary(null), UpdateOnlyActiveProfile = value }).Save();
    }
}
