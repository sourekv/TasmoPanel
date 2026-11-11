using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using TasmoPanel.Models;

namespace TasmoPanel.Views;

/// <summary>
/// Line drawings of the power button icons, in a 20×20 box, drawn with a round-capped stroke
/// (no fill) so that every icon sits in the centre of the button and follows the theme colours.
/// </summary>
public static class DeviceIcons
{
    private static readonly Dictionary<DeviceIcon, string> Paths = new()
    {
        [DeviceIcon.Power] = "M 5.4,4.45 A 8,8 0 1 0 14.6,4.45 M 10,1 L 10,9.5",
        // Type E/F wall socket: plate, two holes, earth pin at the top
        [DeviceIcon.Socket] = "M 18.5,10 A 8.5,8.5 0 1 1 1.5,10 A 8.5,8.5 0 1 1 18.5,10 " +
                              "M 7.1,10.5 A 0.6,0.6 0 1 1 5.9,10.5 A 0.6,0.6 0 1 1 7.1,10.5 " +
                              "M 14.1,10.5 A 0.6,0.6 0 1 1 12.9,10.5 A 0.6,0.6 0 1 1 14.1,10.5 M 10,1.5 L 10,4.5",
        [DeviceIcon.Light] = "M 7.5,15 L 7.5,13 A 6,6 0 1 1 12.5,13 L 12.5,15 Z M 8.2,18.3 L 11.8,18.3",
        [DeviceIcon.Lamp] = "M 6.5,2 L 13.5,2 L 16.5,9 L 3.5,9 Z M 10,9 L 10,17.5 M 6,18 L 14,18",
        [DeviceIcon.Fan] = "M 11.2,10 A 1.2,1.2 0 1 1 8.8,10 A 1.2,1.2 0 1 1 11.2,10 " +
                           "M 10,7.6 C 6.8,6.2 7.2,1.6 10,1.4 C 13.6,1.2 13.2,5.6 10,7.6 Z " +
                           "M 12.08,11.2 C 14.89,9.13 18.67,11.78 17.45,14.3 C 15.82,17.52 12.21,14.97 12.08,11.2 Z " +
                           "M 7.92,11.2 C 8.31,14.67 4.13,16.62 2.55,14.3 C 0.58,11.28 4.59,9.43 7.92,11.2 Z",
        // Radiator: fins on a bottom pipe, with two feet
        [DeviceIcon.Heating] = "M 3,2.5 L 3,15.5 M 7.7,2.5 L 7.7,15.5 M 12.3,2.5 L 12.3,15.5 M 17,2.5 L 17,15.5 " +
                               "M 3,15.5 L 17,15.5 M 3,15.5 L 3,18 M 17,15.5 L 17,18",
        [DeviceIcon.Water] = "M 10,1.5 C 10,1.5 3.5,8.5 3.5,12.5 A 6.5,6.5 0 0 0 16.5,12.5 C 16.5,8.5 10,1.5 10,1.5 Z",
        // TV with an antenna
        [DeviceIcon.Tv] = "M 2,5.5 L 18,5.5 L 18,17.5 L 2,17.5 Z M 6.5,1.5 L 10,5 L 13.5,1.5",
        // Monitor on a stand
        [DeviceIcon.Computer] = "M 2,2.5 L 18,2.5 L 18,13 L 2,13 Z M 10,13 L 10,17.5 M 6,17.8 L 14,17.8",
        [DeviceIcon.Printer] = "M 5,7 L 5,2 L 15,2 L 15,7 M 5,14 L 2,14 L 2,7 L 18,7 L 18,14 L 15,14 M 5,11 L 15,11 L 15,18 L 5,18 Z",
        // Cup with a handle and steam
        [DeviceIcon.Coffee] = "M 2.5,8 L 13.5,8 L 13.5,13.5 A 4,4 0 0 1 9.5,17.5 L 6.5,17.5 A 4,4 0 0 1 2.5,13.5 Z " +
                              "M 13.5,9.5 L 15,9.5 A 2.5,2.5 0 0 1 15,14.5 L 13.5,14.5 M 6,2 L 6,4.5 M 10,2 L 10,4.5",
        // Sprout
        [DeviceIcon.Garden] = "M 10,18 L 10,9 M 10,11.5 C 10,7.5 7,5 2.5,5 C 2.5,9 5.5,11.5 10,11.5 Z " +
                              "M 10,9 C 10,5 12.5,2 17.5,2 C 17.5,6 14.5,9 10,9 Z M 5.5,18 L 14.5,18",
    };

    private static readonly Dictionary<DeviceIcon, Geometry> Cache = new();

    public static Geometry Geometry(DeviceIcon icon)
    {
        if (Cache.TryGetValue(icon, out var geometry)) return geometry;
        geometry = System.Windows.Media.Geometry.Parse(Paths.TryGetValue(icon, out var data) ? data : Paths[DeviceIcon.Power]);
        geometry.Freeze();
        return Cache[icon] = geometry;
    }

    /// <summary>All icons in menu order.</summary>
    public static IReadOnlyList<DeviceIcon> All { get; } = Enum.GetValues<DeviceIcon>();

    public static bool HasDrawing(DeviceIcon icon) => Paths.ContainsKey(icon);
}

/// <summary>DeviceIcon → its line drawing; anything else (e.g. null for "same as device") → no drawing.</summary>
public sealed class IconGeometryConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DeviceIcon icon ? DeviceIcons.Geometry(icon) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
