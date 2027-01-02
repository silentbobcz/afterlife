using System.Windows.Input;
using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

// The chapters of the mod list (core, collections, MODS, categories) and switching them on or off.
public sealed partial class MainViewModel
{
    [ObservableProperty] private IReadOnlyDictionary<string, CollectionChapterVm> _collectionChapters = new Dictionary<string, CollectionChapterVm>();
    private IReadOnlyList<CollectionRecord> _collections = [];

    private HashSet<string>? _collapsed;

    private void BuildCollectionChapters()
    {
        if (_overview is null) { CollectionChapters = new Dictionary<string, CollectionChapterVm>(); return; }
        _collapsed ??= new HashSet<string>(StringComparer.Ordinal);
        var selected = _overview.Status.Selected;
        var searching = IsNarrowed; // a search or a filter shows what it finds, folded or not
        var canEdit = !IsModsOff && _overview.Status.Unfinished is null;
        bool Folded(string key) => !searching && _collapsed.Contains(key);
        ICommand Fold(string key) => new RelayCommand(() => ToggleFold(key));
        var rows = Mods.ToList();
        // marks in the header; the click unfolds the chapter and selects the first such mod
        CollectionChapterVm Marks(CollectionChapterVm vm, Func<ModRowVm, bool> inIt)
        {
            var inChapter = rows.Where(inIt).ToList();
            ICommand Show(Func<ModRowVm, bool> f) => new RelayCommand(() => ShowInChapter(inChapter.FirstOrDefault(f)));
            // the same three questions the filter panel asks, so a count always equals what its filter shows
            static bool Upd(ModRowVm r) => ModFilter.NeedsUpdate(r.Overview);
            static bool Con(ModRowVm r) => ModFilter.NeedsConflict(r.Overview);
            static bool Mis(ModRowVm r) => ModFilter.NeedsMissing(r.Overview);
            vm.Updates = inChapter.Count(Upd); vm.Conflicts = inChapter.Count(Con); vm.Missing = inChapter.Count(Mis);
            vm.ShowUpdateCommand = Show(Upd); vm.ShowConflictCommand = Show(Con); vm.ShowMissingCommand = Show(Mis);
            vm.WatchRows(inChapter.Where(Visible).ToList()); // the header selects what the search shows
            return vm;
        }
        static bool Real(ModRowVm r) => r.Overview.Package.LayerOfModId is null;
        var map = new Dictionary<string, CollectionChapterVm>(StringComparer.Ordinal);

        // core mods as one block with a switch; never moves
        var core = rows.Where(r => r.IsCore && Real(r)).Select(r => r.PackageId).ToList();
        var coreOn = core.Count(selected.IsEnabled);
        map[CoreChapter] = Marks(new CollectionChapterVm(ChapterKind.Core, CoreChapter, I18n.Text("CORE MODS"), I18n.Text("Frameworks the other mods build on · always load first"), coreOn, core.Count,
            canEdit && core.Count > 0, Folded(CoreChapter), new AsyncRelayCommand(() => SetCoreEnabledAsync(coreOn == 0)), null, Fold(CoreChapter)), r => r.Chapter == CoreChapter);

        foreach (var r in _collections)
        {
            var ids = MembersOf(r);
            var on = ids.Count(selected.IsEnabled);
            var slug = r.Slug;
            var key = CollectionChapterPrefix + r.Name;
            var block = BlockLayout.CollectionKey(slug);
            var (up, down) = StepCommands(block);
            map[key] = Marks(new CollectionChapterVm(ChapterKind.Collection, slug, I18n.Text("COLLECTION"), r.Name, on, ids.Count,
                canEdit && ids.Count > 0, Folded(key),
                new AsyncRelayCommand(() => SetCollectionEnabledAsync(slug, on == 0)),
                new RelayCommand(() => ManageCollection(key)), Fold(key))
            { BlockKey = block, MoveUpCommand = up, MoveDownCommand = down }, x => x.Chapter == key);
        }

        // MODS = mods outside core and collections, with its categories; the switch takes all of them
        var family = rows.Where(r => r.InModsBlock && Real(r)).Select(r => r.PackageId).ToList();
        var familyOn = family.Count(selected.IsEnabled);
        var modsFolded = Folded(PlainChapter);
        var (mUp, mDown) = StepCommands(BlockLayout.ModsBlock);
        map[PlainChapter] = Marks(new CollectionChapterVm(ChapterKind.Plain, PlainChapter, I18n.Text("MODS"),
            _layout.Categories.Count == 0 ? I18n.Text("Your mods outside collections") : I18n.Format($"Your mods outside collections · {Afterlife.Core.Plural.Of(_layout.Categories.Count, "category", "categories")}"),
            familyOn, family.Count, canEdit && family.Count > 0, modsFolded, new AsyncRelayCommand(() => SetPlainEnabledAsync(familyOn == 0)), null, Fold(PlainChapter))
        {
            BlockKey = BlockLayout.ModsBlock, MoveUpCommand = mUp, MoveDownCommand = mDown,
            AddCategoryCommand = canEdit ? AddCategoryCommand : null, SortCommand = SortCommandOf(BlockLayout.ModsBlock, canEdit),
        }, x => x.InModsBlock);

        foreach (var cat in _layout.Categories)
        {
            var key = CategoryChapterPrefix + cat.Id;
            var ids = rows.Where(r => r.Chapter == key && Real(r)).Select(r => r.PackageId).ToList();
            var on = ids.Count(selected.IsEnabled);
            var id = cat.Id;
            var (up, down) = StepCommands(BlockLayout.CategoryKey(id));
            map[key] = Marks(new CollectionChapterVm(ChapterKind.Category, id, I18n.Text("CATEGORY"), cat.Name, on, ids.Count,
                canEdit && ids.Count > 0, modsFolded || Folded(key), new AsyncRelayCommand(() => SetChapterEnabledAsync(key, on == 0)), null, Fold(key))
            {
                IsHidden = modsFolded, BlockKey = BlockLayout.CategoryKey(id), MoveUpCommand = up, MoveDownCommand = down, SortCommand = SortCommandOf(BlockLayout.CategoryKey(id), canEdit),
                RenameCommand = new AsyncRelayCommand(() => RenameCategoryAsync(id)),
                RemoveCommand = new AsyncRelayCommand(() => RemoveCategoryAsync(id)),
            }, x => x.Chapter == key);
        }
        AddNewChapter(map, rows, canEdit, Marks, Folded, Fold); // MainViewModel.NewBlock.cs
        AddRemovedChapter(map, rows, searching, Marks, Fold); // MainViewModel.ProfileVersions.cs
        CollectionChapters = map;
    }

