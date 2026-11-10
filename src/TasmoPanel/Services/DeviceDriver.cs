using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TasmoPanel.Models;

namespace TasmoPanel.Services;

/// <summary>Talks to one device directly over its local HTTP API (no cloud, no MQTT).</summary>
public abstract class DeviceDriver
{
    protected static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };

    protected DeviceDriver(DeviceConfig config) => Config = config;

    public DeviceConfig Config { get; }

    public abstract Task<DeviceState> GetStateAsync(CancellationToken ct = default);
    public abstract Task SetPowerAsync(int channel, bool on, CancellationToken ct = default);
    public abstract Task SetDimmerAsync(int value, CancellationToken ct = default);
    public virtual Task SetColorAsync(string hex, CancellationToken ct = default) => Task.CompletedTask;

    public static DeviceDriver Create(DeviceConfig config) => config.Kind switch
    {
        DeviceKind.ShellyGen1 => new ShellyGen1Driver(config),
        DeviceKind.ShellyGen2 => new ShellyGen2Driver(config),
        _ => new TasmotaDriver(config),
    };

    protected async Task<JsonElement> GetJsonAsync(string pathAndQuery, CancellationToken ct, bool basicAuth = false)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"http://{Config.Host}{pathAndQuery}");
        if (basicAuth && !string.IsNullOrEmpty(Config.Password))
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"admin:{Config.Password}"));
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
        }
        using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    protected static string Num(JsonElement e) => e.ValueKind == JsonValueKind.Number
        ? e.GetDouble().ToString("0.##", CultureInfo.CurrentCulture)
        : e.ToString();
}

public class TasmotaDriver : DeviceDriver
{
    private static readonly Regex PowerKey = new(@"^POWER(\d*)$", RegexOptions.Compiled);

