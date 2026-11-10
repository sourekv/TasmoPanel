using TasmoPanel.Localization;
using TasmoPanel.Models;

namespace TasmoPanel.Services;

/// <summary>
/// Room names. Rooms are stored in settings.json (so an empty room stays in the list) and as the
/// <see cref="DeviceConfig.Room"/> of each device. Names are compared case-insensitively.
/// </summary>
public static class RoomBook
{
    public static readonly StringComparer Comparer = StringComparer.CurrentCultureIgnoreCase;

    /// <summary>Stored rooms plus rooms used by devices, without duplicates, sorted.</summary>
    public static List<string> Merge(IEnumerable<string>? stored, IEnumerable<DeviceConfig> devices) =>
        (stored ?? Enumerable.Empty<string>())
            .Concat(devices.Select(d => d.Room))
            .Select(r => r.Trim())
            .Where(r => r.Length > 0)
            .Distinct(Comparer)
            .OrderBy(r => r, StringComparer.CurrentCulture)
            .ToList();

    /// <summary>
    /// Localized error for a new name, or null when it can be used. <paramref name="current"/> is the
    /// room being renamed (it may keep its name or change only the letter case).
    /// </summary>
    public static string? Validate(string name, IEnumerable<string> existing, string? current = null)
    {
        name = name.Trim();
        if (name.Length == 0) return L.ErrRoomName;
        if (existing.Any(r => Comparer.Equals(r, name) && !Comparer.Equals(r, current ?? "")))
            return L.ErrRoomExists(name);
        return null;
    }

    /// <summary>Moves the devices of room <paramref name="from"/> to <paramref name="to"/> ("" = no room). Returns how many moved.</summary>
    public static int Move(IEnumerable<DeviceConfig> devices, string from, string to)
    {
        int moved = 0;
        foreach (var d in devices.Where(d => Comparer.Equals(d.Room.Trim(), from)))
        {
            d.Room = to;
            moved++;
        }
        return moved;
    }
}
