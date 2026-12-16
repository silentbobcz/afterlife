using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Afterlife.App.ViewModels;

/// <summary>Which profiles an update of a mod changes.</summary>
public sealed partial class SettingsVm
{
    /// <summary>An update changes only the selected profile; the others keep the old version until they are updated.</summary>
    [ObservableProperty] private bool _updateOnlyActiveProfile = AppSettings.Load().UpdateOnlyActiveProfile;

    public string UpdateProfileHint => "On: the other profiles keep the old version, which stays in the library until the last of them is updated; "
        + "UPDATE in such a profile takes the new version from the library, without a download. While Mods off is selected an update changes every profile. "
        + "You can choose the version for each profile in MOD DETAILS.";

    /// <summary>Saves this one field into the settings as they are now; every update reads it again.</summary>
    partial void OnUpdateOnlyActiveProfileChanged(bool value)
    {
        var current = AppSettings.Load();
        if (current.UpdateOnlyActiveProfile == value) return;
        (current with { LibraryRoot = current.LibraryRoot ?? AppSettings.ResolveLibrary(null), UpdateOnlyActiveProfile = value }).Save();
    }
}
