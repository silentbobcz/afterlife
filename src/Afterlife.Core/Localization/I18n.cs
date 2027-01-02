using System.Globalization;

namespace Afterlife.Core;

/// <summary>Format the translated template, keeping all user data separate from catalog lookups.</summary>
public static class I18n
{
    public static string Text(string source) => Languages.Text(source);

    public static string Format(FormattableString message)
    {
        if (Languages.Current.Code == "en") return message.ToString(CultureInfo.CurrentCulture);
        var format = Languages.Text(message.Format);
        if (format == message.Format) return message.ToString(CultureInfo.CurrentCulture);
        try
        {
            return string.Format(CultureInfo.GetCultureInfo(Languages.Current.Code), format, message.GetArguments());
        }
        catch (FormatException)
        {
            return message.ToString(CultureInfo.CurrentCulture);
        }
    }

    // Only the display names are localizable. Keep wildcards and field separators intact.
    public static string FileFilter(string english)
    {
        var fields = english.Split('|');
        for (var i = 0; i < fields.Length; i += 2)
        {
            var suffix = fields[i].IndexOf(" (*", StringComparison.Ordinal);
            var name = suffix < 0 ? fields[i] : fields[i][..suffix];
            fields[i] = Text(name).Replace('|', ' ') + fields[i][name.Length..];
        }
        return string.Join('|', fields);
    }
}
