using System.Windows.Input;
using System.Windows.Threading;
using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>
/// One row per mod with the version the selected profile uses (<see cref="ModRows"/>), the choice of another version,
/// taking a mod out of one profile and the way back. The overview keeps every package of the library; only the rows
/// are chosen here, so code that asks about packages goes on seeing all of them.
/// </summary>
public sealed partial class MainViewModel
{
    public const string RemovedChapter = "NOT IN THIS PROFILE";
    private const string RemovedSection = "removed";

    /// <summary>In the stored list of folded sections this one means "open": the section starts folded.</summary>
    private const string RemovedOpenKey = RemovedChapter + " · open";

    private ModRows? _modRows;
    internal string GameDetails => _overview?.GameDetails ?? "";
    private Dictionary<string, PackageManifest> _rowPackages = new(StringComparer.Ordinal);

    /// <summary>The packages that are rows; called first when the list is rebuilt.</summary>
    private IEnumerable<ModOverview> RowsOf(InstallOverview o)
    {
        var rows = _modRows = ModRows.Of(o);
        _rowPackages = PackagesOf(o);
        return o.Mods.Where(m => rows.IsRow(m.Package.PackageId));
    }

    /// <summary>The id of the row that stands for a package: itself, or the version of the mod the profile uses.</summary>
    private string RowIdOf(string packageId) => _modRows?.RowOf(packageId) ?? packageId;

    private ModRowVm? RowFor(string? packageId)
    {
        if (packageId is null) return null;
        var id = RowIdOf(packageId);
        return Mods.FirstOrDefault(m => m.PackageId == id);
    }

    internal string SelectedProfileName => _overview?.Status.Selected.Name ?? "";

    /// <summary>The selected profile is not Mods off and no unfinished change waits.</summary>
    internal bool CanEditProfile => _overview is { } o && !o.Status.Selected.IsSystemModsOff && o.Status.Unfinished is null;

    /// <summary>Header line: mods, not packages; a mod removed from the profile is still in the library and counts.</summary>
    private string LibrarySubtitleOf(InstallOverview o)
    {
        var wanted = o.Mods.Count(m => m.Wanted);
        // the old version in the game and the new one in the profile are one mod
        var deployed = o.Mods.Where(m => m.InGame).Select(m => ModKey(m.Package)).Distinct(StringComparer.Ordinal).Count();
        return I18n.Format($"{Plural.Of(Mods.Count, "mod")} · {wanted} in profile {o.Status.Selected.Name} · {deployed} in game")
            + (o.OrderIsCustom ? I18n.Text(" · custom load order") : "");
    }

    /// <summary>The same for every version of one mod; captured edits stand alone.</summary>
    private static string ModKey(PackageManifest p) => p.LayerOfModId is null ? I18n.Text("mod ") + p.ModId : I18n.Text("edits ") + p.PackageId;

    /// <summary>The mods UPDATE ALL takes: the ones that show an update in the list.</summary>
    private List<(string ModName, NexusUpdate Update, string PackageId)> OfferedUpdates()
    {
        if (_overview is not { } o || _modRows is not { } rows) return [];
        return o.Mods.Where(m => m.Update is not null && rows.IsRow(m.Package.PackageId))
            .Select(m => (ModName: m.Package.ModName, Update: m.Update!, PackageId: m.Package.PackageId)).ToList();
    }

    /// <summary>What a switch for many mods may change; rows of removed mods stay out (ADD brings them back).</summary>
    private List<string> Switchable(IEnumerable<ModRowVm> rows) => _modRows?.Switchable(rows.Select(r => r.PackageId)) ?? [];

    // ---------------- versions ----------------

