using System.Windows.Input;
using Afterlife.Core;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>AFTERLIFE Offline: what waits for the Nexus Mods registration, what works now, where the core mods are.</summary>
public sealed class OfflineInfoVm : OverlayVm
{
    public override string Title => I18n.Text("WAITING FOR NEXUS MODS");

    public string Intro =>
        I18n.Format($"This is AFTERLIFE Offline. Nexus Mods asks every public app that talks to its servers to be registered first. AFTERLIFE asked on {AppEdition.RegistrationRequested} ")
        + I18n.Text("and is waiting for the answer. Until then this edition never connects to Nexus Mods and needs no API key.");

    public IReadOnlyList<LineVm> Waiting { get; } =
    [
        new(I18n.Text("Mod Manager Download"), I18n.Text("nxm:// links straight into the library")),
        new(I18n.Text("Updates"), I18n.Text("check, UPDATE, UPDATE ALL")),
        new(I18n.Text("Collections"), I18n.Text("add, download and switch collections")),
        new(I18n.Text("Nexus page in the details"), I18n.Text("description, picture, requirements listed on the page")),
        new(I18n.Text("Download history"), I18n.Text("what you downloaded through AFTERLIFE")),
        new(I18n.Text("Log in with Nexus Mods"), I18n.Text("account and Premium downloads")),
    ];

    public IReadOnlyList<LineVm> Works { get; } =
    [
        new(I18n.Text("Library and profiles"), I18n.Text("import .zip / .7z / .rar / .archive, REDmod, FOMOD")),
        new(I18n.Text("Safe apply"), I18n.Text("journal, verify, finish or roll back after a crash")),
        new(I18n.Text("Conflicts and load order"), I18n.Text("winners, blocks, categories, modlist.txt")),
        new(I18n.Text("Requirements from files"), I18n.Text("and Scan manual mods")),
    ];

    public string HowTo => I18n.Text("To add a mod: on its Nexus Mods page choose Files → Manual download, then drop the file into the AFTERLIFE window.");

    /// <summary>Every core mod with a button that opens its page in the browser (no API involved).</summary>
    public IReadOnlyList<CoreLinkVm> CoreMods { get; } = FrameworkCatalog.Contracts
        .Where(c => c.NexusUrl is not null)
        .Select(c => new CoreLinkVm(Capabilities.DisplayName(c.Capability) + " ↗", new RelayCommand(() => AppLinks.Open(c.NexusUrl!))))
        .ToList();

    public string FullEdition => I18n.Text("The full edition with the Nexus Mods features, for your own personal API key, is on GitHub.");
    public ICommand SourceCommand { get; } = new RelayCommand(() => AppLinks.Open(AppLinks.Source + "/releases"));
}

public sealed record CoreLinkVm(string Name, ICommand Open);
