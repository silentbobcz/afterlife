using System.Windows;
using Afterlife.App.ViewModels;

namespace Afterlife.App.Views;

public partial class FirstLanguageWindow : Window
{
    private readonly LanguageSelectionVm _selection = new("en");

    public FirstLanguageWindow()
    {
        InitializeComponent();
        DataContext = _selection;
        MaxWidth = SystemParameters.WorkArea.Width;
        MaxHeight = SystemParameters.WorkArea.Height;
    }

    public string Choice => _selection.Selected?.Code ?? "en";

    private void Confirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