    /// <summary>
    /// The grey mark "2 VERSIONS" (the orange one of <see cref="MarkTwins"/> replaces it) and the ADD button of a removed mod.
    /// </summary>
    private void MarkVersions(IEnumerable<ModRowVm> rows)
    {
        foreach (var r in rows)
        {
            var row = r;
            var p = r.Overview.Package;
            string? text = null, tip = null;
            if (!IsModsOff && !r.IsRemoved && r.TwinText is null && p.LayerOfModId is null && _modRows?.VersionsOf(p.ModId) is { Count: > 1 } versions)
            {
                text = I18n.Format($"{versions.Count} VERSIONS");
                var list = Enumerable.Reverse(versions).Select(v => $"{v.Version} ({UsersOf(v, markSelected: false)})").ToList();
                tip = I18n.Format($"The library has {list.Count} versions of this mod: {string.Join(", ", list.Take(list.Count - 1))} and {list[^1]}.{(CanEditProfile ? I18n.Text(" Click to choose the version for this profile.") : "")}");
            }
            if (_overview?.Status.Selected.IsLocked(p.ModId) == true)
            {
                text = I18n.Text("LOCKED");
                tip = I18n.Format($"Unlock {p.ModName} in {SelectedProfileName}. The installed version stays in place.");
                r.SetVersions(text, tip, new AsyncRelayCommand(() => SetVersionLockAsync(p, false)), null, locked: true);
                continue;
            }
            r.SetVersions(text, tip, text is null ? null : new RelayCommand(() => OpenVersions(row)),
                r.IsRemoved && CanEditProfile ? new AsyncRelayCommand(() => AddToThisProfileAsync(p.PackageId)) : null);
        }
    }

