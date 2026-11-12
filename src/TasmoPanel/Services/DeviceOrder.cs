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

    /// <summary>Initial order for files of version 0.6 and older, which were shown sorted by name.</summary>
    public static List<DeviceConfig> ByName(IEnumerable<DeviceConfig> devices) =>
        devices.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
}
