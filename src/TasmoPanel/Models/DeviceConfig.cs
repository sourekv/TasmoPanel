namespace TasmoPanel.Models;

public enum DeviceKind
{
    Tasmota,
    ShellyGen1,
    ShellyGen2,
}

/// <summary>What a relay channel switches; only changes the picture on its power button.</summary>
public enum DeviceIcon
{
    Power,
    Socket,
    Light,
    Lamp,
    Fan,
    Heating,
    Water,
    Tv,
    Computer,
    Printer,
    Coffee,
    Garden,
}

/// <summary>Persisted device definition (what the user configured).</summary>
public class DeviceConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Host { get; set; } = "";
    public DeviceKind Kind { get; set; } = DeviceKind.Tasmota;
    public string Room { get; set; } = "";
    /// <summary>Optional web password (Tasmota user "admin" / Shelly gen1 basic auth).</summary>
    public string? Password { get; set; }
    /// <summary>Icon of all channels unless a channel has its own in <see cref="ChannelIcons"/>.</summary>
    public DeviceIcon Icon { get; set; } = DeviceIcon.Power;
    /// <summary>Per-channel overrides of <see cref="Icon"/>, keyed by zero-based channel index. Null when none.</summary>
    public Dictionary<int, DeviceIcon>? ChannelIcons { get; set; }
    /// <summary>The card starts a new row of cards, even if it would fit next to the previous one.</summary>
    public bool NewRow { get; set; }
    /// <summary>Ask before the app switches the device off (protection against an accidental click).</summary>
    public bool ConfirmOff { get; set; }

    public DeviceIcon IconFor(int channel) =>
        ChannelIcons != null && ChannelIcons.TryGetValue(channel, out var icon) ? icon : Icon;

    /// <summary>Sets a channel's own icon; null, or the device icon, removes the override.</summary>
    public void SetChannelIcon(int channel, DeviceIcon? icon)
    {
        if (icon == null || icon == Icon)
        {
            ChannelIcons?.Remove(channel);
            if (ChannelIcons is { Count: 0 }) ChannelIcons = null;
            return;
        }
        (ChannelIcons ??= new())[channel] = icon.Value;
    }

    /// <summary>Changes the device icon; overrides equal to the new icon become redundant and are removed.</summary>
    public void SetDeviceIcon(DeviceIcon icon)
    {
        Icon = icon;
        if (ChannelIcons == null) return;
        foreach (var key in ChannelIcons.Where(kv => kv.Value == icon).Select(kv => kv.Key).ToList())
            ChannelIcons.Remove(key);
        if (ChannelIcons.Count == 0) ChannelIcons = null;
    }
}

/// <summary>Live state read from a device.</summary>
public class DeviceState
{
    public List<bool> Power { get; } = new();
    public int? Dimmer { get; set; }
    public string? Color { get; set; }
    public List<SensorValue> Sensors { get; } = new();
}

/// <summary>
/// One reading. <paramref name="Field"/> is the device's field name (e.g. "Temperature", used as the
/// translation key), <paramref name="Source"/> an optional sensor name shown before it (e.g. "DS18B20"),
/// <paramref name="Index"/> an optional channel number shown after it.
/// </summary>
public record SensorValue(string Field, string Value, string? Source = null, int? Index = null)
{
    /// <summary>Untranslated label, used by the console tool.</summary>
    public string Label => string.Join(" ", new[] { Source, Field, Index?.ToString() }.Where(s => !string.IsNullOrEmpty(s)));
}
