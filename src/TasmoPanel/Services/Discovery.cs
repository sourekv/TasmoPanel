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
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(4) };

    /// <summary>
    /// /24 subnets of active IPv4 interfaces, e.g. "192.168.1.0/24". Prefers interfaces with a
    /// default gateway (real LANs) over host-only networks of VirtualBox, Hyper-V, WSL and similar.
    /// </summary>
    public static List<string> LocalRanges()
    {
        var nics = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .ToList();
        var withGateway = nics.Where(n => n.GetIPProperties().GatewayAddresses
            .Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))).ToList();
        if (withGateway.Count > 0) nics = withGateway;

        var ranges = new List<string>();
        foreach (var nic in nics)
        {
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
                    throw new RangeFormatException(part, prefixOutOfRange: true);
                uint baseIp = ToUInt(ip) & (prefix == 0 ? 0 : uint.MaxValue << (32 - prefix));
                uint count = 1u << (32 - prefix);
                uint first = count > 2 ? 1u : 0u, last = count > 2 ? count - 2 : count - 1;
                for (uint i = first; i <= last; i++) result.Add(FromUInt(baseIp + i));
            }
            else if (part.Contains('-'))
            {
                var bits = part.Split('-');
                if (!IPAddress.TryParse(bits[0], out var start)) throw new RangeFormatException(part);
                uint s = ToUInt(start), e;
                // "200" alone is a last octet; IPAddress.TryParse would read it as 0.0.0.200.
                if (byte.TryParse(bits[1], out var lastOctet)) e = (s & 0xFFFFFF00) | lastOctet;
                else if (bits[1].Contains('.') && IPAddress.TryParse(bits[1], out var end)) e = ToUInt(end);
                else throw new RangeFormatException(part);
                if (e < s || e - s > 65535) throw new RangeFormatException(part);
                for (uint i = s; i <= e; i++) result.Add(FromUInt(i));
            }
            else if (IPAddress.TryParse(part, out var single)) result.Add(single);
            else throw new RangeFormatException(part);
        }
        return result.Distinct().ToList();
    }

    /// <summary>
    /// Scans in two passes. ESP devices in power-save mode (Tasmota "Sleep") that are not yet in the
    /// PC's ARP cache can take well over a second to accept the first connection, especially while
    /// the scan floods the Wi-Fi with ARP requests. Hosts that did not answer in pass 1 get a
    /// second, slower attempt with fewer parallel connections.
    /// </summary>
    public static async Task<List<DeviceConfig>> ScanAsync(IEnumerable<IPAddress> hosts, IProgress<(int done, int total)>? progress, CancellationToken ct)
    {
        var list = hosts.ToList();
        var found = new List<DeviceConfig>();
        var silent = new List<IPAddress>();
        int total = list.Count * 2, done = 0;

        async Task Pass(List<IPAddress> targets, int connectTimeoutMs, int parallel, bool collectSilent)
        {
            using var gate = new SemaphoreSlim(parallel);
            await Task.WhenAll(targets.Select(async ip =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    var result = await ProbeHostAsync(ip.ToString(), connectTimeoutMs, ct);
                    if (result.Device != null) lock (found) found.Add(result.Device);
                    else if (!result.PortOpen && collectSilent) lock (silent) silent.Add(ip);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch { /* not a device */ }
                finally
                {
                    gate.Release();
                    progress?.Report((Interlocked.Increment(ref done), total));
                }
            }));
        }

        await Pass(list, connectTimeoutMs: 1500, parallel: 48, collectSilent: true);
        total = list.Count + silent.Count;
        progress?.Report((done, total));
        await Pass(silent, connectTimeoutMs: 2500, parallel: 64, collectSilent: false);

        return found.OrderBy(d => ToUInt(IPAddress.Parse(d.Host))).ToList();
    }

    /// <summary>Identifies a single host. Returns null if it is not a supported device.</summary>
    public static async Task<DeviceConfig?> ProbeAsync(string host, CancellationToken ct) =>
        (await ProbeHostAsync(host, 3000, ct)).Device;

    private static async Task<(bool PortOpen, DeviceConfig? Device)> ProbeHostAsync(string host, int connectTimeoutMs, CancellationToken ct)
    {
        if (!await IsPortOpenAsync(host, 80, connectTimeoutMs, ct)) return (false, null);
        return (true, await IdentifyAsync(host, ct));
    }

    private static async Task<DeviceConfig?> IdentifyAsync(string host, CancellationToken ct)
    {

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
                return new DeviceConfig { Host = host, Kind = DeviceKind.Tasmota, Name = $"Tasmota {host} 🔒" };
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

/// <summary>Invalid item in a scan range; the UI turns it into a localized message.</summary>
public class RangeFormatException : FormatException
{
    public RangeFormatException(string item, bool prefixOutOfRange = false)
        : base(prefixOutOfRange ? $"Invalid range: {item} (/16 to /32 supported)" : $"Invalid range or address: {item}")
    {
        Item = item;
        PrefixOutOfRange = prefixOutOfRange;
    }

    public string Item { get; }
    public bool PrefixOutOfRange { get; }
}