    /// <summary>Selects the mod and opens the choice once MOD DETAILS shows it.</summary>
    private void OpenVersions(ModRowVm row)
    {
        SelectedMod = row;
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (SelectedMod == row && Details is { HasVersionChoice: true } d) d.VersionsOpen = true;
        }, DispatcherPriority.Background);
    }

    private static string NoUser => I18n.Text("not used by any profile");

    /// <summary>"CORE 2.50 (this profile), CORE 2.51", the selected profile first, or "not used by any profile".</summary>
    private string UsersOf(PackageManifest p, bool markSelected)
    {
        if (_overview is not { } o) return NoUser;
        var selected = o.Status.Selected.Id;
        var names = o.ProfileStates.Where(x => !x.IsSystemModsOff && ProfileUpdates.Uses(x, p.PackageId, _rowPackages))
            .OrderBy(x => x.Id == selected ? 0 : 1).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => markSelected && x.Id == selected ? x.Name + I18n.Text(" (this profile)") : x.Name).ToList();
        return names.Count == 0 ? NoUser : string.Join(", ", names);
    }

    /// <summary>
    /// The choices in MOD DETAILS. None (plain text) with one version, in Mods off, for a removed mod and for captured
    /// edits. None either while two versions are on: first one of them is switched off in its row.
    /// </summary>
    internal IReadOnlyList<VersionItemVm> VersionItemsOf(ModOverview m, Action close)
    {
        var p = m.Package;
        if (!CanEditProfile || m.RemovedFromProfile || p.LayerOfModId is not null || _modRows is not { } rows || _overview is not { } o) return [];
        var versions = rows.VersionsOf(p.ModId);
        if (versions.Count < 2 || o.Mods.Count(x => x.Wanted && x.Package.LayerOfModId is null && x.Package.ModId == p.ModId) > 1) return [];
        var reviews = o.Mods.ToDictionary(x => x.Package.PackageId);
        return versions.OrderBy(v => reviews[v.PackageId].Patch.Support).Select(v => new VersionItemVm(v.Version,
            $"{reviews[v.PackageId].Patch}\n{reviews[v.PackageId].FileLabel}\n{UsersOf(v, markSelected: true)}", v.PackageId == p.PackageId,
            new AsyncRelayCommand(() => { close(); return UseVersionAsync(v.PackageId); }))).ToList();
    }

    internal bool HasOnlyVersion(ModOverview m) =>
        CanEditProfile && !m.RemovedFromProfile && m.Package.LayerOfModId is null && _modRows?.VersionsOf(m.Package.ModId).Count == 1;

    /// <summary>
    /// The chosen version takes the place of the one the selected profile uses. Nothing is deleted, no other profile
    /// changes, and the update offers follow the age of the two versions, whichever was chosen.
    /// </summary>
    private Task UseVersionAsync(string packageId) => RunUiAsync(async () =>
    {
        if (_overview is not { } o || !CanEditProfile || IsOperating) return;
        if (o.Mods.FirstOrDefault(m => m.Package.PackageId == packageId) is not { } target) return;
        var chosen = target.Package;
        var profile = o.Status.Selected;
        var packages = PackagesOf(o);
        var used = ProfileUpdates.UsedVersions(profile, chosen.ModId, packages);
        if (used.Count == 1 && used[0] == packageId) return; // the profile has it already
        var choice = VersionChoice.Of(profile, chosen, packages);
        var now = await _host.RunAsync(c =>
        {
            var p = c.UseVersion(profile.Id, packageId);
            if (choice is not null) KeepOrEndOffer(c, choice.Older, choice.Newer);
            return p;
        });
        if (choice is not null) await KeepPlaceAsync(choice.Previous, chosen);
        await RefreshAsync();
        var text = I18n.Format($"{profile.Name} now uses {chosen.ModName} {chosen.Version}{(choice is null ? "" : I18n.Format($" instead of {choice.Previous.Version}"))}. ")
            + (!now.IsEnabled(packageId) ? I18n.Format($"The mod is {(choice is null ? "" : I18n.Text("still "))}switched off.")
                : target.InGame ? I18n.Text("It is the version in the game now.") : I18n.Text("APPLY CHANGES puts it into the game."));
        Say(text + (choice is null ? "" : I18n.Format($" {choice.Previous.Version} stays in the library.")), Tone.Info);
    });

    /// <summary>The chosen version goes where the list shows the mod now; a category of its own stays.</summary>
    private async Task KeepPlaceAsync(PackageManifest previous, PackageManifest chosen)
    {
        if (_layout.CategoryIdOf(chosen.PackageId) is not null) return;
        var layout = _layout;
        if (layout.CategoryIdOf(previous.PackageId) is { } cat) layout = layout.Assign([chosen.PackageId], cat);
        else if (layout.IsNew(previous.PackageId)) layout = layout.AddNew([chosen.PackageId]);
        else if (layout.IsNew(chosen.PackageId)) layout = layout.RemoveNew([chosen.PackageId]);
        if (!ReferenceEquals(layout, _layout)) await SaveLayoutAsync(layout);
    }

    // ---------------- out of one profile and back ----------------

    [RelayCommand]
    private Task BulkRemoveFromProfile() => RemoveFromThisProfileAsync(_multi.Select(m => m.PackageId).ToList());

    /// <summary>
    /// One question, then the mods leave the selected profile only. Captured edits go with their mod; checked on their
    /// own they stay, and so do mods that are out already.
    /// </summary>
    internal Task RemoveFromThisProfileAsync(IReadOnlyCollection<string> packageIds, string? explanation = null) => RunUiAsync(async () =>
    {
        if (_overview is not { } o || !CanEditProfile || IsOperating) return;
        var mods = o.Mods.Where(m => packageIds.Contains(m.Package.PackageId) && m.Package.LayerOfModId is null && !m.RemovedFromProfile)
            .DistinctBy(m => m.Package.ModId).ToList();
        if (mods.Count == 0) { Say(I18n.Text("Nothing to remove: the checked mods are out of this profile already, or they are captured edits, which go with their mod."), Tone.Info); return; }
        var profile = o.Status.Selected;
        var packages = PackagesOf(o);
        var one = mods.Count == 1;
        var subject = one ? mods[0].Package.ModName : I18n.Format($"{mods.Count} mods");
        var modIds = mods.Select(m => m.Package.ModId).ToHashSet(StringComparer.Ordinal);
        var inGame = o.Mods.Any(m => m.InGame && m.Package.LayerOfModId is null && modIds.Contains(m.Package.ModId));
        var others = o.ProfileStates.Where(p => !p.IsSystemModsOff && p.Id != profile.Id).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var lines = new List<LineVm>();
        if (one) lines.Add(new LineVm(profile.Name, "removed"));
        foreach (var m in mods)
        {
            var holders = others.Select(p => (p.Name, Entries: ProfileUpdates.Versions(p, m.Package.ModId, packages))).Where(x => x.Entries.Count > 0).ToList();
            if (one) lines.AddRange(holders.Select(x => new LineVm(x.Name, x.Entries.Any(e => e.Enabled) ? I18n.Text("keeps it, switched on") : I18n.Text("keeps it, switched off"))));
            else lines.Add(new LineVm(m.Package.ModName, holders.Count > 0 ? I18n.Text("stays in ") + string.Join(", ", holders.Select(x => x.Name)) : I18n.Text("in no other profile, stays in the library")));
        }
        var them = one ? I18n.Text("it") : I18n.Text("them");
        var stay = one ? I18n.Text("It stays") : I18n.Text("They stay");
        var ok = await AskAsync(new ConfirmVm(I18n.Format($"REMOVE {(one ? "" : I18n.Format($"{mods.Count} MODS "))}FROM {profile.Name.ToUpperInvariant()}?"),
            I18n.Format($"{explanation}{subject} will be removed from the profile {profile.Name} only. ")
            + (inGame ? I18n.Format($"{stay} in the library, and APPLY CHANGES takes {them} out of the game.") : I18n.Format($"{stay} in the library. The game does not change.")),
            I18n.Text("REMOVE FROM THIS PROFILE"), linesTitle: I18n.Text("WHAT HAPPENS"))
        {
            Pairs = lines,
            NoteBelow = I18n.Format($"To bring {them} back, open {I18n.Text(RemovedChapter)} at the end of the list and press ADD. {(one ? I18n.Text("It comes") : I18n.Text("They come"))} back switched off. ")
                + I18n.Format($"The conflict winners and edits you set for {them} in this profile are not kept."),
        });
        if (!ok) return;
        var ids = mods.Select(m => m.Package.PackageId).ToList();
        await _host.RunAsync(c => c.RemoveFromProfile(profile.Id, ids));
        // what left the profile is not part of the selection any more
        foreach (var r in Mods.Where(r => modIds.Contains(r.Overview.Package.LayerOfModId ?? r.Overview.Package.ModId)).ToList()) r.IsChecked = false;
        await RefreshAsync();
        Say(I18n.Format($"{subject} {(one ? I18n.Text("is") : I18n.Text("are"))} no longer in {profile.Name}. {(inGame ? I18n.Format($"APPLY CHANGES takes {them} out of the game. ") : "")}")
            + I18n.Format($"You find {them} under {I18n.Text(RemovedChapter)} at the end of the list."), Tone.Info);
    });

    internal Task AddToThisProfileAsync(string packageId) => RunUiAsync(async () =>
    {
        if (_overview is not { } o || !CanEditProfile || IsOperating) return;
        if (o.Mods.FirstOrDefault(m => m.Package.PackageId == packageId)?.Package is not { } p) return;
        var profile = o.Status.Selected;
        await _host.RunAsync(c => c.AddToProfile(profile.Id, [packageId]));
        await RefreshAsync();
        // with more versions in the library it says which one came back
        var version = _modRows?.VersionsOf(p.ModId).Count > 1 ? " " + p.Version : "";
        Say(I18n.Format($"{p.ModName}{version} is back in {profile.Name}, switched off."), Tone.Ok);
    });

    /// <summary>The section at the end of the list; only while the profile has removed mods.</summary>
    private void AddRemovedChapter(Dictionary<string, CollectionChapterVm> map, IReadOnlyList<ModRowVm> rows, bool searching,
        Func<CollectionChapterVm, Func<ModRowVm, bool>, CollectionChapterVm> marks, Func<string, ICommand> fold)
    {
        var count = rows.Count(r => r.IsRemoved);
        if (count == 0) return;
        var folded = !searching && _collapsed?.Contains(RemovedOpenKey) != true;
        map[RemovedChapter] = marks(new RemovedChapterVm(SelectedProfileName, count, folded, fold(RemovedOpenKey)), r => r.IsRemoved);
    }

    // ---------------- delete everywhere ----------------

    /// <summary>
    /// The packages DELETE EVERYWHERE deletes: every version of the given mods (the list shows one row for all of
    /// them), captured edits only when they were given themselves.
    /// </summary>
    private static List<ModOverview> WithAllVersions(InstallOverview o, IReadOnlyCollection<string> packageIds)
    {
        var given = o.Mods.Where(m => packageIds.Contains(m.Package.PackageId)).Select(m => ModKey(m.Package)).ToHashSet(StringComparer.Ordinal);
        return o.Mods.Where(m => given.Contains(ModKey(m.Package))).ToList();
    }

    /// <summary>One line per version: "Hotscenes 5.42.0" and "deleted · used by CORE 2.50 · in game".</summary>
    private List<LineVm> DeleteLines(IEnumerable<ModOverview> packages) =>
        packages.Select(m =>
        {
            var users = UsersOf(m.Package, markSelected: false);
            return new LineVm($"{m.Package.ModName} {m.Package.Version}",
                I18n.Format($"deleted · {(users == NoUser ? NoUser : I18n.Text("used by ") + users)}{(m.InGame ? I18n.Text(" · in game") : "")}"));
        }).ToList();
}
