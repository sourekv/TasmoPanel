using System.IO;
using System.Text.Json;

namespace TasmoPanel.Services;

/// <summary>App preferences in %APPDATA%\TasmoPanel\settings.json (the device list is in devices.json).</summary>
public class AppSettings
{
    /// <summary>Language code chosen by the user, or null to follow the Windows language.</summary>
    public string? Language { get; set; }

    /// <summary>"light" or "dark" chosen by the user, or null to follow the Windows app mode.</summary>
    public string? Theme { get; set; }

    /// <summary>Room names, including rooms without devices.</summary>
    public List<string> Rooms { get; set; } = new();

    /// <summary>Last IP range used to find devices, or null for the PC's own networks.</summary>
    public string? ScanRange { get; set; }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TasmoPanel", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) ?? new()
                : new();
        }
        catch
        {
            return new(); // preferences only; a broken file just means defaults
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
        File.Move(tmp, FilePath, overwrite: true);
    }
}