    private void ShowInChapter(ModRowVm? row)
    {
        if (row is null) return;
        // unfold the row's chapter and, for a category, MODS around it
        var changed = (row.IsRemoved ? _collapsed?.Add(RemovedOpenKey) : _collapsed?.Remove(row.Chapter)) == true;
        if (row.Chapter.StartsWith(CategoryChapterPrefix, StringComparison.Ordinal)) changed |= _collapsed?.Remove(PlainChapter) == true;
        if (changed && _collapsed is not null)
        {
            var text = string.Join("\n", _collapsed);
            _ = _host.RunAsync(c => c.Store.SetMeta("ui.collapsed", text));
            BuildCollectionChapters();
        }
        SelectedMod = row; ScrollToSelected?.Invoke();
    }

    /// <summary>Asks the window to bring the selected row into view.</summary>
    public event Action? ScrollToSelected;

    /// <summary>All mods outside core and collections on or off; asks about requirements and dependents.</summary>
    private Task SetPlainEnabledAsync(bool on) => RunUiAsync(async () =>
    {
        if (_overview is null || IsModsOff) return;
        var selected = _overview.Status.Selected;
        var ids = Mods.Where(r => r.InModsBlock && r.Overview.Package.LayerOfModId is null && selected.IsEnabled(r.PackageId) != on)
            .Select(r => r.PackageId).ToList();
        if (ids.Count == 0) return;
        var all = await WithRelatedAsync(ids, on);
        if (all is null) { await RefreshAsync(); return; }
        await _host.RunAsync(c => c.SetEnabledMany(c.SelectedProfile.Id, all, on));
        await RefreshAsync();
        Say(on ? I18n.Format($"{Plural.Of(all.Count, "mod")} switched on in the profile. Apply to put them in the game.")
               : I18n.Format($"{Plural.Of(all.Count, "mod")} switched off in the profile. Apply to remove them from the game."), Tone.Info);
    });

    /// <summary>All mods of one category on or off; asks about requirements and dependents.</summary>
    private Task SetChapterEnabledAsync(string chapter, bool on) => RunUiAsync(async () =>
    {
        if (_overview is null || IsModsOff) return;
        var selected = _overview.Status.Selected;
        var ids = Mods.Where(r => r.Chapter == chapter && r.Overview.Package.LayerOfModId is null && selected.IsEnabled(r.PackageId) != on)
            .Select(r => r.PackageId).ToList();
        if (ids.Count == 0) return;
        var all = await WithRelatedAsync(ids, on);
        if (all is null) { await RefreshAsync(); return; }
        await _host.RunAsync(c => c.SetEnabledMany(c.SelectedProfile.Id, all, on));
        await RefreshAsync();
        Say(on ? I18n.Format($"{Plural.Of(all.Count, "mod")} switched on in the profile. Apply to put them in the game.")
               : I18n.Format($"{Plural.Of(all.Count, "mod")} switched off in the profile. Apply to remove them from the game."), Tone.Info);
    });

