using System.Windows;
using System.Windows.Media;
using ZERO.Rendering;

namespace ZERO.Views;

/// <summary>
/// The actual drawing surface for the live reticle overlay. Deliberately a
/// bare FrameworkElement with a hand-rolled OnRender rather than a Canvas
/// full of child shapes - this mirrors the mockup's single &lt;canvas&gt;-per-
/// reticle approach and keeps per-frame redraws (needed for Party Dot's hue
/// cycle and Hit Marker's click-pulse) cheap.
///
/// IMPORTANT: the reticle's on-screen pixel size is intentionally NOT tied to
/// the monitor's resolution when used as the live overlay. ReferenceCanvasSize
/// is a fixed constant matching the 220px canvas every proportion in
/// ReticleGeometry/ReticleBase was originally tuned against in
/// reticle_gallery.html - the Size slider is the only thing that should make
/// the reticle bigger or smaller on the overlay, not screen resolution.
///
/// This same surface is also reused for the Controller's small preview
/// thumbnail, where the OPPOSITE is true: the reticle should scale to fill
/// whatever box it's given (128x128 in the current Controller design), same
/// as the mockup's per-canvas-size rescale fix. CanvasSizeOverride controls
/// which behavior applies: leave it null for "fit to my own ActualWidth/
/// Height" (preview thumbnail use), or set it to ReferenceCanvasSize for
/// "fixed real-world size regardless of how big I am" (overlay window use).
/// </summary>
public class ReticleSurface : FrameworkElement
{
    public const double ReferenceCanvasSize = 220.0;

    /// <summary>Null = scale-to-fit-my-own-size (preview thumbnail behavior).
    /// Non-null = always use this fixed reference size (overlay window
    /// behavior) so the reticle's real-world pixel size never depends on
    /// which monitor/resolution it's being drawn on.</summary>
    public double? CanvasSizeOverride { get; set; } = null;

    public string ReticleId { get; set; } = "1dot";
    public double Size { get; set; } = 1.0;
    public double Inner { get; set; } = 1.0;
    public double Outer { get; set; } = 1.0;
    public Color InnerColor { get; set; } = ReticleDrawing.HexToColor("#39FF14");
    public Color OuterColor { get; set; } = ReticleDrawing.HexToColor("#39FF14");
    public int Rotation { get; set; } = 0;
    // deliberately hides UIElement's MouseDown *event* with our own bool
    // property of the same name (this is state read every OnRender, not a
    // routed event subscription) - the `new` keyword makes that intentional
    // rather than a compiler warning about accidental shadowing.
    public new bool MouseDown { get; set; } = false;
    public double TimeMs { get; set; } = 0;
    public bool ReticleVisible { get; set; } = true;

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (!ReticleVisible) return;
        if (ActualWidth <= 0 || ActualHeight <= 0) return;

        var def = ReticleCatalog.ById(ReticleId);
        double canvasSize = CanvasSizeOverride ?? Math.Min(ActualWidth, ActualHeight);
        var geometry = ReticleGeometry.Compute(Size, Inner, Outer, canvasSize);
        var state = new ReticleRenderState { TimeMs = TimeMs, Rotation = Rotation, Down = MouseDown };

        double cx = ActualWidth / 2.0;
        double cy = ActualHeight / 2.0;

        def.Draw(dc, cx, cy, geometry, state, InnerColor, OuterColor);
    }
}
