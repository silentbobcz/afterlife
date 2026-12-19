using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>
/// The sidebar TOOLS menu and the separate LIST &amp; ORDER popup below the library.
/// </summary>
public sealed partial class MainViewModel
{
    /// <summary>The menu is open; its button and its popup both follow this.</summary>
    [ObservableProperty] private bool _toolsMenuOpen;
    [ObservableProperty] private bool _listMenuOpen;

    /// <summary>A line of the menu: close the menu first, then run the tool it stands for.</summary>
    [RelayCommand]
    private void RunTool(ICommand? tool)
    {
        ToolsMenuOpen = false;
        ListMenuOpen = false;
        if (tool?.CanExecute(null) == true) tool.Execute(null);
    }
}
