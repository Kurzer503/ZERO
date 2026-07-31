using ZERO.Models;
using ZERO.Rendering;

namespace ZERO.Services;

/// <summary>
/// Single shared mutable source of truth for "what reticle is selected and
/// how is it configured right now," plus the handful of other cross-window
/// settings (opacity, reticle visibility, Controller always-on-top). Both
/// ReticleOverlayWindow and ControllerWindow read/write through here instead
/// of talking to each other directly, so a change made in the editor shows
/// up on the live overlay instantly with no explicit "reload" - this is the
/// direct implementation of the live-reload behavior confirmed in the
/// Controller+editor mockup (see v0.0.1 handoff).
///
/// Every mutator here both raises its event AND persists to config.json
/// immediately - simple and a little chattier on disk than strictly
/// necessary, but this app's config.json is tiny and disk writes are cheap;
/// not worth the complexity of debouncing for a v1.
/// </summary>
public class AppState
{
    public AppConfig Config { get; }
    public Dictionary<string, ReticleCustomPreset> CustomPresets { get; private set; }

    public event Action? ReticleChanged;
    public event Action? OpacityChanged;
    public event Action? ReticleVisibleChanged;
    public event Action? ControllerAlwaysOnTopChanged;
    public event Action? PresetsChanged;
    public event Action? KeybindsChanged;

    public AppState(AppConfig config)
    {
        Config = config;
        CustomPresets = ReticlePresetService.LoadAll();

        // if the previously-selected custom preset no longer exists (deleted
        // externally, folder wiped, etc.) fall back to the first built-in
        // rather than showing a broken selection
        if (Config.SelectedReticleId.StartsWith("custom:") &&
            !CustomPresets.ContainsKey(Config.SelectedReticleId.Substring("custom:".Length)))
        {
            Config.SelectedReticleId = ReticleCatalog.All[0].Id;
        }
    }

    // ---- current reticle selection helpers ----

    /// <summary>The underlying built-in shape/behavior for whatever is
    /// currently selected (a built-in directly, or a custom preset's base).</summary>
    public ReticleDefinition CurrentBaseDefinition
    {
        get
        {
            var id = Config.SelectedReticleId;
            if (id.StartsWith("custom:"))
            {
                var presetId = id.Substring("custom:".Length);
                if (CustomPresets.TryGetValue(presetId, out var preset))
                    return ReticleCatalog.ById(preset.BaseId);
            }
            return ReticleCatalog.ById(id);
        }
    }

    public bool IsCurrentCustom => Config.SelectedReticleId.StartsWith("custom:");

    public string CurrentLabel
    {
        get
        {
            if (IsCurrentCustom)
            {
                var presetId = Config.SelectedReticleId.Substring("custom:".Length);
                return CustomPresets.TryGetValue(presetId, out var preset) ? preset.Name : "(missing preset)";
            }
            return CurrentBaseDefinition.Label;
        }
    }

    /// <summary>Ordered list of every selectable id (built-ins first, then
    /// custom presets) - mirrors the mockup's cycleList().</summary>
    public List<string> CycleIds()
    {
        var ids = ReticleCatalog.All.Select(r => r.Id).ToList();
        ids.AddRange(CustomPresets.Keys.Select(k => "custom:" + k));
        return ids;
    }

    public void SelectReticle(string id)
    {
        Config.SelectedReticleId = id;
        if (IsCurrentCustom)
        {
            var presetId = id.Substring("custom:".Length);
            if (CustomPresets.TryGetValue(presetId, out var preset))
            {
                Config.Size = preset.Size;
                Config.Inner = preset.Inner;
                Config.Outer = preset.Outer;
                Config.InnerColor = preset.InnerColor;
                Config.OuterColor = preset.OuterColor;
                Config.Rotation = preset.Rotation;
            }
        }
        else
        {
            Config.Size = 1.0;
            Config.Inner = 1.0;
            Config.Outer = 1.0;
            Config.InnerColor = "#39FF14";
            Config.OuterColor = "#39FF14";
            Config.Rotation = 0;
        }
        Persist();
        ReticleChanged?.Invoke();
    }

