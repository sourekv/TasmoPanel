using System.Windows;
using TasmoPanel.Models;

namespace TasmoPanel.Services;

/// <summary>
/// Order of the device cards. The order is the order of devices.json; cards are shown in it, in every
/// room view, and new devices are added at the end. The user changes it by dragging cards.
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
    /// Where a card dropped at <paramref name="pointer"/> goes, given the bounds of the visible cards in display order
    /// (all in the same coordinates). Returns the index of the card to drop next to, whether it goes after it, and
    /// whether the cards form a single column (then before/after is above/below, otherwise left/right).
    /// Below all cards means the end; elsewhere the nearest card (in the pointer's row, if it is in one) decides,
    /// by the half of it the pointer is over.
    /// </summary>
    public static (int Index, bool After, bool Column)? DropTarget(IReadOnlyList<Rect> cards, Point pointer)
    {
        if (cards.Count == 0) return null;
        bool column = cards.All(r => Math.Abs(r.X - cards[0].X) < 1);
        if (pointer.Y > cards.Max(r => r.Bottom)) return (cards.Count - 1, true, column);

        // Prefer the row the pointer is in, so the empty space right of a row's last card means "after it".
        var candidates = Enumerable.Range(0, cards.Count).Where(i => pointer.Y >= cards[i].Top && pointer.Y <= cards[i].Bottom).ToList();
        if (candidates.Count == 0) candidates = Enumerable.Range(0, cards.Count).ToList();

        int nearest = candidates[0];
        double best = double.MaxValue;
        foreach (int i in candidates)
        {
            var r = cards[i];
            double dx = Math.Max(Math.Max(r.Left - pointer.X, pointer.X - r.Right), 0);
            double dy = Math.Max(Math.Max(r.Top - pointer.Y, pointer.Y - r.Bottom), 0);
            double distance = dx * dx + dy * dy;
            if (distance < best) { best = distance; nearest = i; }
        }
        var card = cards[nearest];
        bool after = column ? pointer.Y > card.Top + card.Height / 2 : pointer.X > card.Left + card.Width / 2;
        return (nearest, after, column);
    }

    /// <summary>Initial order for files of version 0.6 and older, which were shown sorted by name.</summary>
    public static List<DeviceConfig> ByName(IEnumerable<DeviceConfig> devices) =>
        devices.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
}
