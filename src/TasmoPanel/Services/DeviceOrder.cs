using System.Windows;
using TasmoPanel.Models;

namespace TasmoPanel.Services;

/// <summary>
/// Order of the device cards. The order is the order of devices.json; cards are shown in it, in every
/// room view, and new devices are added at the end. Cards flow in rows; a card with
/// <see cref="DeviceConfig.NewRow"/> starts a new row. The user changes both by dragging cards.
/// </summary>
public static class DeviceOrder
{
    /// <summary>
    /// Index where <paramref name="item"/> has to go so that it ends up right before (or after) <paramref name="target"/>,
    /// counted after removing it from its old place; -1 when nothing changes.
    /// </summary>
    public static int NewIndex<T>(IList<T> list, T item, T target, bool after) where T : class
    {
        int from = list.IndexOf(item), at = list.IndexOf(target);
        if (from < 0 || at < 0 || ReferenceEquals(item, target)) return -1;
        int to = at + (after ? 1 : 0);
        if (from < to) to--; // removing the item shifts the later ones one place to the left
        return to == from ? -1 : to;
    }

    /// <summary>
    /// True when <see cref="Move"/> with the same arguments would change the order or a row break.
    /// </summary>
    public static bool Changes<T>(IList<T> list, T item, T target, bool after, bool stack, Func<T, bool> startsRow) where T : class
    {
        if (ReferenceEquals(item, target)) return after && stack && !startsRow(item);
        int to = NewIndex(list, item, target, after);
        bool itemBreak = stack || (!after && startsRow(target));
        int final = to >= 0 ? to : list.IndexOf(item);
        bool itemChanges = final > 0 && itemBreak != startsRow(item); // the first card's break means nothing
        return to >= 0 || itemChanges || (!after && stack != startsRow(target));
    }

    /// <summary>
    /// Moves <paramref name="item"/> right before or after <paramref name="target"/> and sets the row breaks
    /// (a card with a break starts a new row of cards):
    /// <list type="bullet">
    /// <item>after the target: the item starts a new row when <paramref name="stack"/> (it goes under the target), otherwise it joins the target's row;</item>
    /// <item>before the target: with <paramref name="stack"/> the item starts a new row and the target another one under it; otherwise the item takes over the target's break and the target joins the item's row;</item>
    /// <item>a card that followed the item in a row started by the item starts that row instead, so the rows it leaves stay as they were.</item>
    /// </list>
    /// Dropping the item after itself with <paramref name="stack"/> only gives it a break. Returns false when nothing changed.
    /// </summary>
    public static bool Move<T>(IList<T> list, T item, T target, bool after, bool stack,
                               Func<T, bool> startsRow, Action<T, bool> setStartsRow, Action<int, int> move) where T : class
    {
        if (!Changes(list, item, target, after, stack, startsRow)) return false;
        if (ReferenceEquals(item, target))
        {
            setStartsRow(item, true);
            return true;
        }
        bool itemBreak = stack || (!after && startsRow(target));
        int to = NewIndex(list, item, target, after);
        if (to >= 0)
        {
            int from = list.IndexOf(item);
            if (startsRow(item) && from + 1 < list.Count && !startsRow(list[from + 1])) setStartsRow(list[from + 1], true);
            move(from, to);
        }
        if (!after) setStartsRow(target, stack);
        setStartsRow(item, itemBreak);
        return true;
    }

    /// <summary>Result of <see cref="DropTarget"/>.</summary>
    /// <param name="Index">Card to drop next to.</param>
    /// <param name="After">Drop after it (otherwise before it).</param>
    /// <param name="Stack">Stack the cards: the dropped card starts a new row (see <see cref="Move"/>).</param>
    /// <param name="MarkIndex">Card that shows the drop marker.</param>
    /// <param name="MarkSide">Side of that card where the marker is shown.</param>
    public readonly record struct Drop(int Index, bool After, bool Stack, int MarkIndex, DropSide MarkSide);

    public enum DropSide { Left, Right, Top, Bottom }

    /// <summary>Distance above a row's top edge (covering the gap between rows) that means "a new row here".</summary>
    public const double RowGap = 26;

    /// <summary>
    /// Where a card dropped at <paramref name="pointer"/> goes, given the bounds of the visible cards in display order
    /// (all in the same coordinates). <paramref name="singleColumn"/>: no two cards fit side by side.
    /// <list type="bullet">
    /// <item>Single column: the nearest card; upper half = above it, lower half = below it.</item>
    /// <item>Below all cards: a new row at the end.</item>
    /// <item>In the gap above a row (up to <see cref="RowGap"/> above its top and a little into it): a new row there.</item>
    /// <item>Otherwise the nearest card (in the pointer's row, if it is in one): left half = before it, right half = after it, in its row.</item>
    /// </list>
    /// </summary>
    public static Drop? DropTarget(IReadOnlyList<Rect> cards, Point pointer, bool singleColumn)
    {
        if (cards.Count == 0) return null;

        if (singleColumn)
        {
            int n = Nearest(cards, Enumerable.Range(0, cards.Count), pointer);
            bool below = pointer.Y > cards[n].Top + cards[n].Height / 2;
            return new Drop(n, below, true, n, below ? DropSide.Bottom : DropSide.Top);
        }

        var rows = Enumerable.Range(0, cards.Count).GroupBy(i => Math.Round(cards[i].Top)).OrderBy(g => g.Key)
            .Select(g => g.OrderBy(i => cards[i].Left).ToList()).ToList();

        if (pointer.Y > cards.Max(r => r.Bottom))
            return new Drop(cards.Count - 1, true, true, rows[^1][0], DropSide.Bottom);

        foreach (var row in rows.Skip(1))
        {
            double top = cards[row[0]].Top;
            if (pointer.Y >= top - RowGap && pointer.Y < top + 10)
                return new Drop(row[0], false, true, row[0], DropSide.Top);
        }

        // Prefer the row the pointer is in, so the empty space right of a row's last card means "after it".
        var inRow = Enumerable.Range(0, cards.Count).Where(i => pointer.Y >= cards[i].Top && pointer.Y <= cards[i].Bottom).ToList();
        int nearest = Nearest(cards, inRow.Count > 0 ? inRow : Enumerable.Range(0, cards.Count), pointer);
        bool after = pointer.X > cards[nearest].Left + cards[nearest].Width / 2;
        return new Drop(nearest, after, false, nearest, after ? DropSide.Right : DropSide.Left);
    }

    private static int Nearest(IReadOnlyList<Rect> cards, IEnumerable<int> candidates, Point p)
    {
        int nearest = -1;
        double best = double.MaxValue;
        foreach (int i in candidates)
        {
            var r = cards[i];
            double dx = Math.Max(Math.Max(r.Left - p.X, p.X - r.Right), 0);
            double dy = Math.Max(Math.Max(r.Top - p.Y, p.Y - r.Bottom), 0);
            double distance = dx * dx + dy * dy;
            if (distance < best) { best = distance; nearest = i; }
        }
        return nearest;
    }

    /// <summary>Initial order for files of version 0.6 and older, which were shown sorted by name.</summary>
    public static List<DeviceConfig> ByName(IEnumerable<DeviceConfig> devices) =>
        devices.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
}
