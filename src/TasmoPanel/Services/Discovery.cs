using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using TasmoPanel.Models;

namespace TasmoPanel.Services;

/// <summary>Finds Tasmota and Shelly devices by probing hosts in the local network.</summary>
public static class Discovery
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMilliseconds(1500) };

    /// <summary>All /24 subnets of active IPv4 interfaces, e.g. "192.168.1.0/24".</summary>
    public static List<string> LocalRanges()
    {
        var ranges = new List<string>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var ua in nic.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                var b = ua.Address.GetAddressBytes();
                if (b[0] == 169 && b[1] == 254) continue; // link-local
                var r = $"{b[0]}.{b[1]}.{b[2]}.0/24";
                if (!ranges.Contains(r)) ranges.Add(r);
            }
        }
        return ranges;
    }

    /// <summary>
    /// Parses ranges separated by comma/semicolon/space. Supports "192.168.1.0/24",
    /// "192.168.1.10-50", "192.168.1.10-192.168.1.50" and single addresses.
    /// </summary>
    public static List<IPAddress> ParseRanges(string text)
    {
        var result = new List<IPAddress>();
        foreach (var part in text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Contains('/'))
            {
                var bits = part.Split('/');
                if (!IPAddress.TryParse(bits[0], out var ip) || !int.TryParse(bits[1], out var prefix) || prefix < 16 || prefix > 32)
                    throw new FormatException($"Neplatný rozsah: {part} (podporováno /16 až /32)");
                uint baseIp = ToUInt(ip) & (prefix == 0 ? 0 : uint.MaxValue << (32 - prefix));
                uint count = 1u << (32 - prefix);
                uint first = count > 2 ? 1u : 0u, last = count > 2 ? count - 2 : count - 1;
                for (uint i = first; i <= last; i++) result.Add(FromUInt(baseIp + i));
            }
            else if (part.Contains('-'))
            {
                var bits = part.Split('-');
                if (!IPAddress.TryParse(bits[0], out var start)) throw new FormatException($"Neplatný rozsah: {part}");
                uint s = ToUInt(start), e;
                if (IPAddress.TryParse(bits[1], out var end)) e = ToUInt(end);
                else if (byte.TryParse(bits[1], out var lastOctet)) e = (s & 0xFFFFFF00) | lastOctet;
                else throw new FormatException($"Neplatný rozsah: {part}");
                if (e < s || e - s > 65535) throw new FormatException($"Neplatný rozsah: {part}");
                for (uint i = s; i <= e; i++) result.Add(FromUInt(i));
            }
            else if (IPAddress.TryParse(part, out var single)) result.Add(single);
            else throw new FormatException($"Neplatná adresa: {part}");
        }
        return result.Distinct().ToList();
    }

    public static async Task<List<DeviceConfig>> ScanAsync(IEnumerable<IPAddress> hosts, IProgress<(int done, int total)>? progress, CancellationToken ct)
    {
        var list = hosts.ToList();
        var found = new List<DeviceConfig>();
        int done = 0;
        using var gate = new SemaphoreSlim(64);

        var tasks = list.Select(async ip =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var dev = await ProbeAsync(ip.ToString(), ct);
                if (dev != null) lock (found) found.Add(dev);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* not a device */ }
            finally
            {
                gate.Release();
                progress?.Report((Interlocked.Increment(ref done), list.Count));
            }
        });
        await Task.WhenAll(tasks);
        return found.OrderBy(d => ToUInt(IPAddress.Parse(d.Host))).ToList();
    }

    /// <summary>Identifies a single host. Returns null if it is not a supported device.</summary>
    public static async Task<DeviceConfig?> ProbeAsync(string host, CancellationToken ct)
    {
        if (!await IsPortOpenAsync(host, 80, 400, ct)) return null;

        // Tasmota
        try
        {
            var root = await GetJson($"http://{host}/cm?cmnd=Status", ct);
            if (root.TryGetProperty("Status", out var st))
            {
                var name = st.TryGetProperty("DeviceName", out var dn) ? dn.GetString() : null;
                if (string.IsNullOrWhiteSpace(name) && st.TryGetProperty("FriendlyName", out var fn) && fn.GetArrayLength() > 0)
                    name = fn[0].GetString();
                return new DeviceConfig { Host = host, Kind = DeviceKind.Tasmota, Name = string.IsNullOrWhiteSpace(name) ? host : name! };
            }
            if (root.TryGetProperty("WARNING", out _)) // password protected Tasmota
                return new DeviceConfig { Host = host, Kind = DeviceKind.Tasmota, Name = $"Tasmota {host} (heslo)" };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { }

        // Shelly (both generations answer /shelly without auth)
        try
        {
            var root = await GetJson($"http://{host}/shelly", ct);
            if (root.TryGetProperty("gen", out var gen) && gen.GetInt32() >= 2)
            {
                var name = root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                var id = root.TryGetProperty("id", out var i) ? i.GetString() : host;
                return new DeviceConfig { Host = host, Kind = DeviceKind.ShellyGen2, Name = string.IsNullOrWhiteSpace(name) ? id! : name! };
            }
            if (root.TryGetProperty("type", out var type))
                return new DeviceConfig { Host = host, Kind = DeviceKind.ShellyGen1, Name = $"{type.GetString()} {host}" };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { }

        return null;
    }

    private static async Task<bool> IsPortOpenAsync(string host, int port, int timeoutMs, CancellationToken ct)
    {
        using var client = new TcpClient();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);
        try
        {
            await client.ConnectAsync(host, port, cts.Token);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return false; }
    }

    private static async Task<JsonElement> GetJson(string url, CancellationToken ct)
    {
        var text = await Http.GetStringAsync(url, ct);
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    private static uint ToUInt(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
    }

    private static IPAddress FromUInt(uint v) =>
        new(new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v });
}
