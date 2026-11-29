using System.Globalization;

namespace Afterlife.Infrastructure;

/// <summary>The one way file sizes are written: invariant culture (a dot), units B, KB, MB, GB in steps of 1024.</summary>
public static class ByteSize
{
    private static readonly string[] Units = { "B", "KB", "MB", "GB" };

    /// <summary>"512 B", "3.4 KB", "1.2 GB"; one decimal from KB up. A negative size is written as 0 B.</summary>
    public static string Format(long bytes)
    {
        if (bytes < 1024) return $"{Math.Max(bytes, 0)} B";
        double value = bytes;
        var unit = 0;
        while (unit < Units.Length - 1 && Math.Round(value, 1) >= 1024)
        {
            value /= 1024;
            unit++;
        }
        return value.ToString("0.0", CultureInfo.InvariantCulture) + " " + Units[unit];
    }
}
