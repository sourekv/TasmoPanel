using System.Windows;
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

    // Two rows of cards 300×200 with 14 px gaps: A B C / D
    private static readonly Rect[] Grid =
    {
        new(0, 0, 300, 200), new(314, 0, 300, 200), new(628, 0, 300, 200), new(0, 214, 300, 200),
    };

    // One column: A / B / C
    private static readonly Rect[] Column = { new(0, 0, 300, 200), new(0, 214, 300, 200), new(0, 428, 300, 200) };

    [Theory]
    [InlineData(50, 100, 0, false)]    // left half of A
    [InlineData(500, 100, 1, true)]    // right half of B
    [InlineData(307, 100, 0, true)]    // gap between A and B, nearer to A's right edge
    [InlineData(900, 300, 3, true)]    // empty space right of D in its row: after D
    [InlineData(500, 207, 1, true)]    // gap between the rows: nearest card (B above)
    [InlineData(100, 600, 3, true)]    // below all cards: the end
    public void DropTarget_InRows(double x, double y, int index, bool after)
    {
        var drop = DeviceOrder.DropTarget(Grid, new Point(x, y));
        Assert.Equal((index, after, false), drop);
    }

    [Theory]
    [InlineData(150, 50, 0, false)]    // upper half of A: above A
    [InlineData(150, 300, 1, false)]   // upper half of B
    [InlineData(150, 380, 1, true)]    // lower half of B: below B
    [InlineData(250, 380, 1, true)]    // right side does not matter in a column
    [InlineData(150, 900, 2, true)]    // below everything: the end
    public void DropTarget_InColumn(double x, double y, int index, bool after)
    {
        var drop = DeviceOrder.DropTarget(Column, new Point(x, y));
        Assert.Equal((index, after, true), drop);
    }

    [Fact]
    public void DropTarget_NoCards() => Assert.Null(DeviceOrder.DropTarget(Array.Empty<Rect>(), new Point(0, 0)));
}
