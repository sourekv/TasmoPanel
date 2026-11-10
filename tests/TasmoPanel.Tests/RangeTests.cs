using TasmoPanel.Services;
using Xunit;

namespace TasmoPanel.Tests;

/// <summary>IP range parsing for the device scan.</summary>
public class RangeTests
{
    [Theory]
    [InlineData("192.168.2.185-200", 16, "192.168.2.185", "192.168.2.200")]
    [InlineData("192.168.2.10-60", 51, "192.168.2.10", "192.168.2.60")]
    [InlineData("192.168.2.250-192.168.3.5", 12, "192.168.2.250", "192.168.3.5")]
    [InlineData("192.168.1.0/24", 254, "192.168.1.1", "192.168.1.254")]
    [InlineData("10.0.0.7", 1, "10.0.0.7", "10.0.0.7")]
    public void ParsesRanges(string text, int count, string first, string last)
    {
        var hosts = Discovery.ParseRanges(text);
        Assert.Equal(count, hosts.Count);
        Assert.Equal(first, hosts[0].ToString());
        Assert.Equal(last, hosts[^1].ToString());
    }

    [Fact]
    public void ParsesSeveralRangesWithoutDuplicates()
    {
        Assert.Equal(6, Discovery.ParseRanges("10.0.0.1-5, 10.0.0.3; 10.0.0.6").Count);
    }

    [Theory]
    [InlineData("192.168.2.200-100")]
    [InlineData("192.168.2.10-300")]
    [InlineData("192.168.1.0/8")]
    [InlineData("hello")]
    public void RejectsInvalidRanges(string text)
    {
        Assert.Throws<RangeFormatException>(() => Discovery.ParseRanges(text));
    }
}