    public void CycleReticle(int direction)
    {
        var ids = CycleIds();
        int idx = ids.IndexOf(Config.SelectedReticleId);
        if (idx < 0) idx = 0;
        int next = ((idx + direction) % ids.Count + ids.Count) % ids.Count;
        SelectReticle(ids[next]);
    }

    public void SetSize(double v) { Config.Size = v; Persist(); ReticleChanged?.Invoke(); }
    public void SetInner(double v) { Config.Inner = v; Persist(); ReticleChanged?.Invoke(); }
    public void SetOuter(double v) { Config.Outer = v; Persist(); ReticleChanged?.Invoke(); }
    public void SetInnerColor(string hex) { Config.InnerColor = hex; Persist(); ReticleChanged?.Invoke(); }
    public void SetOuterColor(string hex) { Config.OuterColor = hex; Persist(); ReticleChanged?.Invoke(); }
    public void Rotate90() { Config.Rotation = (Config.Rotation + 90) % 360; Persist(); ReticleChanged?.Invoke(); }

    public void SetOpacity(int percent) { Config.Opacity = Math.Clamp(percent, 10, 100); Persist(); OpacityChanged?.Invoke(); }
    public void SetReticleVisible(bool visible) { Config.ReticleVisible = visible; Persist(); ReticleVisibleChanged?.Invoke(); }
    public void SetControllerAlwaysOnTop(bool onTop) { Config.ControllerAlwaysOnTop = onTop; Persist(); ControllerAlwaysOnTopChanged?.Invoke(); }

    public void SetDock(DockSide side, string? monitorDeviceName)
    {
        Config.ControllerDockSide = side;
        Config.ControllerDockMonitorDeviceName = monitorDeviceName;
        Persist();
    }

    // ---- keybinds ----
    // Stored as KeybindDefinition.ToConfigString() text ("Ctrl+R", "Tab", ...)
    // so they round-trip through config.json without a custom converter.
    // HotkeyService listens for KeybindsChanged (wired in App.xaml.cs) so a
    // change made here from the Controller panel takes effect on the live
    // low-level keyboard hook immediately, no restart needed.

    public void SetControllerKeybind(KeybindDefinition kb)
    {
        Config.KeybindController = kb.ToConfigString();
        Persist();
        KeybindsChanged?.Invoke();
    }

    public void SetReticleKeybind(KeybindDefinition kb)
    {
        Config.KeybindReticle = kb.ToConfigString();
        Persist();
        KeybindsChanged?.Invoke();
    }

    // ---- presets ----

    public string SavePreset(string desiredName)
    {
        var name = string.IsNullOrWhiteSpace(desiredName) ? $"{CurrentBaseDefinition.Label} Custom" : desiredName.Trim();

        // if we're already editing a custom preset and no new name was
        // typed, update it in place rather than creating a duplicate
        if (IsCurrentCustom && string.IsNullOrWhiteSpace(desiredName))
        {
            var presetId = Config.SelectedReticleId.Substring("custom:".Length);
            var existing = CustomPresets[presetId];
            existing.Size = Config.Size; existing.Inner = Config.Inner; existing.Outer = Config.Outer;
            existing.InnerColor = Config.InnerColor; existing.OuterColor = Config.OuterColor; existing.Rotation = Config.Rotation;
            ReticlePresetService.Save(presetId, existing);
            PresetsChanged?.Invoke();
            return presetId;
        }

        var baseId = CurrentBaseDefinition.Id;
        var preset = new ReticleCustomPreset
        {
            Name = name, BaseId = baseId,
            Size = Config.Size, Inner = Config.Inner, Outer = Config.Outer,
            InnerColor = Config.InnerColor, OuterColor = Config.OuterColor, Rotation = Config.Rotation,
        };
        var savedId = ReticlePresetService.Save(name, preset);
        CustomPresets[savedId] = preset;
        SelectReticle("custom:" + savedId);
        PresetsChanged?.Invoke();
        return savedId;
    }

    public void DeletePreset(string presetId)
    {
        ReticlePresetService.Delete(presetId);
        CustomPresets.Remove(presetId);
        if (Config.SelectedReticleId == "custom:" + presetId)
        {
            SelectReticle(ReticleCatalog.All[0].Id);
        }
        PresetsChanged?.Invoke();
    }

    private void Persist() => ConfigService.Save(Config);
}
