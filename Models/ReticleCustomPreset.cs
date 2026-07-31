namespace ZERO.Models;

/// <summary>
/// One saved custom reticle preset, persisted as its own JSON file in the
/// Reticles folder next to the exe - same file-per-config pattern as Dice
/// Goblin's DieThemeLoaderService/DiceStyles folder. The file name (minus
/// .json) doubles as the preset's stable id, referenced from AppConfig as
/// "custom:<fileNameWithoutExtension>".
/// </summary>
public class ReticleCustomPreset
{
    public string Name { get; set; } = "";
    /// <summary>Which built-in reticle shape this preset is based on, e.g. "dotcircle".</summary>
    public string BaseId { get; set; } = "";
    public double Size { get; set; } = 1.0;
    public double Inner { get; set; } = 1.0;
    public double Outer { get; set; } = 1.0;
    public string InnerColor { get; set; } = "#39FF14";
    public string OuterColor { get; set; } = "#39FF14";
    public int Rotation { get; set; } = 0;
}
