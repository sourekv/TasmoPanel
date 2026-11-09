using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using TasmoPanel.Models;

namespace TasmoPanel.Services;

/// <summary>Keeps the device list in %APPDATA%\TasmoPanel\devices.json.</summary>
public static class DeviceStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TasmoPanel", "devices.json");

    public static List<DeviceConfig> Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new();
            return JsonSerializer.Deserialize<List<DeviceConfig>>(File.ReadAllText(FilePath), Options) ?? new();
        }
        catch
        {
            // Keep a copy of an unreadable file instead of silently losing it.
            try { File.Copy(FilePath, FilePath + ".bak", overwrite: true); } catch { }
            return new();
        }
    }

    public static void Save(IEnumerable<DeviceConfig> devices)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(devices.ToList(), Options));
        File.Move(tmp, FilePath, overwrite: true);
    }
}
