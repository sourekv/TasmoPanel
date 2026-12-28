using System.Text.Json;
using TasmoPanel.Models;
using TasmoPanel.ViewModels;
using Xunit;

namespace TasmoPanel.Tests;

/// <summary>Protection against switching a device off by accident.</summary>
public class ConfirmOffTests
{
    private static DeviceViewModel Make(int channels, List<string> questions)
    {
        var config = new DeviceConfig { Name = "Printer", Host = "127.0.0.1", ConfirmOff = true };
        var device = new DeviceViewModel(config) { ConfirmOff = q => { questions.Add(q); return false; } };
        for (int i = 0; i < channels; i++) device.Channels.Add(new ChannelViewModel(device, i, channels) { IsOn = true });
        return device;
    }

    [Fact]
    public void Declined_LeavesTheDeviceOn()
    {
        var questions = new List<string>();
        var device = Make(1, questions);

        device.Channels[0].ToggleCommand.Execute(null);

        Assert.True(device.Channels[0].IsOn);
        Assert.Contains("Printer", Assert.Single(questions));
    }

    [Fact]
    public void SeveralChannels_QuestionNamesTheChannel()
    {
        var questions = new List<string>();
        Make(2, questions).Channels[1].ToggleCommand.Execute(null);
        Assert.Contains("2", Assert.Single(questions));
    }

    [Fact]
    public void WithoutAnyoneToAsk_StaysOn()
    {
        var device = new DeviceViewModel(new DeviceConfig { Host = "127.0.0.1", ConfirmOff = true });
        device.Channels.Add(new ChannelViewModel(device, 0, 1) { IsOn = true });
        device.Channels[0].ToggleCommand.Execute(null);
        Assert.True(device.Channels[0].IsOn);
    }

    [Fact]
    public void OldFiles_AreNotProtected() =>
        Assert.False(JsonSerializer.Deserialize<DeviceConfig>("""{"Name":"x","Host":"10.0.0.1"}""")!.ConfirmOff);
}
