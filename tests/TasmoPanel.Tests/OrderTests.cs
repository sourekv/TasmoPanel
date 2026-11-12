using TasmoPanel.Models;
using TasmoPanel.Services;
using Xunit;

namespace TasmoPanel.Tests;

/// <summary>Card order: dragging a card before or after another one.</summary>
public class OrderTests
{
    private sealed record Card(string Name);

    private static readonly Card A = new("A"), B = new("B"), C = new("C"), D = new("D");

    private static string Apply(bool after, Card item, Card target)
    {
        var list = new List<Card> { A, B, C, D };
        int to = DeviceOrder.NewIndex(list, item, target, after);
        if (to >= 0)
        {
            list.Remove(item);
            list.Insert(to, item);
        }
        return string.Concat(list.Select(c => c.Name));
    }

    [Fact]
    public void DragForward() => Assert.Equal("BCAD", Apply(after: true, A, C));

    [Fact]
    public void DragForwardBefore() => Assert.Equal("BACD", Apply(after: false, A, C));

    [Fact]
    public void DragBackward() => Assert.Equal("DABC", Apply(after: false, D, A));

    [Fact]
    public void DragToEnd() => Assert.Equal("BCDA", Apply(after: true, A, D));

    [Fact]
    public void DropOnOwnPlace_ChangesNothing()
    {
        var list = new List<Card> { A, B, C, D };
        Assert.Equal(-1, DeviceOrder.NewIndex(list, B, B, after: true));
        Assert.Equal(-1, DeviceOrder.NewIndex(list, B, C, after: false)); // B is already right before C
        Assert.Equal(-1, DeviceOrder.NewIndex(list, B, A, after: true));  // B is already right after A
    }

    [Fact]
    public void OldFiles_StartSortedByName()
    {
        var sorted = DeviceOrder.ByName(new[]
        {
            new DeviceConfig { Name = "tiskarna" }, new DeviceConfig { Name = "3d tiskarna" }, new DeviceConfig { Name = "Chodba" },
        });
        Assert.Equal(new[] { "3d tiskarna", "Chodba", "tiskarna" }, sorted.Select(d => d.Name));
    }
}
