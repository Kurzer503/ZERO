using System.IO;
using System.Text.Json;
using ZERO.Models;

namespace ZERO.Services;

/// <summary>
/// Loads/saves config.json next to the exe. Same ConfigService pattern as
/// the rest of the family - best-effort, never throws out to the caller;
/// a missing or corrupt config.json just falls back to defaults rather than
/// crashing startup.
/// </summary>
public static class ConfigService
{
    private static string ConfigPath => Path.Combine(AppContext.BaseDirectory, "config.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (config != null)
                {
                    LogService.Info("Loaded config.json.");
                    return config;
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to load config.json - falling back to defaults", ex);
        }

        LogService.Info("No usable config.json found - starting with defaults.");
        return new AppConfig();
    }

    public static void Save(AppConfig config)
    {
        try
        {
            var json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(ConfigPath, json);
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to save config.json", ex);
        }
    }
}
