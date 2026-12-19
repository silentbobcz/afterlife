using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class CrashHunterTests
{
    private static List<PackageManifest> Mods(TestEnv t, int count)
    {
        var mods = Enumerable.Range(1, count).Select(i =>
            t.ImportZip($"Mod {i}", ($"archive/pc/mod/mod{i}.archive", i.ToString()))).ToList();
        t.C.SetEnabledMany(t.C.SelectedProfile.Id, mods.Select(m => m.PackageId).ToArray(), true);
        t.ApplyOk();
        return mods;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(6)]
    public void Isolates_one_failure_across_restarts_then_restores_the_original(int bad)
    {
        using var t = new TestEnv();
        var culprit = Mods(t, 7)[bad];
        var original = Json.Serialize(t.C.SelectedProfile);
        var before = t.Tree();
        var s = CrashHunter.Start(t.C);
        Assert.Equal(before, t.Tree());
        Assert.False(CrashHunter.Ready(t.C, s));
        Assert.Throws<InvalidOperationException>(() => CrashHunter.Answer(t.C, false));
        Assert.Throws<InvalidOperationException>(() => CrashHunter.Start(t.C));
        while (s.Stage != HuntStage.Return)
        {
            Assert.True(s.Round <= 6);
            t.ApplyOk();
            t.Restart();
            Assert.True(CrashHunter.Ready(t.C, s));
            s = CrashHunter.Answer(t.C, s.Included.Contains(culprit.PackageId));
        }
        Assert.Contains(culprit.ModName, s.Finding);
        Assert.Equal(original, Json.Serialize(t.C.SelectedProfile));
        Assert.NotEmpty(t.C.Store.GetMeta("hunter.protected")!);
        t.ApplyOk();
        Assert.True(CrashHunter.FinishReturn(t.C));
        Assert.Null(CrashHunter.Current(t.C.Store));
        Assert.Null(t.C.Store.GetProfile(s.Trial.Id));
        Assert.Equal(before, t.Tree());
        Assert.Equal("", t.C.Store.GetMeta("hunter.protected"));
    }

    [Fact]
    public void Keeps_requirements_and_reports_a_core_failure_separately()
    {
        using var t = new TestEnv();
        var mods = Mods(t, 2);
        t.C.Store.UpdatePackage(mods[0] with { Provides = ["framework:test"] });
        t.C.Store.UpdatePackage(mods[1] with { Requirements = [new RequirementSpec("framework:test", true, "files", "test")] });
        var s = CrashHunter.Start(t.C);
        Assert.Equal([mods[0].PackageId], s.Included);
        t.ApplyOk();
        s = CrashHunter.Answer(t.C, true);
        Assert.Equal(HuntStage.Return, s.Stage);
        Assert.Contains("core-only", s.Finding);
    }

    [Fact]
    public void A_clean_single_mod_check_does_not_accuse_a_mod_and_keeps_intervening_edits()
    {
        using var t = new TestEnv();
        Mods(t, 2);
        var s = CrashHunter.Start(t.C);
        var source = s.Original;
        t.C.Store.SaveProfile(source with { Name = "My edits" });
        do
        {
            t.ApplyOk();
            s = CrashHunter.Answer(t.C, false);
        } while (s.Stage != HuntStage.Return);
        Assert.Contains("combination", s.Finding);
        Assert.NotEqual(source.Id, t.C.SelectedProfile.Id);
        Assert.Equal("My edits", t.C.Store.GetProfile(source.Id)!.Name);
        Assert.Equal(source.Entries, t.C.SelectedProfile.Entries);
    }

    [Fact]
    public void Stop_before_apply_changes_no_game_files_and_keeps_user_edits_to_the_trial()
    {
        using var t = new TestEnv();
        var mod = Mods(t, 2)[0];
        var before = t.Tree();
        var s = CrashHunter.Start(t.C);
        t.C.SetEnabled(mod.PackageId, true);
        Assert.False(CrashHunter.Ready(t.C, s));
        CrashHunter.Return(t.C);
        Assert.Equal(before, t.Tree());
        Assert.Equal(s.Original.Id, t.C.SelectedProfile.Id);
        Assert.True(t.C.Store.GetProfile(s.Trial.Id)!.IsEnabled(mod.PackageId));
        Assert.Null(CrashHunter.Current(t.C.Store));
    }
}
