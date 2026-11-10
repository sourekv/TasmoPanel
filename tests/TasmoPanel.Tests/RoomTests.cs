using TasmoPanel.Models;
using TasmoPanel.Services;
using Xunit;

namespace TasmoPanel.Tests;

/// <summary>Room list: merging stored and device rooms, name validation, moving devices.</summary>
public class RoomTests
{
    private static List<DeviceConfig> Devices(params string[] rooms) =>
        rooms.Select((r, i) => new DeviceConfig { Host = $"10.0.0.{i + 1}", Room = r }).ToList();

    [Fact]
    public void Merge_KeepsEmptyStoredRooms_AddsDeviceRooms_WithoutDuplicates()
    {
        var merged = RoomBook.Merge(new[] { "Pracovna", "  ", "kuchyň" }, Devices("Kuchyň", " Chodba ", ""));
        Assert.Equal(new[] { "Chodba", "kuchyň", "Pracovna" }, merged);
    }

    [Fact]
    public void Merge_AcceptsMissingStoredList()
    {
        Assert.Equal(new[] { "Chodba" }, RoomBook.Merge(null, Devices("Chodba")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("chodba")]
    [InlineData(" CHODBA ")]
    public void Validate_RejectsEmptyAndDuplicateNames(string name)
    {
        Assert.NotNull(RoomBook.Validate(name, new[] { "Chodba", "Kuchyň" }));
    }

    [Fact]
    public void Validate_AllowsNewNameAndCaseChangeOfRenamedRoom()
    {
        var rooms = new[] { "Chodba", "Kuchyň" };
        Assert.Null(RoomBook.Validate("Ložnice", rooms));
        Assert.Null(RoomBook.Validate("CHODBA", rooms, current: "Chodba"));
        Assert.NotNull(RoomBook.Validate("Kuchyň", rooms, current: "Chodba"));
    }

    [Fact]
    public void Move_ChangesOnlyDevicesOfTheRoom()
    {
        var devices = Devices("Chodba", "chodba ", "Kuchyň", "");
        Assert.Equal(2, RoomBook.Move(devices, "Chodba", "Hala"));
        Assert.Equal(new[] { "Hala", "Hala", "Kuchyň", "" }, devices.Select(d => d.Room));
        Assert.Equal(1, RoomBook.Move(devices, "Kuchyň", ""));
        Assert.Equal("", devices[2].Room);
    }
}
