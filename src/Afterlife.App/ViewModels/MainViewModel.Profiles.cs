using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>Profiles in the header: switching, creating and deleting one (renaming is in MainViewModel.Versions.cs).</summary>
public sealed partial class MainViewModel
{
    partial void OnSelectedProfileChanged(ProfileVm? value)
    {
        OnPropertyChanged(nameof(CanDeleteProfile));
        if (_building || value is null) return;
        _ = RunUiAsync(async () =>
        {
            await _host.RunAsync(c => c.SelectProfile(value.Id));
            await RefreshAsync();
        });
    }

    [RelayCommand]
    private Task NewProfile() => RunUiAsync(async () =>
    {
        var name = await AskAsync(new TextPromptVm("NEW PROFILE", "Profile name", $"Profile {Profiles.Count(p => !p.IsSystem) + 1}"));
        if (name is null) return;
        var copyFrom = SelectedProfile is { IsSystem: false } s ? s.Id : null;
        var created = await _host.RunAsync(c => c.CreateProfile(name, copyFrom));
        await _host.RunAsync(c => c.SelectProfile(created.Id));
        await RefreshAsync();
        Say($"Profile {name} created{(copyFrom is null ? "" : " as a copy")}. The game changes only when you apply.", Tone.Info);
    });

    /// <summary>
    /// Rename and Delete are offered for every own profile (not Mods off). Deleting the profile that is
    /// In the game first switches the game to Mods off (its mods are taken out), then deletes it.
    /// </summary>
    public bool CanDeleteProfile => SelectedProfile is { IsSystem: false };

    [RelayCommand]
    private Task DeleteProfile() => RunUiAsync(async () =>
    {
        if (SelectedProfile is not { IsSystem: false } p || _overview is null) return;
        var summary = _overview.Profiles.FirstOrDefault(x => x.Id == p.Id);
        if (summary is { IsDeployed: true } && _overview.Mods.Any(m => m.InGame))
        {
            // in the game right now → offer the two steps as one action instead of a dead end.
            var go = await AskAsync(new ConfirmVm($"{p.Name.ToUpperInvariant()} IS IN THE GAME",
                $"To delete {p.Name}, AFTERLIFE first switches the game to Mods off (its mods are taken out of the game, every file verified), then deletes the profile. The mods stay in the library and in other profiles.",
                "MODS OFF, THEN DELETE", true, FileReview.RemovalAdvice(_overview.Mods)) { CancelLabel = "Keep it" });
            if (!go) return;
            var modsOff = Profiles.FirstOrDefault(x => x.IsSystem);
            if (modsOff is null) { Say("Mods off profile not found.", Tone.Block); return; }
            await _host.RunAsync(c => c.SelectProfile(modsOff.Id));
            await RefreshAsync();
            await ApplyCoreAsync(PlanDecisions.None);
            var still = _overview?.Profiles.FirstOrDefault(x => x.Id == p.Id);
            if (still is { IsDeployed: true } && (_overview?.Mods.Any(m => m.InGame) ?? false))
            {
                Say($"{p.Name} is still in the game (the switch to Mods off did not finish), so it was not deleted.", Tone.Warn);
                return;
            }
            await _host.RunAsync(c => c.DeleteProfile(p.Id));
            await RefreshAsync();
            Say($"The game runs without mods now; profile {p.Name} deleted. The mods stay in the library.", Tone.Ok);
            return;
        }
        var ok = await AskAsync(new ConfirmVm("DELETE PROFILE?",
            $"{p.Name} and its choices (which mods are on, winners of conflicts, load order) are deleted. The mods stay in the library and in other profiles. This cannot be undone.",
            "DELETE PROFILE", true));
        if (!ok) return;
        await _host.RunAsync(c => c.DeleteProfile(p.Id));
        await RefreshAsync();
        Say($"Profile {p.Name} deleted. The mods stay in the library.", Tone.Ok);
    });
}
