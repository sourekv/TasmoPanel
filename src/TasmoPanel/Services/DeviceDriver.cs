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

    private Task<JsonElement> Cmd(string command, CancellationToken ct)
    {
        var q = "/cm?cmnd=" + Uri.EscapeDataString(command);
        if (!string.IsNullOrEmpty(Config.Password))
            q += "&user=admin&password=" + Uri.EscapeDataString(Config.Password);
        return GetJsonAsync(q, ct);
    }

    public override async Task<DeviceState> GetStateAsync(CancellationToken ct = default)
    {
        var root = await Cmd("Status 0", ct).ConfigureAwait(false);
        var state = new DeviceState();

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
