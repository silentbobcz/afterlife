using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

public sealed partial class MainViewModel
{
    [RelayCommand]
    private Task OpenDoctor() => LibraryDoctorAsync();

    [RelayCommand]
    private Task OpenRestorePoints() => RestorePointsAsync();

    [RelayCommand]
    private Task OpenCompare() => CompareProfilesAsync();

    [RelayCommand]
    private Task OpenLocks() => VersionLocksAsync();

    [RelayCommand]
    private Task OpenHunter() => RunUiAsync(async () =>
    {
        if (RecoveryRequired) { Say(I18n.Text("Complete recovery before testing profiles."), Tone.Block); return; }
        var state = await _host.RunAsync(c => CrashHunter.Current(c.Store));
        if (state is null)
        {
            if (IsModsOff) { Say(I18n.Text("Select and apply the profile that shows the issue first."), Tone.Warn); return; }
            var confirm = new ConfirmVm(I18n.Text("CRASH HUNTER"),
                I18n.Text("Reproduce the issue first. Each round creates a test in a separate profile. You control APPLY and launch the game yourself. Test on a copy of your save and never overwrite your main save with mods missing."),
                I18n.Text("START TEST"), lines: [I18n.Text("First test core mods and their requirements."), I18n.Text("Then narrow down the enabled mods, recent changes first."),
                    I18n.Text("After each trial close the game and reopen CRASH HUNTER to report the result."), I18n.Text("Stop at any time to return to the original profile.")]);
            if (!await AskAsync(confirm)) return;
            var next = await _host.RunAsync(c =>
            {
                var problems = LibraryDoctor.Check(c, c.SelectedProfile.Entries.Where(e => e.Enabled).Select(e => e.PackageId).ToArray());
                if (problems.Count != 0) throw new InvalidOperationException(I18n.Text("Run Library Doctor first. ") + problems[0]);
                return CrashHunter.Start(c);
            });
            await ShowRoundAsync(next);
            return;
        }

        if (state.Stage == HuntStage.Return)
        {
            if (await _host.RunAsync(CrashHunter.FinishReturn))
            {
                await RefreshAsync();
                Say(I18n.Format($"{state.Finding} Original profile restored."), Tone.Ok);
                return;
            }
            if (await AskAsync(new ConfirmVm(I18n.Text("RETURN TO PROFILE"), I18n.Format($"{state.Finding} Select the original setup again, then APPLY to finish returning. If you have edited it, a separate copy will be selected."), I18n.Text("SELECT PROFILE"))))
                await ShowRoundAsync(await _host.RunAsync(c => CrashHunter.Return(c, state.Finding ?? I18n.Text("Test ended."))));
            return;
        }

        var ready = await _host.RunAsync(c => CrashHunter.Ready(c, state));
        var options = ready ? new[] { I18n.Text("The issue happened again"), I18n.Text("The issue did not happen"), I18n.Text("Stop and return to my profile") }
            : [I18n.Text("Show this test again"), I18n.Text("Stop and return to my profile")];
        var vm = new ChoiceVm(I18n.Format($"CRASH HUNTER · ROUND {state.Round}"),
            ready ? I18n.Format($"How did the game run? {state.Included.Length} enabled in this test. Only report a result after testing.")
                : I18n.Text("Close the game, select the unedited test profile and APPLY before reporting a result. If it has changed, stop and start again."), options, I18n.Text("CONTINUE"));
        var answer = await AskAsync(vm, v => ((ChoiceVm)v).Result);
        if (answer is null) return;
        var result = answer == options.Length - 1 ? await _host.RunAsync(c => CrashHunter.Return(c))
            : ready ? await _host.RunAsync(c => CrashHunter.Answer(c, answer == 0)) : state;
        await ShowRoundAsync(result);
    });

    private async Task ShowRoundAsync(HuntSession state)
    {
        await RefreshAsync();
        if (state.Stage == HuntStage.Return)
        {
            var pending = await _host.RunAsync(c => CrashHunter.Current(c.Store) is not null);
            Say(I18n.Format($"{state.Finding} {state.Original.Name} selected. ") +
                (pending ? I18n.Text("APPLY to put it back in the game.") : I18n.Text("Your original profile is in place.")), Tone.Info);
            return;
        }
        var names = await _host.RunAsync(c => state.Included.Select(id => c.Store.GetPackage(id)?.ModName ?? id).Order().ToList());
        var message = state.Stage switch
        {
            HuntStage.Baseline => I18n.Text("Start with core mods and their requirements. Manual mods are unchanged."),
            HuntStage.Verify => I18n.Text("Check the last suspect with its requirements to rule out combinations."),
            _ => I18n.Format($"{state.Candidates.Length} suspects remain. Testing {state.Sample.Length} plus core mods, dependencies and edits.")
        };
        var tip = I18n.Text("APPLY the test profile, launch and test on a copy of your save. Close the game and return to TOOLS → CRASH HUNTER.");
        await AskAsync(new ConfirmVm(I18n.Format($"CRASH HUNTER · ROUND {state.Round}"), message + " " + tip,
            I18n.Text("GOT IT"), lines: names, linesTitle: I18n.Format($"ENABLED IN THIS TEST · {names.Count}")) { CancelLabel = I18n.Text("Close") });
        Say(I18n.Format($"Crash Hunter · round {state.Round}. {tip}"), Tone.Info);
    }
}
