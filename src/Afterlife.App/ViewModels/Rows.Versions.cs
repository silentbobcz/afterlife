using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

// The versions of a mod in the library and its place in the selected profile: the mark in the row, the choice and
// the two buttons in MOD DETAILS, and the header of the mods removed from the profile.

public sealed partial class ModRowVm
{
    /// <summary>Removed from the selected profile: shown in NOT IN THIS PROFILE with ADD instead of the switch.</summary>
    public bool IsRemoved => Overview.RemovedFromProfile;

    /// <summary>"2 VERSIONS": the library has more versions and this profile uses the one shown; null otherwise.</summary>
    public string? VersionsText { get; private set; }
    public bool IsVersionLocked { get; private set; }
    public string? VersionsTip { get; private set; }
    /// <summary>Selects the mod and opens the choice of version in MOD DETAILS.</summary>
    public ICommand? VersionsCommand { get; private set; }
    /// <summary>Only for a removed mod: back into the profile, switched off; null while the profile cannot be edited.</summary>
    public ICommand? AddCommand { get; private set; }

    public void SetVersions(string? text, string? tip, ICommand? open, ICommand? add, bool locked = false)
    {
        IsVersionLocked = locked;
        OnPropertyChanged(nameof(IsVersionLocked));
        VersionsText = text;
        VersionsTip = tip;
        VersionsCommand = open;
        AddCommand = add;
        OnPropertyChanged(nameof(VersionsText));
        OnPropertyChanged(nameof(VersionsTip));
        OnPropertyChanged(nameof(VersionsCommand));
        OnPropertyChanged(nameof(AddCommand));
    }
}

/// <summary>One version of a mod in the library, with the profiles that use it.</summary>
public sealed record VersionItemVm(string Version, string UsedBy, bool IsCurrent, ICommand Choose)
{
    public string Dot => IsCurrent ? "●" : "○";
    public string AccessibleName => I18n.Format($"Version {Version}, {UsedBy}");
}

public sealed partial class DetailsVm
{
    /// <summary>Every version in the library, newest first; empty when there is nothing to choose here.</summary>
    public IReadOnlyList<VersionItemVm> Versions { get; private set; } = [];
    public bool HasVersionChoice => Versions.Count > 1;
    [ObservableProperty] private bool _versionsOpen;

    public string VersionLabel => $"v{Overview.Package.Version} ▾";
    public string PlainVersion => $"v{Overview.Package.Version}";
    public string LockLabel { get; private set; } = "";
    public string LockTip { get; private set; } = "";
    public bool CanLockVersion { get; private set; }
    public ICommand ChangeLockCommand { get; private set; } = null!;
    /// <summary>The line under the name without the version, which is on the button.</summary>
    public string SubtitleRest { get; }
    public string VersionsFoot { get; private set; } = "";
    public string FileReviewText { get; private set; } = "";
    /// <summary>Why there is nothing to choose, when the library has only one version.</summary>
    public string? OnlyVersionTip { get; private set; }

    public bool IsRemoved => Overview.RemovedFromProfile;
    /// <summary>The mod can be taken out of the selected profile; captured edits go with their mod.</summary>
    public bool CanRemoveFromProfile { get; private set; }
    public bool CanAddToProfile { get; private set; }
    public ICommand RemoveFromProfileCommand { get; private set; } = null!;
    public ICommand AddToProfileCommand { get; private set; } = null!;

    /// <summary>Last step of the constructor.</summary>
    private void InitVersions(MainViewModel main)
    {
        var p = Overview.Package;
        FileReviewText = main.GameDetails + "\n" + Overview.FileSummary;
        var locked = main.VersionLocked(p.ModId);
        CanLockVersion = main.CanEditProfile && !IsRemoved && p.LayerOfModId is null;
        LockLabel = locked ? I18n.Text("UNLOCK") : I18n.Text("LOCK VERSION");
        LockTip = locked ? I18n.Format($"Allow updates in {main.SelectedProfileName}. This does not install an update.")
            : I18n.Format($"Keep this mod at its current version in {main.SelectedProfileName}.");
        ChangeLockCommand = new AsyncRelayCommand(() => main.SetVersionLockAsync(p, !locked));
        Versions = locked ? [] : main.VersionItemsOf(Overview, () => VersionsOpen = false);
        VersionsFoot = I18n.Format($"Your choice changes only {main.SelectedProfileName}. No version is deleted.");
        OnlyVersionTip = main.HasOnlyVersion(Overview)
            ? I18n.Format($"The library has only this version. After the next update the old one stays in the library (the last {Afterlife.Infrastructure.OldVersions.KeptBack} versions; every version with Settings → 03 Updates → “Ask which profiles get the new version”), and you choose here which one this profile uses.")
            : null;
        CanRemoveFromProfile = main.CanEditProfile && !IsRemoved && p.LayerOfModId is null;
        CanAddToProfile = main.CanEditProfile && IsRemoved;
        RemoveFromProfileCommand = new AsyncRelayCommand(() => main.RemoveFromThisProfileAsync([p.PackageId]));
        AddToProfileCommand = new AsyncRelayCommand(() => main.AddToThisProfileAsync(p.PackageId));
    }
}

/// <summary>
/// Header of the mods removed from the selected profile, at the end of the list. It is no block of the load order:
/// nothing to switch, sort or move, only to fold. Its own type, so it gets its own look (Views/ModVersions.xaml).
/// </summary>
public sealed class RemovedChapterVm(string profile, int count, bool collapsed, ICommand fold)
    : CollectionChapterVm(ChapterKind.Removed, MainViewModel.RemovedChapter, I18n.Text(MainViewModel.RemovedChapter), I18n.Format($"Removed from {profile}"),
        0, count, false, collapsed, null, null, fold);
