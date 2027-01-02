using Afterlife.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>One profile in the question before an update: what it has now, and whether it gets the new version.</summary>
public sealed partial class UpdateProfileVm(string id, string name, string note, bool isChecked, Action changed) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    /// <summary>The version the profile has now ("1.22.1 · on"), or how many of the updated mods it uses.</summary>
    public string Note { get; } = note;
    public string AccessibleName => $"{Name}, {Note}";

    [ObservableProperty] private bool _isChecked = isChecked;

    partial void OnIsCheckedChanged(bool value) => changed();
}

/// <summary>
/// Which profiles get the new version of a mod, or of all mods of one run of updates. The profiles that are not
/// ticked keep the version they have. Result: the ids of the ticked profiles, null when cancelled.
/// </summary>
public sealed partial class UpdateProfilesVm : OverlayVm
{
    private readonly TaskCompletionSource<IReadOnlyList<string>?> _tcs = new();

    public UpdateProfilesVm(string message, IEnumerable<(string Id, string Name, string Note, bool Checked)> profiles)
    {
        Message = message;
        Profiles = profiles.Select(p => new UpdateProfileVm(p.Id, p.Name, p.Note, p.Checked, Changed)).ToList();
        CloseCommand = CancelCommand;
    }

    public string Heading { get; init; } = I18n.Text("WHICH PROFILES GET THE UPDATE?");
    public override string Title => Heading;
    public string Message { get; }
    public IReadOnlyList<UpdateProfileVm> Profiles { get; }
    public string Hint { get; init; } = I18n.Text("You can change it later for each profile: click the VERSIONS mark in the row of the mod, or the version under its name in MOD DETAILS.");
    public string Foot => Hint;
    public string? ActionLabel { get; init; }
    public bool AllowEmpty { get; init; }
    public string ConfirmLabel => ActionLabel ?? I18n.Format($"UPDATE IN {Plural.Of(Profiles.Count(p => p.IsChecked), "PROFILE")}");
    public Task<IReadOnlyList<string>?> Result => _tcs.Task;

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm() => _tcs.TrySetResult(Profiles.Where(p => p.IsChecked).Select(p => p.Id).ToList());
    private bool CanConfirm() => AllowEmpty || Profiles.Any(p => p.IsChecked);

    [RelayCommand] private void Cancel() => _tcs.TrySetResult(null);

    private void Changed()
    {
        OnPropertyChanged(nameof(ConfirmLabel));
        ConfirmCommand.NotifyCanExecuteChanged();
    }
}
