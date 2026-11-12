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

    private static DeviceOrder.Drop Mk(int index, bool after, bool stack, int mark, DeviceOrder.DropSide side) =>
        new(index, after, stack, mark, side);

    public static TheoryData<double, double, DeviceOrder.Drop> RowCases() => new()
    {
        { 50, 100, Mk(0, false, false, 0, DeviceOrder.DropSide.Left) },    // left half of A: before A
        { 500, 100, Mk(1, true, false, 1, DeviceOrder.DropSide.Right) },   // right half of B: after B
        { 307, 100, Mk(0, true, false, 0, DeviceOrder.DropSide.Right) },   // gap between A and B, nearer to A
        { 900, 300, Mk(3, true, false, 3, DeviceOrder.DropSide.Right) },   // empty space right of D in its row: after D
        { 500, 207, Mk(3, false, true, 3, DeviceOrder.DropSide.Top) },     // gap between the rows: new row before D
        { 500, 195, Mk(3, false, true, 3, DeviceOrder.DropSide.Top) },     // bottom edge of B, just above D's row
        { 100, 600, Mk(3, true, true, 3, DeviceOrder.DropSide.Bottom) },   // below all cards: new row at the end
    };

    [Theory]
    [MemberData(nameof(RowCases))]
    public void DropTarget_InRows(double x, double y, DeviceOrder.Drop expected) =>
        Assert.Equal(expected, DeviceOrder.DropTarget(Grid, new Point(x, y), singleColumn: false));

    public static TheoryData<double, double, DeviceOrder.Drop> ColumnCases() => new()
    {
        { 150, 50, Mk(0, false, true, 0, DeviceOrder.DropSide.Top) },      // upper half of A: above A
        { 150, 380, Mk(1, true, true, 1, DeviceOrder.DropSide.Bottom) },   // lower half of B: below B
        { 290, 380, Mk(1, true, true, 1, DeviceOrder.DropSide.Bottom) },   // right side does not matter
        { 150, 900, Mk(2, true, true, 2, DeviceOrder.DropSide.Bottom) },   // below everything: the end
    };

    [Theory]
    [MemberData(nameof(ColumnCases))]
    public void DropTarget_InColumn(double x, double y, DeviceOrder.Drop expected) =>
        Assert.Equal(expected, DeviceOrder.DropTarget(Column, new Point(x, y), singleColumn: true));

    [Fact]
    public void DropTarget_NoCards() => Assert.Null(DeviceOrder.DropTarget(Array.Empty<Rect>(), new Point(0, 0), false));

    // ------------------------------------------------------------ row breaks

    private sealed class Tile
    {
        public Tile(string name, bool newRow = false) { Name = name; NewRow = newRow; }
        public string Name { get; }
        public bool NewRow { get; set; }
    }

    /// <summary>Layout as text: rows separated by "|", e.g. "AB|C" (row breaks only, as in a wide window).</summary>
    private static string Rows(IEnumerable<Tile> list) =>
        string.Concat(list.Select((t, i) => (i > 0 && t.NewRow ? "|" : "") + t.Name));

    private static (List<Tile> List, Dictionary<string, Tile> ByName) Make(string layout)
    {
        var list = new List<Tile>();
        bool brk = false;
        foreach (char c in layout)
        {
            if (c == '|') { brk = true; continue; }
            list.Add(new Tile(c.ToString(), brk));
            brk = false;
        }
        return (list, list.ToDictionary(t => t.Name));
    }

    private static string Move(string layout, string item, string target, bool after, bool stack)
    {
        var (list, t) = Make(layout);
        DeviceOrder.Move(list, t[item], t[target], after, stack, x => x.NewRow, (x, v) => x.NewRow = v,
            (from, to) => { var x = list[from]; list.RemoveAt(from); list.Insert(to, x); });
        return Rows(list);
    }

    [Theory]
    [InlineData("AB", "B", "B", true, true, "A|B")]          // drop the last card below everything: under A
    [InlineData("A|B", "B", "A", true, false, "AB")]         // right of A: back next to it
    [InlineData("ABC", "A", "C", true, true, "BC|A")]        // new row at the end
    [InlineData("AB|CD", "D", "C", false, true, "AB|D|C")]   // into the gap above row CD: own row
    [InlineData("AB|CD", "C", "A", true, false, "ACB|D")]    // C leaves its row: D starts it instead
    [InlineData("A|B|C", "C", "A", false, false, "CA|B")]    // left of A in a stack: joins A's row
    [InlineData("A|B|C", "A", "C", true, true, "B|C|A")]     // column: below C
    [InlineData("A|B|C", "C", "B", false, true, "A|C|B")]    // column: above B
    public void Move_KeepsRows(string layout, string item, string target, bool after, bool stack, string expected) =>
        Assert.Equal(expected, Move(layout, item, target, after, stack));

    [Fact]
    public void Move_ReportsNoChange()
    {
        var (list, t) = Make("A|B");
        Assert.False(DeviceOrder.Changes(list, t["B"], t["B"], true, true, x => x.NewRow)); // already in its own last row
        Assert.False(DeviceOrder.Changes(list, t["A"], t["B"], false, true, x => x.NewRow)); // already right above B
    }
}
