using ZERO.Models;

namespace ZERO.Models;

public enum DockSide
{
    Right,
    Left,
}

/// <summary>
/// Everything persisted to config.json next to the exe. Loaded once at
/// startup by ConfigService, saved back whenever something changes (debounced
/// - see ConfigService). Mirrors the family's ConfigService pattern
/// (TCW/Glimpse/Dice Goblin all do this the same way).
/// </summary>
public class AppConfig
{
    // ---- window / hotkeys ----
    public string? KeybindController { get; set; } = "Tab";
    public string? KeybindReticle { get; set; } = "Ctrl+R";
    public bool ControllerAlwaysOnTop { get; set; } = true;

    // Which edge of which monitor the Controller is currently docked to.
    // Set by dragging the panel's header and releasing near a screen edge -
    // it snaps to whichever side of whichever monitor the cursor was
    // closest to at release, so a drag toward a second monitor's left edge
    // re-docks it there without ever having to "select a monitor" from a
    // menu. Null DockMonitorDeviceName means "primary monitor" (first run,
    // or the previously-docked monitor got disconnected).
    public DockSide ControllerDockSide { get; set; } = DockSide.Right;
    public string? ControllerDockMonitorDeviceName { get; set; } = null;

    // ---- reticle overlay state ----
    public bool ReticleVisible { get; set; } = true;
    public int Opacity { get; set; } = 100; // 10-100, matches the mockup's slider range

    // ---- currently selected/live reticle ----
    // SelectedReticleId is either a built-in id ("1dot", "dotcircle", ...)
    // or "custom:<preset file name without extension>" for a saved preset.
    public string SelectedReticleId { get; set; } = "1dot";
    public double Size { get; set; } = 1.0;
    public double Inner { get; set; } = 1.0;
    public double Outer { get; set; } = 1.0;
    public string InnerColor { get; set; } = "#39FF14";
    public string OuterColor { get; set; } = "#39FF14";
    public int Rotation { get; set; } = 0; // 0/90/180/270, only meaningful for Dot 3/4 Circle

    // ---- misc ----
    public string AppVersion { get; set; } = "0.6.1"; // MUST stay in sync with ZERO.csproj's <Version>
    public bool CheckedForUpdateThisSession { get; set; } = false; // in-memory-ish flag, not really worth persisting but harmless
}