    // Sensor fields worth showing on a card, with units.
    private static readonly Dictionary<string, string> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Temperature"] = "°", ["Humidity"] = "%", ["DewPoint"] = "°", ["Pressure"] = " hPa",
        ["Illuminance"] = " lx", ["CarbonDioxide"] = " ppm", ["Power"] = " W", ["Voltage"] = " V",
        ["Current"] = " A", ["Today"] = " kWh", ["Total"] = " kWh",
    };

    public TasmotaDriver(DeviceConfig config) : base(config) { }

    /// <summary>Runs one Tasmota command. Throws when the device does not know the command.</summary>
    public async Task<JsonElement> Cmd(string command, CancellationToken ct = default)
    {
        var q = "/cm?cmnd=" + Uri.EscapeDataString(command);
        if (!string.IsNullOrEmpty(Config.Password))
            q += "&user=admin&password=" + Uri.EscapeDataString(Config.Password);
        var result = await GetJsonAsync(q, ct).ConfigureAwait(false);
        if (result.TryGetProperty("Command", out var c) && c.GetString() == "Unknown")
            throw new NotSupportedException($"Tasmota does not support '{command}'.");
        return result;
    }

    public override async Task<DeviceState> GetStateAsync(CancellationToken ct = default)
    {
        var root = await Cmd("Status 0", ct).ConfigureAwait(false);
        var state = new DeviceState();
        if (root.TryGetProperty("Status", out var st) && st.TryGetProperty("PowerLock", out var pl))
            state.PowerLocked = pl.ToString() is { Length: > 0 } lockMask && lockMask != "0";

        if (root.TryGetProperty("StatusSTS", out var sts))
        {
            var powers = new SortedDictionary<int, bool>();
            foreach (var p in sts.EnumerateObject())
            {
                var m = PowerKey.Match(p.Name);
                if (m.Success && p.Value.ValueKind == JsonValueKind.String)
                    powers[m.Groups[1].Value.Length == 0 ? 1 : int.Parse(m.Groups[1].Value)] = p.Value.GetString() == "ON";
            }
            state.Power.AddRange(powers.Values);
            if (sts.TryGetProperty("Dimmer", out var d) && d.ValueKind == JsonValueKind.Number) state.Dimmer = d.GetInt32();
            if (sts.TryGetProperty("Color", out var c) && c.ValueKind == JsonValueKind.String) state.Color = c.GetString();
        }

        if (root.TryGetProperty("StatusSNS", out var sns))
        {
            foreach (var sensor in sns.EnumerateObject())
            {
                if (sensor.Value.ValueKind != JsonValueKind.Object) continue;
                foreach (var field in sensor.Value.EnumerateObject())
                {
                    if (!Units.TryGetValue(field.Name, out var unit) || field.Value.ValueKind != JsonValueKind.Number) continue;
                    state.Sensors.Add(new SensorValue(field.Name, Num(field.Value) + unit,
                        Source: sensor.Name == "ENERGY" ? null : sensor.Name));
                }
            }
        }
        return state;
    }

    public override Task SetPowerAsync(int channel, bool on, CancellationToken ct = default) =>
        Cmd($"Power{channel + 1} {(on ? "ON" : "OFF")}", ct);

    public override Task SetDimmerAsync(int value, CancellationToken ct = default) =>
        Cmd($"Dimmer {Math.Clamp(value, 0, 100)}", ct);

    public override Task SetColorAsync(string hex, CancellationToken ct = default) =>
        Cmd($"Color {hex.TrimStart('#')}", ct);

    // ------------------------------------------------------------ detail window

    private static string Str(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var v)
            ? v.ValueKind switch
            {
                JsonValueKind.Array => string.Join(", ", v.EnumerateArray().Select(x => x.ToString()).Where(x => x.Length > 0)),
                JsonValueKind.Number => Num(v),
                _ => v.ToString(),
            }
            : "";

    private static double? Dbl(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble() : null;

    private static JsonElement Obj(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var v) ? v : default;

    /// <summary>Reads Status 0, Timers and the location for the detail window.</summary>
    public async Task<TasmotaDetails> GetDetailsAsync(CancellationToken ct = default)
    {
        var root = await Cmd("Status 0", ct).ConfigureAwait(false);
        var d = new TasmotaDetails();
        var st = Obj(root, "Status");
        var prm = Obj(root, "StatusPRM");
        var fwr = Obj(root, "StatusFWR");
        var net = Obj(root, "StatusNET");
        var mqt = Obj(root, "StatusMQT");
        var tim = Obj(root, "StatusTIM");
        var sts = Obj(root, "StatusSTS");
        var wifi = Obj(sts, "Wifi");
        var energy = Obj(Obj(root, "StatusSNS"), "ENERGY");

        void Add(string key, string value) { if (!string.IsNullOrWhiteSpace(value)) d.Info.Add(new(key, value)); }
        Add("DeviceName", Str(st, "DeviceName"));
        Add("FriendlyName", Str(st, "FriendlyName"));
        Add("Firmware", Str(fwr, "Version"));
        Add("BuildDate", Str(fwr, "BuildDateTime").Replace('T', ' '));
        Add("Hardware", Str(fwr, "Hardware"));
        Add("Uptime", FormatUptime(Str(sts, "Uptime")));
        Add("RestartReason", Str(prm, "RestartReason"));
        Add("BootCount", Str(prm, "BootCount"));
        Add("Hostname", Str(net, "Hostname"));
        Add("IpAddress", Str(net, "IPAddress"));
        Add("Gateway", Str(net, "Gateway"));
        Add("Mac", Str(net, "Mac"));
        Add("WifiSsid", Str(wifi, "SSId"));
        var signal = Str(wifi, "Signal");
        var rssi = Str(wifi, "RSSI");
        Add("WifiSignal", signal.Length > 0 ? $"{signal} dBm ({rssi} %)" : "");
        Add("WifiChannel", Str(wifi, "Channel"));
        Add("Mqtt", Str(mqt, "MqttHost") is { Length: > 0 } host ? $"{host}:{Str(mqt, "MqttPort")}" : "-");
        Add("Topic", Str(st, "Topic"));
        Add("Timezone", Str(tim, "Timezone"));
        Add("FreeMemory", Str(sts, "Heap") is { Length: > 0 } heap ? heap + " kB" : "");

        d.PowerLocked = Str(st, "PowerLock") is { Length: > 0 } mask && mask != "0";
        if (st.ValueKind == JsonValueKind.Object && st.TryGetProperty("PowerOnState", out var pos) && pos.ValueKind == JsonValueKind.Number)
            d.PowerOnState = pos.GetInt32();
        d.DeviceTime = Str(tim, "Local").Replace('T', ' ');
        d.Sunrise = Str(tim, "Sunrise");
        d.Sunset = Str(tim, "Sunset");

        if (energy.ValueKind == JsonValueKind.Object)
        {
            d.Energy = new EnergyDetails
            {
                Power = Dbl(energy, "Power"),
                ApparentPower = Dbl(energy, "ApparentPower"),
                ReactivePower = Dbl(energy, "ReactivePower"),
                Factor = Dbl(energy, "Factor"),
                Voltage = Dbl(energy, "Voltage"),
                Current = Dbl(energy, "Current"),
                Today = Dbl(energy, "Today"),
                Yesterday = Dbl(energy, "Yesterday"),
                Total = Dbl(energy, "Total"),
                TotalStartTime = Str(energy, "TotalStartTime").Replace('T', ' '),
            };
        }

        var timers = await Cmd("Timers", ct).ConfigureAwait(false);
        d.TimersEnabled = Str(timers, "Timers") is "ON" or "1";
        for (int i = 1; i <= 16; i++)
        {
            if (!timers.TryGetProperty($"Timer{i}", out var t)) continue;
            var timer = t.Deserialize<TasmotaTimer>() ?? new TasmotaTimer();
            timer.Index = i;
            d.Timers.Add(timer);
        }

        try
        {
            d.Latitude = Dbl(await Cmd("Latitude", ct).ConfigureAwait(false), "Latitude");
            d.Longitude = Dbl(await Cmd("Longitude", ct).ConfigureAwait(false), "Longitude");
        }
        catch (NotSupportedException) { /* builds without sunrise support */ }

        return d;
    }

    /// <summary>"12T21:31:18" -> "12 d 21:31:18".</summary>
    private static string FormatUptime(string uptime)
    {
        var parts = uptime.Split('T');
        return parts.Length == 2 ? $"{parts[0]} d {parts[1]}" : uptime;
    }

    public async Task<TasmotaTimer> SetTimerAsync(TasmotaTimer timer, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(timer);
        var result = await Cmd($"Timer{timer.Index} {json}", ct).ConfigureAwait(false);
        var saved = result.TryGetProperty($"Timer{timer.Index}", out var t) ? t.Deserialize<TasmotaTimer>() : null;
        if (saved == null) throw new InvalidOperationException("Unexpected answer to Timer command.");
        saved.Index = timer.Index;
        return saved;
    }

    /// <summary>Resets a timer slot to factory defaults (Timer&lt;x&gt; 0).</summary>
    public Task ClearTimerAsync(int index, CancellationToken ct = default) => Cmd($"Timer{index} 0", ct);

    public Task SetTimersEnabledAsync(bool on, CancellationToken ct = default) => Cmd($"Timers {(on ? 1 : 0)}", ct);

    public Task SetPowerLockAsync(bool locked, CancellationToken ct = default) => Cmd($"PowerLock {(locked ? 1 : 0)}", ct);

    public Task SetPowerOnStateAsync(int value, CancellationToken ct = default) => Cmd($"PowerOnState {value}", ct);

    public async Task SetLocationAsync(double latitude, double longitude, CancellationToken ct = default)
    {
        var inv = CultureInfo.InvariantCulture;
        await Cmd($"Latitude {latitude.ToString("0.######", inv)}", ct).ConfigureAwait(false);
        await Cmd($"Longitude {longitude.ToString("0.######", inv)}", ct).ConfigureAwait(false);
    }

    public Task ResetEnergyAsync(EnergyCounter counter, CancellationToken ct = default) => Cmd(counter switch
    {
        EnergyCounter.Today => "EnergyToday 0",
        EnergyCounter.Yesterday => "EnergyYesterday 0",
        _ => "EnergyTotal 0",
    }, ct);

    public Task RestartAsync(CancellationToken ct = default) => Cmd("Restart 1", ct);
}


public class ShellyGen1Driver : DeviceDriver
{
    private bool _isLight;

    public ShellyGen1Driver(DeviceConfig config) : base(config) { }

    public override async Task<DeviceState> GetStateAsync(CancellationToken ct = default)
    {
        var root = await GetJsonAsync("/status", ct, basicAuth: true).ConfigureAwait(false);
        var state = new DeviceState();

        if (root.TryGetProperty("relays", out var relays) && relays.GetArrayLength() > 0)
        {
            _isLight = false;
            foreach (var r in relays.EnumerateArray()) state.Power.Add(r.GetProperty("ison").GetBoolean());
        }
        else if (root.TryGetProperty("lights", out var lights))
        {
            _isLight = true;
            foreach (var l in lights.EnumerateArray())
            {
                state.Power.Add(l.GetProperty("ison").GetBoolean());
                if (state.Dimmer is null && l.TryGetProperty("brightness", out var b)) state.Dimmer = b.GetInt32();
            }
        }

        if (root.TryGetProperty("meters", out var meters))
        {
            int i = 0, count = meters.GetArrayLength();
            foreach (var m in meters.EnumerateArray())
            {
                i++;
                if (m.TryGetProperty("power", out var p))
                    state.Sensors.Add(new SensorValue("Power", Num(p) + " W", Index: count > 1 ? i : null));
            }
        }
        if (root.TryGetProperty("tmp", out var tmp) && tmp.TryGetProperty("tC", out var tc))
            state.Sensors.Add(new SensorValue("Temperature", Num(tc) + "°"));
        if (root.TryGetProperty("hum", out var hum) && hum.TryGetProperty("value", out var hv))
            state.Sensors.Add(new SensorValue("Humidity", Num(hv) + "%"));
        return state;
    }

    public override Task SetPowerAsync(int channel, bool on, CancellationToken ct = default) =>
        GetJsonAsync($"/{(_isLight ? "light" : "relay")}/{channel}?turn={(on ? "on" : "off")}", ct, basicAuth: true);

    public override Task SetDimmerAsync(int value, CancellationToken ct = default) =>
        GetJsonAsync($"/light/0?brightness={Math.Clamp(value, 1, 100)}", ct, basicAuth: true);
}

public class ShellyGen2Driver : DeviceDriver
{
    // Component prefix used for switching: "switch" or "light".
    private string _component = "switch";

    public ShellyGen2Driver(DeviceConfig config) : base(config) { }

    public override async Task<DeviceState> GetStateAsync(CancellationToken ct = default)
    {
        var root = await GetJsonAsync("/rpc/Shelly.GetStatus", ct).ConfigureAwait(false);
        var state = new DeviceState();
        var switches = new SortedDictionary<int, JsonElement>();
        var lights = new SortedDictionary<int, JsonElement>();

        foreach (var p in root.EnumerateObject())
        {
            var parts = p.Name.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1], out var idx)) continue;
            switch (parts[0])
            {
                case "switch": switches[idx] = p.Value; break;
                case "light": lights[idx] = p.Value; break;
                case "temperature" when p.Value.TryGetProperty("tC", out var t):
                    state.Sensors.Add(new SensorValue("Temperature", Num(t) + "°")); break;
                case "humidity" when p.Value.TryGetProperty("rh", out var h):
                    state.Sensors.Add(new SensorValue("Humidity", Num(h) + "%")); break;
            }
        }

        _component = switches.Count == 0 && lights.Count > 0 ? "light" : "switch";
        foreach (var s in (_component == "light" ? lights : switches).Values)
        {
            state.Power.Add(s.TryGetProperty("output", out var o) && o.GetBoolean());
            if (s.TryGetProperty("brightness", out var b) && state.Dimmer is null) state.Dimmer = b.GetInt32();
            if (s.TryGetProperty("apower", out var ap))
                state.Sensors.Add(new SensorValue("Power", Num(ap) + " W"));
        }
        return state;
    }

    public override Task SetPowerAsync(int channel, bool on, CancellationToken ct = default) =>
        GetJsonAsync($"/rpc/{(_component == "light" ? "Light" : "Switch")}.Set?id={channel}&on={(on ? "true" : "false")}", ct);

    public override Task SetDimmerAsync(int value, CancellationToken ct = default) =>
        GetJsonAsync($"/rpc/Light.Set?id=0&brightness={Math.Clamp(value, 0, 100)}", ct);
}
