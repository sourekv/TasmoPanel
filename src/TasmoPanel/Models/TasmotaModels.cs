using System.Text.Json.Serialization;

namespace TasmoPanel.Models;

/// <summary>Tasmota timer action.</summary>
public enum TimerAction { Off = 0, On = 1, Toggle = 2, Rule = 3 }

/// <summary>Tasmota timer mode: fixed time, or an offset from sunrise / sunset.</summary>
public enum TimerMode { Time = 0, Sunrise = 1, Sunset = 2 }

/// <summary>
/// One Tasmota timer (Timer1..Timer16), serialized exactly as the device expects:
/// <c>{"Enable":1,"Mode":0,"Time":"07:00","Window":0,"Days":"0111110","Repeat":1,"Output":1,"Action":1}</c>.
/// Days are 7 characters Sunday..Saturday, '1' = active.
/// </summary>
public class TasmotaTimer
{
    [JsonIgnore] public int Index { get; set; }

    public int Enable { get; set; }
    public int Mode { get; set; }
    /// <summary>"HH:MM"; for sunrise/sunset modes an offset, optionally prefixed with "-".</summary>
    public string Time { get; set; } = "00:00";
    /// <summary>Random window in minutes (0–15) around the time.</summary>
    public int Window { get; set; }
    public string Days { get; set; } = "0000000";
    public int Repeat { get; set; }
    /// <summary>Relay number, 1-based.</summary>
    public int Output { get; set; } = 1;
    public int Action { get; set; }

    /// <summary>A slot counts as used when it is enabled or differs from the factory default.</summary>
    [JsonIgnore]
    public bool IsUsed => Enable != 0 || Days != "0000000" || Time != "00:00" || Action != 0 || Mode != 0 || Repeat != 0;

    public bool DayActive(DayOfWeek day) => Days.Length == 7 && Days[(int)day] == '1';

    public TasmotaTimer Clone() => (TasmotaTimer)MemberwiseClone();
}

/// <summary>Everything the detail window shows, read with one <c>Status 0</c> plus <c>Timers</c>.</summary>
public class TasmotaDetails
{
    /// <summary>Info rows in display order: dictionary key suffix (Info.&lt;key&gt;) and value.</summary>
    public List<KeyValuePair<string, string>> Info { get; } = new();
    public EnergyDetails? Energy { get; set; }
    public bool PowerLocked { get; set; }
    public int? PowerOnState { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? DeviceTime { get; set; }
    public string? Sunrise { get; set; }
    public string? Sunset { get; set; }
    public bool TimersEnabled { get; set; }
    public List<TasmotaTimer> Timers { get; } = new();
}

public class EnergyDetails
{
    public double? Power { get; set; }
    public double? ApparentPower { get; set; }
    public double? ReactivePower { get; set; }
    public double? Factor { get; set; }
    public double? Voltage { get; set; }
    public double? Current { get; set; }
    public double? Today { get; set; }
    public double? Yesterday { get; set; }
    public double? Total { get; set; }
    public string? TotalStartTime { get; set; }
}

/// <summary>Which energy counter to reset.</summary>
public enum EnergyCounter { Today, Yesterday, Total }
