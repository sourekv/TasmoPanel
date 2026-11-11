using System.Text.Json;
using System.Text.Json.Serialization;
using TasmoPanel.Localization;
using TasmoPanel.Models;
using TasmoPanel.Views;
using Xunit;

namespace TasmoPanel.Tests;

/// <summary>Device and channel icons.</summary>
public class IconTests
{
    [Fact]
    public void ChannelWithoutOwnIcon_UsesDeviceIcon()
    {
        var config = new DeviceConfig { Icon = DeviceIcon.Socket };
        config.SetChannelIcon(1, DeviceIcon.Light);

        Assert.Equal(DeviceIcon.Socket, config.IconFor(0));
        Assert.Equal(DeviceIcon.Light, config.IconFor(1));
    }

    [Fact]
    public void ChannelIconEqualToDeviceIcon_IsNotStored()
    {
        var config = new DeviceConfig { Icon = DeviceIcon.Fan };
        config.SetChannelIcon(0, DeviceIcon.Fan);
        Assert.Null(config.ChannelIcons);

        config.SetChannelIcon(0, DeviceIcon.Lamp);
        config.SetChannelIcon(0, null);
        Assert.Null(config.ChannelIcons);
    }

    [Fact]
    public void NewDeviceIcon_DropsOverridesThatMatchIt()
    {
        var config = new DeviceConfig();
        config.SetChannelIcon(0, DeviceIcon.Light);
        config.SetChannelIcon(1, DeviceIcon.Fan);

        config.SetDeviceIcon(DeviceIcon.Light);

        Assert.Equal(DeviceIcon.Light, config.IconFor(0));
        Assert.Equal(DeviceIcon.Fan, config.IconFor(1));
        Assert.Equal(new[] { 1 }, config.ChannelIcons!.Keys);
    }

    [Fact]
    public void Icons_SurviveSaveAndLoad_AndOldFilesGetThePowerIcon()
    {
        var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
        var config = new DeviceConfig { Icon = DeviceIcon.Heating };
        config.SetChannelIcon(2, DeviceIcon.Water);

        var loaded = JsonSerializer.Deserialize<DeviceConfig>(JsonSerializer.Serialize(config, options), options)!;
        Assert.Equal(DeviceIcon.Heating, loaded.Icon);
        Assert.Equal(DeviceIcon.Water, loaded.IconFor(2));

        var old = JsonSerializer.Deserialize<DeviceConfig>("""{"Name":"x","Host":"10.0.0.1"}""", options)!;
        Assert.Equal(DeviceIcon.Power, old.IconFor(0));
    }

    [Fact]
    public void EveryIcon_HasDrawingAndName()
    {
        var dictionary = L.LoadDictionary(L.FallbackCode);
        foreach (var icon in Enum.GetValues<DeviceIcon>())
        {
            Assert.True(DeviceIcons.HasDrawing(icon), $"No drawing for {icon}");
            Assert.True(dictionary.ContainsKey("Icon." + icon), $"No name for {icon}");
        }
    }
}
