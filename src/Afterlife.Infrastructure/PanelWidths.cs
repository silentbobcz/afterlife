using System.Text.Json;

namespace Afterlife.Infrastructure;

/// <summary>Preferred sizes in device-independent units. Fitting a smaller window never changes them.</summary>
public sealed record PanelWidths(double Profiles = 292, double Filters = 240, double Details = 340)
{
    public const int Gap = 14, Rail = 58, LibraryMinimum = 560;
    public static readonly PanelWidths Minimum = new(264, 204, 288);

    public double RequiredWidth(bool open, bool shown) =>
        Profiles + Details + LibraryMinimum + 2 * Gap + (open ? Filters + Gap : shown ? Rail + Gap : 0);

    /// <summary>Share spare width proportionally. Preserve the open filter preference while it is a strip or hidden.</summary>
    public PanelWidths Fit(double width, bool open, bool shown)
    {
        var min = Minimum;
        var floor = min.RequiredWidth(open, shown);
        var wanted = RequiredWidth(open, shown);
        if (wanted <= width || wanted <= floor) return this;
        var fraction = Math.Max(0, width - floor) / (wanted - floor);
        double Scale(double value, double lower) => lower + Math.Floor((value - lower) * fraction);
        return new(Scale(Profiles, min.Profiles), open ? Scale(Filters, min.Filters) : Filters, Scale(Details, min.Details));
    }

    // Keep malformed UI preferences isolated from the library path and other settings.
    public static PanelWidths Load(string file)
    {
        try
        {
            if (File.Exists(file) && JsonSerializer.Deserialize<PanelWidths>(File.ReadAllText(file)) is { } w
                && w.Profiles >= Minimum.Profiles && w.Filters >= Minimum.Filters && w.Details >= Minimum.Details
                && double.IsFinite(w.RequiredWidth(true, true))) return w;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return new();
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this));
        File.Move(file + ".tmp", file, overwrite: true);
    }
}
