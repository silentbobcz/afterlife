using System.Windows.Controls;
using System.Windows.Media;
using Afterlife.Core;

namespace Afterlife.App.Views;

public partial class LanguageShortcut : Button
{
    public LanguageShortcut()
    {
        InitializeComponent();
        Code.Text = Languages.Current.Code.ToUpperInvariant();
        Flag.Source = (ImageSource)(TryFindResource("Flag." + Languages.Current.Code) ?? FindResource("Flag.default"));
    }
}
