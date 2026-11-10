using System.Diagnostics;
using TasmoPanel.Models;
using TasmoPanel.Services;

// Usage:
//   TasmoCli scan [range]              e.g. scan 192.168.2.0/24 (default: local networks)
//   TasmoCli state <host> [kind]       kind = Tasmota | ShellyGen1 | ShellyGen2
//   TasmoCli power <host> <on|off> [channel] [kind]
var cmd = args.FirstOrDefault() ?? "scan";
switch (cmd)
{
    case "scan":
    {
        var range = args.Length > 1 ? args[1] : string.Join(",", Discovery.LocalRanges());
        Console.WriteLine($"Scanning {range}");
        var sw = Stopwatch.StartNew();
        var found = await Discovery.ScanAsync(Discovery.ParseRanges(range), null, CancellationToken.None);
        Console.WriteLine($"Done in {sw.Elapsed.TotalSeconds:0.0} s, found {found.Count}:");
        foreach (var d in found) Console.WriteLine($"  {d.Host,-16} {d.Kind,-11} {d.Name}");
        break;
    }
    case "state":
    {
        var drv = DeviceDriver.Create(Cfg(args[1], args.ElementAtOrDefault(2)));
        Print(await drv.GetStateAsync());
        break;
    }
    case "details":
    {
        var drv = new TasmotaDriver(Cfg(args[1], "Tasmota"));
        var d = await drv.GetDetailsAsync();
        foreach (var (k, v) in d.Info) Console.WriteLine($"  {k,-14} {v}");
        Console.WriteLine($"  PowerLocked    {d.PowerLocked}\n  PowerOnState   {d.PowerOnState}\n  DeviceTime     {d.DeviceTime}");
        Console.WriteLine($"  Sun            {d.Sunrise} / {d.Sunset} at {d.Latitude}, {d.Longitude}");
        if (d.Energy is { } e)
            Console.WriteLine($"  Energy         {e.Power} W, {e.Voltage} V, {e.Current} A, PF {e.Factor}, today {e.Today}, yesterday {e.Yesterday}, total {e.Total} since {e.TotalStartTime}");
        Console.WriteLine($"  Timers {(d.TimersEnabled ? "ON" : "OFF")}, used: {string.Join(", ", d.Timers.Where(t => t.IsUsed).Select(t => t.Index))}");
        break;
    }
    case "power":
    {
        var drv = DeviceDriver.Create(Cfg(args[1], args.ElementAtOrDefault(4)));
        await drv.GetStateAsync();
        await drv.SetPowerAsync(int.Parse(args.ElementAtOrDefault(3) ?? "0"), args[2] == "on");
        await Task.Delay(300);
        Print(await drv.GetStateAsync());
        break;
    }
}

static DeviceConfig Cfg(string host, string? kind) =>
    new() { Host = host, Kind = Enum.TryParse<DeviceKind>(kind, out var k) ? k : DeviceKind.Tasmota };

static void Print(DeviceState s)
{
    Console.WriteLine($"Power: [{string.Join(", ", s.Power.Select(p => p ? "ON" : "OFF"))}]  Dimmer: {s.Dimmer?.ToString() ?? "-"}  Color: {s.Color ?? "-"}");
    foreach (var v in s.Sensors) Console.WriteLine($"  {v.Label}: {v.Value}");
}
