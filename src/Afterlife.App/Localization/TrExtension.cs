global using I18n = Afterlife.Core.I18n;
using System.Windows.Markup;
using Afterlife.Core;

namespace Afterlife.App.Localization;

/// <summary>Window resources are created after language selection. A subsequent change takes effect on restart.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TrExtension(string id) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => Languages.ById(id);
}
