using System.Globalization;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class ByteSizeTests
{
    [Theory]
    [InlineData(0L, "0 B")]
    [InlineData(512L, "512 B")]
    [InlineData(1023L, "1023 B")]
    [InlineData(1024L, "1.0 KB")]
    [InlineData(3482L, "3.4 KB")]
    [InlineData(1048576L, "1.0 MB")]
    [InlineData(1288490189L, "1.2 GB")]
    [InlineData(1073741824L, "1.0 GB")]
    [InlineData(1048575L, "1.0 MB")] // 1023.999 KB must not read "1024.0 KB"
    [InlineData(5L * 1024 * 1024 * 1024 * 1024, "5120.0 GB")]
    public void Formats_with_one_decimal_from_KB_up(long bytes, string expected) =>
        Assert.Equal(expected, ByteSize.Format(bytes));

    [Fact]
    public void Text_does_not_depend_on_the_windows_language()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("cs-CZ");
            Assert.Equal("1.2 GB", ByteSize.Format(1288490189L));
            Assert.Equal("3.4 KB", ByteSize.Format(3482L));
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }
}
