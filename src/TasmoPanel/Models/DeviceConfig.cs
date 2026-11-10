namespace TasmoPanel.Models;

public enum DeviceKind
{
    Tasmota,
    ShellyGen1,
    ShellyGen2,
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
}

/// <summary>Live state read from a device.</summary>
public class DeviceState
{
    public List<bool> Power { get; } = new();
    public int? Dimmer { get; set; }
    public string? Color { get; set; }
    public List<SensorValue> Sensors { get; } = new();
    /// <summary>Tasmota PowerLock: the device refuses relay changes.</summary>
    public bool PowerLocked { get; set; }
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
