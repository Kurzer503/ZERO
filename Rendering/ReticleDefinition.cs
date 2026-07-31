using System.Windows.Media;

namespace ZERO.Rendering;

/// <summary>Per-frame state passed into a reticle's Draw delegate - the WPF
/// equivalent of the mockup's `state` object (rotation, down/pulse) plus the
/// running animation clock `t`.</summary>
public struct ReticleRenderState
{
    public double TimeMs;
    public double Rotation;
    public bool Down; // true while the (simulated, for preview) or real (overlay) left mouse button is held
}

/// <summary>
/// One reticle shape's metadata + how to draw it. Direct port of one entry
/// from the `reticles` / `RETICLES` array in reticle_gallery.html /
/// control_panel_editor_mockup.html. HasInner/HasOuter drive which of the
/// Size/Inner/Outer sliders and Inner/Outer color pickers are enabled for
/// this reticle in the Controller's reticle editor - keep in sync with the
/// confirmed mockup if either ever changes.
/// </summary>
public class ReticleDefinition
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public bool HasInner { get; init; }
    public bool HasOuter { get; init; }
    public bool InteractiveRotate { get; init; }
    public bool InteractivePulse { get; init; }
    public bool QuackSound { get; init; }
    public bool AlwaysAnimate { get; init; }
    public bool NoColor { get; init; } // Party Dot: color cycles automatically, pickers disabled

    public required Action<DrawingContext, double, double, ReticleGeometry, ReticleRenderState, Color, Color> Draw { get; init; }
}