    public const string CoreChapter = "CORE MODS";
    public const string PlainChapter = "MODS";

    private void ToggleFold(string key)
    {
        _collapsed ??= new HashSet<string>(StringComparer.Ordinal);
        if (!_collapsed.Add(key)) _collapsed.Remove(key);
        var text = string.Join("\n", _collapsed);
        _ = _host.RunAsync(c => c.Store.SetMeta("ui.collapsed", text));
        BuildCollectionChapters();
    }

    /// <summary>All core mods on or off; off asks about the mods that need them.</summary>
    private Task SetCoreEnabledAsync(bool on) => RunUiAsync(async () =>
    {
        if (_overview is null || IsModsOff) return;
        var selected = _overview.Status.Selected;
        var ids = Mods.Where(r => r.IsCore && r.Overview.Package.LayerOfModId is null && selected.IsEnabled(r.PackageId) != on)
            .Select(r => r.PackageId).ToList();
        if (ids.Count == 0) return;
        var all = await WithRelatedAsync(ids, on);
        if (all is null) { await RefreshAsync(); return; }
        await _host.RunAsync(c => c.SetEnabledMany(c.SelectedProfile.Id, all, on));
        await RefreshAsync();
        Say(on ? I18n.Format($"{Plural.Of(all.Count, "mod")} switched on in the profile. Apply to put them in the game.")
               : I18n.Format($"{Plural.Of(all.Count, "mod")} switched off in the profile. Apply to remove them from the game."), Tone.Info);
    });

    /// <summary>
    /// Packages of the collection that are rows of the list (required and the optional ones chosen); never core mods. A
    /// version the profile does not use and a mod removed from it are left out, so a switch never brings them back.
    /// </summary>
    private List<string> MembersOf(CollectionRecord r)
    {
        var have = Switchable(Mods.Where(m => !m.IsCore)).ToHashSet(StringComparer.Ordinal);
        return r.PackageOf.Values.Distinct(StringComparer.Ordinal).Where(have.Contains).ToList();
    }

    /// <summary>
    /// The whole collection on or off in the selected profile. Off keeps mods another switched-on collection
    /// Uses, and asks about mods outside the collection that need it; on asks about missing requirements.
    /// </summary>
    public Task SetCollectionEnabledAsync(string slug, bool on) => RunUiAsync(async () =>
    {
        if (_overview is null || IsModsOff) return;
        var r = _collections.FirstOrDefault(x => x.Slug == slug);
        if (r is null) return;
        var selected = _overview.Status.Selected;
        var ids = MembersOf(r);
        if (!on)
        {
            var otherOn = _collections.Where(x => x.Slug != slug && MembersOf(x).Any(selected.IsEnabled))
                .SelectMany(MembersOf).ToHashSet(StringComparer.Ordinal);
            ids = ids.Where(id => selected.IsEnabled(id) && !otherOn.Contains(id)).ToList();
        }
        else ids = ids.Where(id => !selected.IsEnabled(id)).ToList();
        if (ids.Count == 0) { await RefreshAsync(); return; }
        var all = await WithRelatedAsync(ids, on, offerRequirements: false);
        if (all is null) { await RefreshAsync(); return; }
        if (!on)
        {
            // mods outside the collection it needed (not core) that nothing else switched on needs any more
            var extra = SwitchOffPlanner.Unneeded(_overview, all);
            if (extra.Count > 0)
            {
                var ask = new ConfirmVm(I18n.Text("SWITCH OFF UNUSED MODS?"),
                    I18n.Format($"{r.Name} will be switched off. {(extra.Count == 1 ? I18n.Text("This mod outside the collection was needed only by it. Nothing else needs it now.") : I18n.Format($"These {extra.Count} mods outside the collection were needed only by it. Nothing else needs them now."))} Core mods always stay on. Cancel leaves the collection on."),
                    I18n.Text("SWITCH OFF"), false, extra.Select(x => I18n.Format($"{x.Name}   · only needed by {x.NeededBy}")).ToList(),
                    extra.Count == 1 ? I18n.Text("Also switch off this mod") : I18n.Format($"Also switch off these {extra.Count} mods"), false, I18n.Text("NOT NEEDED ANY MORE"));
                if (!await AskAsync(ask)) { await RefreshAsync(); return; }
                if (ask.OptionChecked) all = all.Concat(extra.Select(x => x.PackageId)).Distinct().ToList();
            }
        }
        await _host.RunAsync(c => c.SetEnabledMany(c.SelectedProfile.Id, all, on));
        await RefreshAsync();
        Say(on ? I18n.Format($"{r.Name}: {Plural.Of(all.Count, "mod")} switched on in the profile. Apply to put them in the game.")
               : I18n.Format($"{r.Name}: {Plural.Of(all.Count, "mod")} switched off in the profile. Apply to remove them from the game."), Tone.Info);
    });
}
