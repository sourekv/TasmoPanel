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
}

public record SensorValue(string Label, string Value);
