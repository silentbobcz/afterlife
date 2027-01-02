using System.Windows.Controls;

namespace Afterlife.App.Views;

public partial class LanguageList : ListBox
{
    public LanguageList()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(FocusSelection); };
    }

    private void FocusSelection()
    {
        if (!IsVisible || SelectedItem is not { } choice) return;
        ScrollIntoView(choice);
        Focus();
    }
}
