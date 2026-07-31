using System.IO;
using System.Text.Json;
using ZERO.Models;

namespace ZERO.Services;

/// <summary>
/// Reads/writes custom reticle presets as individual JSON files in a
/// "Reticles" folder next to the exe - same file-per-config pattern as Dice
/// Goblin's DieThemeLoaderService/DiceStyles folder (confirmed feasible for
/// this project in the v0.0.1 handoff). The file name (without .json) is the
/// preset's stable id, referenced elsewhere as "custom:&lt;fileName&gt;".
/// </summary>
public static class ReticlePresetService
{
    private static string FolderPath => Path.Combine(AppContext.BaseDirectory, "Reticles");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Loads every *.json in the Reticles folder. Skips (and logs) any file
    /// that fails to parse or references an unknown BaseId, rather than
    /// failing the whole load.</summary>
    public static Dictionary<string, ReticleCustomPreset> LoadAll()
    {
        var result = new Dictionary<string, ReticleCustomPreset>();
        try
        {
            Directory.CreateDirectory(FolderPath);
            foreach (var file in Directory.EnumerateFiles(FolderPath, "*.json"))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var preset = JsonSerializer.Deserialize<ReticleCustomPreset>(json, JsonOptions);
                    if (preset == null) continue;

                    if (Rendering.ReticleCatalog.All.All(r => r.Id != preset.BaseId))
                    {
                        LogService.Warn($"Skipping preset '{file}' - unknown BaseId '{preset.BaseId}'.");
                        continue;
                    }

                    var id = Path.GetFileNameWithoutExtension(file);
                    result[id] = preset;
                }
                catch (Exception ex)
                {
                    LogService.Warn($"Skipping unreadable preset file '{file}': {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to load Reticles folder", ex);
        }
        return result;
    }

    /// <summary>Saves (creating or overwriting) a preset under the given id, returning
    /// the sanitized file-safe id actually used.</summary>
    public static string Save(string desiredId, ReticleCustomPreset preset)
    {
        try
        {
            Directory.CreateDirectory(FolderPath);
            var safeId = SanitizeForFileName(desiredId);
            var path = Path.Combine(FolderPath, safeId + ".json");
            var json = JsonSerializer.Serialize(preset, JsonOptions);
            File.WriteAllText(path, json);
            LogService.Info($"Saved reticle preset '{preset.Name}' -> {path}");
            return safeId;
        }
        catch (Exception ex)
        {
            LogService.Error($"Failed to save reticle preset '{preset.Name}'", ex);
            return desiredId;
        }
    }

    public static void Delete(string id)
    {
        try
        {
            var path = Path.Combine(FolderPath, SanitizeForFileName(id) + ".json");
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            LogService.Error($"Failed to delete reticle preset '{id}'", ex);
        }
    }

    private static string SanitizeForFileName(string name)
    {
        // apostrophes (e.g. a preset named after "Bass's Folly") are valid on
        // Windows - only strip characters Windows actually disallows.
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Where(c => !invalid.Contains(c)).ToArray();
        var cleaned = new string(chars).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? $"preset-{Guid.NewGuid():N}" : cleaned;
    }
}
