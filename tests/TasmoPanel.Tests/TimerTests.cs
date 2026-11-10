using System.Text.Json;
using TasmoPanel.Models;
using TasmoPanel.ViewModels;
using Xunit;

namespace TasmoPanel.Tests;

/// <summary>Timer editor validation and the JSON sent to Tasmota.</summary>
public class TimerTests
{
    private static TasmotaTimer Timer(int mode = 0, string time = "07:00") =>
        new() { Index = 2, Enable = 1, Mode = mode, Time = time, Days = "0111110", Repeat = 1, Output = 1, Action = 1 };

    [Fact]
    public void Serializes_InTasmotaFormat_WithoutIndex()
    {
        var json = JsonSerializer.Serialize(Timer());
        Assert.Equal("{\"Enable\":1,\"Mode\":0,\"Time\":\"07:00\",\"Window\":0,\"Days\":\"0111110\",\"Repeat\":1,\"Output\":1,\"Action\":1}", json);
    }

    [Fact]
    public void DaysString_IsSundayFirst()
    {
        var t = Timer();
        Assert.False(t.DayActive(DayOfWeek.Sunday));
        Assert.True(t.DayActive(DayOfWeek.Monday));
        Assert.True(t.DayActive(DayOfWeek.Friday));
        Assert.False(t.DayActive(DayOfWeek.Saturday));
    }

    [Fact]
    public void FactoryDefaultSlot_IsNotUsed()
    {
        Assert.False(new TasmotaTimer().IsUsed);
        Assert.True(Timer().IsUsed);
    }

    [Fact]
    public void Editor_KeepsValuesAndIndex()
    {
        var vm = new TimerEditViewModel(Timer(), outputs: 1);
        var t = vm.Build();
        Assert.NotNull(t);
        Assert.Equal(2, t!.Index);
        Assert.Equal("0111110", t.Days);
        Assert.Equal("07:00", t.Time);
        Assert.Equal(1, t.Action);
    }

    [Fact]
    public void Editor_TogglesDays()
    {
        var vm = new TimerEditViewModel(Timer(), outputs: 1);
        vm.DayOptions.First(d => d.Value == (int)DayOfWeek.Sunday).SelectCommand.Execute(null);
        vm.DayOptions.First(d => d.Value == (int)DayOfWeek.Monday).SelectCommand.Execute(null);
        Assert.Equal("1011110", vm.Build()!.Days);
    }

    [Theory]
    [InlineData(0, "7:05", "07:05")]
    [InlineData(0, "23:59", "23:59")]
    [InlineData(1, "-00:30", "-00:30")]
    [InlineData(2, "11:59", "11:59")]
    public void Editor_AcceptsValidTimes(int mode, string input, string expected)
    {
        var vm = new TimerEditViewModel(Timer(mode), outputs: 1) { Time = input };
        Assert.Equal(expected, vm.Build()?.Time);
        Assert.Null(vm.Error);
    }

    [Theory]
    [InlineData(0, "24:00")]
    [InlineData(0, "-01:00")]
    [InlineData(0, "7.30")]
    [InlineData(0, "07:60")]
    [InlineData(1, "12:00")]
    public void Editor_RejectsInvalidTimes(int mode, string input)
    {
        var vm = new TimerEditViewModel(Timer(mode), outputs: 1) { Time = input };
        Assert.Null(vm.Build());
        Assert.NotNull(vm.Error);
    }

    [Theory]
    [InlineData("16")]
    [InlineData("-1")]
    [InlineData("x")]
    public void Editor_RejectsInvalidWindow(string window)
    {
        var vm = new TimerEditViewModel(Timer(), outputs: 1) { Window = window };
        Assert.Null(vm.Build());
    }

    [Fact]
    public void Editor_OffersRuleOnlyWhenAlreadyUsed()
    {
        Assert.Equal(3, new TimerEditViewModel(Timer(), 1).ActionOptions.Count);
        var rule = Timer(); rule.Action = 3;
        Assert.Equal(4, new TimerEditViewModel(rule, 1).ActionOptions.Count);
    }

    [Fact]
    public void Editor_SwitchingModeResetsTime()
    {
        var vm = new TimerEditViewModel(Timer(time: "07:00"), outputs: 2);
        vm.ModeOptions.First(o => o.Value == 2).SelectCommand.Execute(null); // sunset
        Assert.Equal("00:00", vm.Time);
        vm.OutputOptions.First(o => o.Value == 2).SelectCommand.Execute(null);
        var t = vm.Build()!;
        Assert.Equal(2, t.Mode);
        Assert.Equal(2, t.Output);
    }
}
