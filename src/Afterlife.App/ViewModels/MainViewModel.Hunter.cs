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
        if (RecoveryRequired) { Say("Complete recovery before testing profiles.", Tone.Block); return; }
        var state = await _host.RunAsync(c => CrashHunter.Current(c.Store));
        if (state is null)
        {
            if (IsModsOff) { Say("Select and apply the profile that shows the issue first.", Tone.Warn); return; }
            var confirm = new ConfirmVm("CRASH HUNTER",
                "Reproduce the issue first. Each round creates a test in a separate profile. You control APPLY and launch the game yourself. Test on a copy of your save and never overwrite your main save with mods missing.",
                "START TEST", lines: ["First test core mods and their requirements.", "Then narrow down the enabled mods, recent changes first.",
                    "After each trial close the game and reopen CRASH HUNTER to report the result.", "Stop at any time to return to the original profile."]);
            if (!await AskAsync(confirm)) return;
            var next = await _host.RunAsync(c =>
            {
                var problems = LibraryDoctor.Check(c, c.SelectedProfile.Entries.Where(e => e.Enabled).Select(e => e.PackageId).ToArray());
                if (problems.Count != 0) throw new InvalidOperationException("Run Library Doctor first. " + problems[0]);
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
                Say($"{state.Finding} Original profile restored.", Tone.Ok);
                return;
            }
            if (await AskAsync(new ConfirmVm("RETURN TO PROFILE", $"{state.Finding} Select the original setup again, then APPLY to finish returning. If you have edited it, a separate copy will be selected.", "SELECT PROFILE")))
                await ShowRoundAsync(await _host.RunAsync(c => CrashHunter.Return(c, state.Finding ?? "Test ended.")));
            return;
        }

        var ready = await _host.RunAsync(c => CrashHunter.Ready(c, state));
        var options = ready ? new[] { "The issue happened again", "The issue did not happen", "Stop and return to my profile" }
            : ["Show this test again", "Stop and return to my profile"];
        var vm = new ChoiceVm($"CRASH HUNTER · ROUND {state.Round}",
            ready ? $"How did the game run? {state.Included.Length} enabled in this test. Only report a result after testing."
                : "Close the game, select the unedited test profile and APPLY before reporting a result. If it has changed, stop and start again.", options, "CONTINUE");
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
            Say($"{state.Finding} {state.Original.Name} selected. " +
                (pending ? "APPLY to put it back in the game." : "Your original profile is in place."), Tone.Info);
            return;
        }
        var names = await _host.RunAsync(c => state.Included.Select(id => c.Store.GetPackage(id)?.ModName ?? id).Order().ToList());
        var message = state.Stage switch
        {
            HuntStage.Baseline => "Start with core mods and their requirements. Manual mods are unchanged.",
            HuntStage.Verify => "Check the last suspect with its requirements to rule out combinations.",
            _ => $"{state.Candidates.Length} suspects remain. Testing {state.Sample.Length} plus core mods, dependencies and edits."
        };
        var tip = "APPLY the test profile, launch and test on a copy of your save. Close the game and return to LIST & ORDER → CRASH HUNTER.";
        await AskAsync(new ConfirmVm($"CRASH HUNTER · ROUND {state.Round}", message + " " + tip,
            "GOT IT", lines: names, linesTitle: $"ENABLED IN THIS TEST · {names.Count}") { CancelLabel = "Close" });
        Say($"Crash Hunter · round {state.Round}. {tip}", Tone.Info);
    }
}
